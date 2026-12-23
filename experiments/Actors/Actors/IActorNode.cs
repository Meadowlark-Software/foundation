namespace Meadowlark.Foundation.Actors;

/// <summary>One process among those that share actors, which finds an actor by kind and key wherever it lives.</summary>
/// <remarks>Disposing it stops its own actors; those of other nodes run on.</remarks>
public interface IActorNode : IAsyncDisposable
{
    /// <summary>Serves a kind, starting each of its actors at the first message to its key.</summary>
    /// <typeparam name="TActor">The actor's class.</typeparam>
    /// <typeparam name="TMessage">The kind's protocol.</typeparam>
    /// <typeparam name="TKey">The type of its keys.</typeparam>
    /// <param name="kind">The kind.</param>
    /// <param name="factory">Makes the actor of a key, a new one each time, as it is called again on each restart.</param>
    /// <param name="options">Each actor's mailbox and supervision, or <see cref="SpawnOptions.Default"/>.</param>
    void Serve<TActor, TMessage, TKey>(ActorKind<TMessage, TKey> kind, Func<TKey, TActor> factory, SpawnOptions? options = null)
        where TActor : class, IActor<TMessage>;

    /// <summary>Serves a projection or reaction, which is given the events of a stream.</summary>
    /// <typeparam name="TActor">The actor's class.</typeparam>
    /// <typeparam name="TMessage">The kind's protocol.</typeparam>
    /// <typeparam name="TKey">The type of its keys.</typeparam>
    /// <typeparam name="TEvent">The union of the stream's events.</typeparam>
    /// <typeparam name="TAbout">What an event is about.</typeparam>
    /// <param name="kind">The kind. It remembers how far it has read, whichever nodes serve it.</param>
    /// <param name="stream">The stream.</param>
    /// <param name="factory">Makes the actor of a key, a new one each time, as it is called again on each restart.</param>
    /// <param name="options">Each actor's mailbox and supervision, or <see cref="SpawnOptions.Default"/>. No event can be set aside.</param>
    void Serve<TActor, TMessage, TKey, TEvent, TAbout>(
        ActorKind<TMessage, TKey> kind, EventStream<TEvent, TAbout> stream, Func<TKey, TActor> factory, SpawnOptions? options = null)
        where TActor : IActor<TMessage>, IEventReader<TEvent, TAbout, TKey, TMessage>;

    /// <summary>Joins the other nodes, once every kind is served.</summary>
    /// <param name="cancellationToken">Stops the start.</param>
    /// <returns>A task that completes when other nodes can reach this one.</returns>
    Task StartAsync(CancellationToken cancellationToken);

    /// <summary>Gets the address of an actor. It need not be running, and nothing is sent yet.</summary>
    /// <typeparam name="TMessage">The kind's protocol.</typeparam>
    /// <typeparam name="TKey">The type of its keys.</typeparam>
    /// <param name="kind">The kind.</param>
    /// <param name="key">The actor's key, not empty and without <c>/</c>.</param>
    /// <returns>The address.</returns>
    IActorRef<TMessage> Get<TMessage, TKey>(ActorKind<TMessage, TKey> kind, TKey key);
}
