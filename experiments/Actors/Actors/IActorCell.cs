namespace Meadowlark.Foundation.Actors;

/// <summary>What the hierarchy needs of an actor, whatever its protocol.</summary>
internal interface IActorCell
{
    ActorPath Path { get; }

    /// <summary>Gets a task that completes when the actor has stopped, and faults if the runtime itself failed.</summary>
    Task Terminated { get; }

    void Start();

    void RequestStop();

    void PostSignal(Signal signal);

    void EscalateFromChild(Exception error);

    /// <returns><see langword="false"/> when the actor has already stopped.</returns>
    bool AddWatcher(IActorCell watcher);

    void RemoveWatcher(IActorCell watcher);
}
