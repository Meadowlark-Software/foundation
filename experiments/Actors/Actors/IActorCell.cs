namespace Meadowlark.Foundation.Actors;

/// <summary>What the hierarchy needs of an actor, whatever its protocol.</summary>
internal interface IActorCell
{
    ActorPath Path { get; }

    /// <summary>Gets a task that completes when the actor has stopped, and faults if the runtime itself failed.</summary>
    Task Terminated { get; }

    /// <summary>Gets a value indicating whether the actor takes no more messages, though it may still be finishing.</summary>
    bool IsEnding { get; }

    /// <param name="after">What to wait for first, such as the actor this one replaces; how that ended does not matter.</param>
    void Start(Task after);

    void RequestStop();

    void PostSignal(Signal signal);

    /// <summary>Has the actor's supervision deal with a failure outside its handlers: of a child that escalated, or of work it ran.</summary>
    void Supervise(Exception error);

    /// <returns><see langword="false"/> when the actor has already stopped.</returns>
    bool AddWatcher(IActorCell watcher);

    void RemoveWatcher(IActorCell watcher);

    /// <summary>Has the actor forget a message it sent, now handled, and save that.</summary>
    /// <returns>Whether it did, which it does not if it stops first or cannot save.</returns>
    Task<bool> ForgetSentAsync(CommandId command);
}
