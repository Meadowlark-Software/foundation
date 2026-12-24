namespace Meadowlark.Foundation.Actors;

/// <summary>Runs actors: a node, or in a test the test kit.</summary>
/// <remarks>An app that serves its actors in one method that takes this can run the same ones in its tests.</remarks>
public interface IActorHost
{
    /// <summary>
    /// Serves a kind, starting each of its actors at the first message to its key. A projection or reaction is also given its events,
    /// and remembers how far it has read, whichever nodes serve it.
    /// </summary>
    /// <typeparam name="TActor">The actor's class.</typeparam>
    /// <typeparam name="TMessage">The kind's protocol.</typeparam>
    /// <typeparam name="TKey">The type of its keys.</typeparam>
    /// <param name="kind">The kind.</param>
    /// <param name="factory">Makes the actor of a key, a new one each time, as it is called again on each restart.</param>
    /// <param name="options">Each actor's mailbox and supervision, or <see cref="SpawnOptions.Default"/>. No event can be set aside.</param>
    void Serve<TActor, TMessage, TKey>(ActorKind<TMessage, TKey> kind, Func<TKey, TActor> factory, SpawnOptions? options = null)
        where TActor : class, IActorRole<TMessage>;
}
