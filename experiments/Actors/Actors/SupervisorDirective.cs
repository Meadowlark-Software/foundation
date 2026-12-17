namespace Meadowlark.Foundation.Actors;

/// <summary>What happens to an actor when handling a message or signal throws.</summary>
public closed record SupervisorDirective
{
    /// <summary>Keep the instance and its state, and handle the next message.</summary>
    public sealed record Resume : SupervisorDirective;

    /// <summary>
    /// Stop the actor's children and replace the instance with a new one from its factory, unless it has already
    /// restarted <paramref name="MaxRestarts"/> times within <paramref name="Within"/>, when it stops instead.
    /// </summary>
    /// <param name="MaxRestarts">The most restarts allowed within the window.</param>
    /// <param name="Within">The window.</param>
    public sealed record Restart(int MaxRestarts, TimeSpan Within) : SupervisorDirective;

    /// <summary>Stop the actor.</summary>
    public sealed record Stop : SupervisorDirective;

    /// <summary>Stop the actor and fail its parent with the same exception; a top-level actor only stops.</summary>
    public sealed record Escalate : SupervisorDirective;
}
