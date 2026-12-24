using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using NATS.Client.Core;
using NATS.Client.JetStream;
using NATS.Client.KeyValueStore;

namespace Meadowlark.Foundation.Actors.Nats;

/// <summary>Keeps what nodes share in a NATS key-value bucket: a key per actor for its state, such as <c>accounts.42</c>, and one per node.</summary>
/// <remarks>The server refuses a save made from an older revision, so two copies of an actor cannot overwrite each other.</remarks>
public sealed class NatsActorStore : INodeStore
{
    // Neither is how an escaped name can end, so it is no kind's.
    private const string Marks = "marked=.";
    private const string Nodes = "node=.";

    // The server keeps a note of each key removed, which would otherwise add up as the keys themselves did.
    private static readonly TimeSpan RemovalsKept = TimeSpan.FromHours(1);

    private readonly NatsKVContext _buckets;
    private readonly NatsKVConfig _config;
    private INatsKVStore? _opened;

    /// <summary>Initializes a new instance of the <see cref="NatsActorStore"/> class. The bucket is opened when it is first needed, and made if there is none.</summary>
    /// <param name="nats">The connection, which the caller owns.</param>
    /// <param name="bucket">What to keep states in, including how many servers hold a copy.</param>
    public NatsActorStore(INatsConnection nats, NatsKVConfig bucket)
    {
        _buckets = new NatsKVContext(new NatsJSContext(nats));
        _config = bucket with { LimitMarkerTTL = RemovalsKept };
    }

    /// <inheritdoc/>
    public async ValueTask<StoredState?> LoadAsync(ActorPath actor)
    {
        var found = await (await OpenAsync().ConfigureAwait(false)).TryGetEntryAsync<byte[]>(Key(actor)).ConfigureAwait(false);
        if (!found.Success)
        {
            return found.Error switch
            {
                NatsKVKeyDeletedException deleted => new StoredState(null, deleted.Revision),
                NatsKVKeyNotFoundException => null,
                _ => throw found.Error,
            };
        }

        return new StoredState(found.Value.Value ?? [], found.Value.Revision);
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<string> ListMarkedAsync(string kind, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var prefix = $"{Marks}{NatsNames.Escape(kind)}.";
        await foreach (var key in (await OpenAsync().ConfigureAwait(false)).GetKeysAsync([$"{prefix}*"], cancellationToken: cancellationToken).ConfigureAwait(false))
        {
            yield return NatsNames.Unescape(key[prefix.Length..]);
        }
    }

    /// <inheritdoc/>
    public async ValueTask<ulong> MarkAsync(ActorPath actor) =>
        await (await OpenAsync().ConfigureAwait(false)).PutAsync(Marks + Key(actor), Array.Empty<byte>()).ConfigureAwait(false);

    /// <inheritdoc/>
    public async ValueTask<ulong> ClaimAsync(NodeClaim claim) =>
        await (await OpenAsync().ConfigureAwait(false)).PutAsync(Nodes + claim.Node, Write(claim)).ConfigureAwait(false);

    /// <inheritdoc/>
    public ValueTask<ulong?> RenewAsync(NodeClaim claim) => UpdateAsync(Nodes + claim.Node, Write(claim), claim.Revision);

    /// <inheritdoc/>
    public ValueTask<bool> ReleaseAsync(NodeClaim claim) => RemoveAsync(Nodes + claim.Node, claim.Revision);

    /// <inheritdoc/>
    public async ValueTask<IReadOnlyList<NodeClaim>> ListAsync(CancellationToken cancellationToken)
    {
        var claims = new List<NodeClaim>();
        await foreach (var key in (await OpenAsync().ConfigureAwait(false)).GetKeysAsync([$"{Nodes}*"], cancellationToken: cancellationToken).ConfigureAwait(false))
        {
            var found = await (await OpenAsync().ConfigureAwait(false)).TryGetEntryAsync<byte[]>(key, cancellationToken: cancellationToken).ConfigureAwait(false);
            if (found.Success)
            {
                string[] lines = Encoding.UTF8.GetString(found.Value.Value ?? []).Split('\n');
                claims.Add(new NodeClaim(Node: key[Nodes.Length..], Run: lines[0], Kinds: [.. lines.Skip(1).Select(ReadKind)], Revision: found.Value.Revision));
            }
            else if (found.Error is not (NatsKVKeyNotFoundException or NatsKVKeyDeletedException))
            {
                throw found.Error;
            }
        }

        return claims;
    }

    /// <inheritdoc/>
    public async ValueTask UnmarkAsync(ActorPath actor, ulong mark) => await RemoveAsync(Marks + Key(actor), mark).ConfigureAwait(false);

    /// <inheritdoc/>
    public async ValueTask<ulong?> DeleteAsync(ActorPath actor, ulong revision) =>
        await RemoveAsync(Key(actor), revision).ConfigureAwait(false)
        && await LoadAsync(actor).ConfigureAwait(false) is { Json: null, Revision: var deletion }
            ? deletion
            : null;

    /// <inheritdoc/>
    public ValueTask<ulong?> SaveAsync(ActorPath actor, byte[] json, ulong revision) =>
        // Even the first is an update, from revision 0, as to create would also bring back what was deleted.
        UpdateAsync(Key(actor), json, revision);

    // Opening it twice does no harm, so those who need it at the same moment need not wait for one another.
    private async ValueTask<INatsKVStore> OpenAsync() => _opened ??= await _buckets.CreateOrUpdateStoreAsync(_config).ConfigureAwait(false);

    // A name has no line breaks, nor has the name of a kind.
    private static byte[] Write(NodeClaim claim) => Encoding.UTF8.GetBytes(string.Join('\n', [claim.Run, .. claim.Kinds.Select(Write)]));

    private static string Write(KindClaim kind) => string.Create(CultureInfo.InvariantCulture, $"{kind.Generation} {Uri.EscapeDataString(kind.Build)} {kind.Kind}");

    private static KindClaim ReadKind(string line)
    {
        var parts = line.Split(' ', 3);
        return new KindClaim(Kind: parts[2], Build: Uri.UnescapeDataString(parts[1]), Generation: long.Parse(parts[0], CultureInfo.InvariantCulture));
    }

    private async ValueTask<ulong?> UpdateAsync(string key, byte[] value, ulong revision)
    {
        var saved = await (await OpenAsync().ConfigureAwait(false)).TryUpdateAsync(key, value, revision).ConfigureAwait(false);
        if (saved.Success)
        {
            return saved.Value;
        }

        return saved.Error is NatsKVWrongLastRevisionException ? null : throw saved.Error;
    }

    private async ValueTask<bool> RemoveAsync(string key, ulong revision)
    {
        var removed = await (await OpenAsync().ConfigureAwait(false)).TryPurgeAsync(key, RemovalsKept, new NatsKVDeleteOpts { Revision = revision }).ConfigureAwait(false);
        return removed.Success || (removed.Error is NatsKVWrongLastRevisionException ? false : throw removed.Error);
    }

    private static string Key(ActorPath actor)
    {
        var name = NatsNames.Escape(actor.Name);
        return actor.Parent is { } parent ? $"{Key(parent)}.{name}" : name;
    }
}
