using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text;
using NATS.Client.Core;
using NATS.Client.JetStream;
using NATS.Client.KeyValueStore;

namespace Meadowlark.Foundation.Actors.Nats;

/// <summary>Keeps actors' states in a NATS key-value bucket, one key per actor, such as <c>accounts.42</c>.</summary>
/// <remarks>The server refuses a save made from an older revision, so two copies of an actor cannot overwrite each other.</remarks>
public sealed class NatsActorStore : IActorStore
{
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
        new(await new NatsKVContext(new NatsJSContext(nats)).CreateOrUpdateStoreAsync(bucket, cancellationToken).ConfigureAwait(false));

    /// <inheritdoc/>
    public async ValueTask<StoredState?> LoadAsync(ActorPath actor)
    {
        var found = await _bucket.TryGetEntryAsync<byte[]>(Key(actor)).ConfigureAwait(false);
        if (!found.Success)
        {
            return found.Error is NatsKVKeyNotFoundException or NatsKVKeyDeletedException ? null : throw found.Error;
        }

        return new StoredState(found.Value.Value ?? [], found.Value.Revision);
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<string> ListKeysAsync(string kind, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var prefix = $"{Escape(kind)}.";
        await foreach (var key in _bucket.GetKeysAsync([$"{prefix}*"], cancellationToken: cancellationToken).ConfigureAwait(false))
        {
            yield return Unescape(key[prefix.Length..]);
        }
    }

    /// <inheritdoc/>
    public async ValueTask<ulong?> SaveAsync(ActorPath actor, byte[] json, ulong revision)
    {
        var saved = revision == 0
            ? await _bucket.TryCreateAsync(Key(actor), json).ConfigureAwait(false)
            : await _bucket.TryUpdateAsync(Key(actor), json, revision).ConfigureAwait(false);
        if (saved.Success)
        {
            return saved.Value;
        }

        return saved.Error is NatsKVCreateException or NatsKVWrongLastRevisionException ? null : throw saved.Error;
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
