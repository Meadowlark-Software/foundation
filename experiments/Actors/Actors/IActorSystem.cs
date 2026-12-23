namespace Meadowlark.Foundation.Actors;

/// <summary>The root of a hierarchy of actors; disposing it stops them all.</summary>
public interface IActorSystem : IAsyncDisposable
{
    /// <summary>Starts a top-level actor.</summary>
    /// <typeparam name="TMessage">The actor's protocol.</typeparam>
    /// <param name="name">The actor's name, unique among top-level actors, without <c>/</c>.</param>
    /// <param name="factory">Makes the actor, again on each restart.</param>
    /// <param name="options">The actor's mailbox and supervision, or <see cref="SpawnOptions.Default"/>.</param>
    /// <returns>The actor's address.</returns>
    IActorRef<TMessage> Spawn<TMessage>(string name, Func<IActor<TMessage>> factory, SpawnOptions? options = null);

    /// <summary>Stops an actor and its children, and waits until they have stopped.</summary>
    /// <typeparam name="TMessage">The actor's protocol.</typeparam>
    /// <param name="actor">The actor.</param>
    /// <returns>A task that completes when the actor has stopped.</returns>
    Task StopAsync<TMessage>(IActorRef<TMessage> actor);
}
