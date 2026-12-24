using System.Text;
using Microsoft.Extensions.Caching.Distributed;

namespace Meadowlark.Foundation.Actors.Web;

/// <summary>Keeps who signed out, and when, in the <see cref="SessionSafe"/>, so that a session signed out of does not come back with a restart.</summary>
/// <remarks>That is all the site uses a cache for, so what is kept is text, and each says until when.</remarks>
internal sealed class ActorCache : IDistributedCache
{
    private readonly IActors _actors;
    private readonly TimeProvider _time;

    public ActorCache(IActors actors, TimeProvider time)
    {
        _actors = actors;
        _time = time;
    }

    private IKeyedActorRef<SessionSafeMessage> Kept => _actors.Get(SessionSafeMessage.Kind, ActorSessions.Key);

    public async Task<byte[]?> GetAsync(string key, CancellationToken token = default) =>
        (await Kept.GetNoteAsync(key, token)).Require().Text is { } text ? Encoding.UTF8.GetBytes(text) : null;

    public async Task SetAsync(string key, byte[] value, DistributedCacheEntryOptions options, CancellationToken token = default)
    {
        var until = options.AbsoluteExpirationRelativeToNow ?? throw new NotSupportedException("A note is kept for a time that is given.");
        (await Kept.KeepNoteAsync(key, Encoding.UTF8.GetString(value), _time.GetUtcNow() + until, token)).Require();
    }

    public async Task RemoveAsync(string key, CancellationToken token = default) =>
        (await Kept.KeepNoteAsync(key, null, _time.GetUtcNow(), token)).Require();

    public Task RefreshAsync(string key, CancellationToken token = default) => Task.CompletedTask;

    public byte[]? Get(string key) => throw OnlyAsync();

    public void Set(string key, byte[] value, DistributedCacheEntryOptions options) => throw OnlyAsync();

    public void Refresh(string key) => throw OnlyAsync();

    public void Remove(string key) => throw OnlyAsync();

    private static NotSupportedException OnlyAsync() => new("An actor is asked without blocking a thread.");
}
