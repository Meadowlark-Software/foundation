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

    private readonly INatsKVStore _bucket;

    private NatsActorStore(INatsKVStore bucket)
    {
        _bucket = bucket;
    }

    /// <summary>Opens the bucket, making it if there is none.</summary>
    /// <param name="nats">The connection, which the caller owns.</param>
    /// <param name="bucket">What to keep states in, including how many servers hold a copy.</param>
    /// <param name="cancellationToken">Stops the opening.</param>
    /// <returns>The store.</returns>
    public static async Task<NatsActorStore> OpenAsync(INatsConnection nats, NatsKVConfig bucket, CancellationToken cancellationToken) =>
        new(await new NatsKVContext(new NatsJSContext(nats)).CreateOrUpdateStoreAsync(bucket with { LimitMarkerTTL = RemovalsKept }, cancellationToken).ConfigureAwait(false));

    /// <inheritdoc/>
    public async ValueTask<StoredState?> LoadAsync(ActorPath actor)
    {
        var found = await _bucket.TryGetEntryAsync<byte[]>(Key(actor)).ConfigureAwait(false);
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
        var prefix = $"{Marks}{Escape(kind)}.";
        await foreach (var key in _bucket.GetKeysAsync([$"{prefix}*"], cancellationToken: cancellationToken).ConfigureAwait(false))
        {
            yield return Unescape(key[prefix.Length..]);
        }
    }

    /// <inheritdoc/>
    public ValueTask<ulong> MarkAsync(ActorPath actor) => _bucket.PutAsync(Marks + Key(actor), Array.Empty<byte>());

    /// <inheritdoc/>
    public ValueTask<ulong> ClaimAsync(NodeClaim claim) => _bucket.PutAsync(Nodes + claim.Node, Write(claim));

    /// <inheritdoc/>
    public ValueTask<ulong?> RenewAsync(NodeClaim claim) => UpdateAsync(Nodes + claim.Node, Write(claim), claim.Revision);

    /// <inheritdoc/>
    public ValueTask<bool> ReleaseAsync(NodeClaim claim) => RemoveAsync(Nodes + claim.Node, claim.Revision);

    /// <inheritdoc/>
    public async ValueTask<IReadOnlyList<NodeClaim>> ListAsync(CancellationToken cancellationToken)
    {
        var claims = new List<NodeClaim>();
        await foreach (var key in _bucket.GetKeysAsync([$"{Nodes}*"], cancellationToken: cancellationToken).ConfigureAwait(false))
        {
            var found = await _bucket.TryGetEntryAsync<byte[]>(key, cancellationToken: cancellationToken).ConfigureAwait(false);
            if (found.Success)
            {
                string[] lines = Encoding.UTF8.GetString(found.Value.Value ?? []).Split('\n');
                claims.Add(new NodeClaim(Node: key[Nodes.Length..], Run: lines[0], Kinds: [.. lines.Skip(1)], Revision: found.Value.Revision));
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

    // A name has no line breaks, nor has the name of a kind.
    private static byte[] Write(NodeClaim claim) => Encoding.UTF8.GetBytes(string.Join('\n', [claim.Run, .. claim.Kinds]));

    private async ValueTask<ulong?> UpdateAsync(string key, byte[] value, ulong revision)
    {
        var saved = await _bucket.TryUpdateAsync(key, value, revision).ConfigureAwait(false);
        if (saved.Success)
        {
            return saved.Value;
        }

        return saved.Error is NatsKVWrongLastRevisionException ? null : throw saved.Error;
    }

    private async ValueTask<bool> RemoveAsync(string key, ulong revision)
    {
        var removed = await _bucket.TryPurgeAsync(key, RemovalsKept, new NatsKVDeleteOpts { Revision = revision }).ConfigureAwait(false);
        return removed.Success || (removed.Error is NatsKVWrongLastRevisionException ? false : throw removed.Error);
    }

    private static string Key(ActorPath actor)
    {
        var name = Escape(actor.Name);
        return actor.Parent is { } parent ? $"{Key(parent)}.{name}" : name;
    }

    // A bucket's keys allow few characters, so any other byte is written as "=" and its hexadecimal, and names stay distinct.
    private static string Escape(string name)
    {
        var escaped = new StringBuilder();
        foreach (var each in Encoding.UTF8.GetBytes(name))
        {
            if (char.IsAsciiLetterOrDigit((char)each) || each is (byte)'-' or (byte)'_')
            {
                escaped.Append((char)each);
            }
            else
            {
                escaped.Append(CultureInfo.InvariantCulture, $"={each:X2}");
            }
        }

        return escaped.ToString();
    }

    private static string Unescape(string escaped)
    {
        var bytes = new List<byte>();
        for (var index = 0; index < escaped.Length; index++)
        {
            if (escaped[index] == '=')
            {
                bytes.Add(byte.Parse(escaped.AsSpan(index + 1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                index += 2;
            }
            else
            {
                bytes.Add((byte)escaped[index]);
            }
        }

        return Encoding.UTF8.GetString([.. bytes]);
    }
}
