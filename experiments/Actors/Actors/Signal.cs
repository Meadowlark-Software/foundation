namespace Meadowlark.Foundation.Actors;

/// <summary>A change in an actor's life, handled by <see cref="IActor{TMessage}.OnSignal"/>.</summary>
public closed record Signal
{
    /// <summary>The actor is about to handle its first message.</summary>
    public sealed record Started : Signal;

    /// <summary>A new instance replaced one that failed, and is about to handle the next message.</summary>
    /// <param name="Cause">The failure that caused the restart.</param>
    public sealed record Restarted(Exception Cause) : Signal;

    /// <summary>The actor is stopping, and its children have stopped.</summary>
    public sealed record Stopping : Signal;

    /// <summary>A watched actor has stopped.</summary>
    /// <param name="Actor">The actor that stopped.</param>
    public sealed record Terminated(ActorPath Actor) : Signal;
}
