namespace Meadowlark.Foundation.Actors;

/// <summary>An actor system whose actors each read a mailbox of their own, a channel, on the thread pool.</summary>
public sealed class ChannelActorSystem : IActorSystem
{
    private readonly ActorChildren _topLevel;

    /// <summary>Initializes a new instance of the <see cref="ChannelActorSystem"/> class.</summary>
    /// <param name="time">The clock actors read, schedule on and time out asks with.</param>
    /// <param name="actorFailed">What is told of each failure of an actor, such as to log it, as nobody else is. As <see cref="ActorNodeOptions.ActorFailed"/>.</param>
    /// <param name="store">Where actors that keep their state keep it, by their path.</param>
    public ChannelActorSystem(TimeProvider time, Action<ActorPath, Exception> actorFailed, IActorStore? store = null)
    {
        _topLevel = new ActorChildren(parent: null, new ActorRuntime(Time: time, Store: store, Node: null, Failures: new FailureReport(actorFailed)));
    }

    /// <inheritdoc/>
    public IActorRef<TMessage> Spawn<TMessage>(string name, Func<IActor<TMessage>> factory, SpawnOptions? options = null) =>
        _topLevel.Spawn(name, factory, options);

    /// <inheritdoc/>
    public Task StopAsync<TMessage>(IActorRef<TMessage> actor)
    {
        var cell = WatchList.CellOf(actor);
        cell.RequestStop();
        return cell.Terminated;
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync() => await _topLevel.StopAllAsync(close: true).ConfigureAwait(false);
}
