namespace Meadowlark.Foundation.Actors;

/// <summary>The reply to a request, or why there is none.</summary>
/// <typeparam name="TReply">The reply's type.</typeparam>
public closed record AskOutcome<TReply>
{
    /// <summary>The actor replied.</summary>
    /// <param name="Value">The reply.</param>
    public sealed record Replied(TReply Value) : AskOutcome<TReply>;

    /// <summary>The request was not accepted, or its actor stopped before handling it.</summary>
    /// <param name="Reason">Why.</param>
    public sealed record NotAccepted(TellOutcome Reason) : AskOutcome<TReply>;

    /// <summary>
    /// The handler threw, or its actor's state could not be saved. The actor's supervision was given the error, which is
    /// not told here, as the asker may be another process. For a question <c>after:</c> an actor, that may be on an event before.
    /// </summary>
    /// <remarks>
    /// Some of what the handler did may stand: what it did outside the actor's state, or a save whose answer was lost.
    /// </remarks>
    public sealed record Failed : AskOutcome<TReply>;

    /// <summary>
    /// The mailbox had no room, or no reply came, in time. A request that was accepted may still be handled, and its
    /// reply is then dropped.
    /// </summary>
    public sealed record TimedOut : AskOutcome<TReply>;

    /// <summary>Gets the reply, for a caller to which its absence is a bug.</summary>
    /// <returns>The reply; any other outcome throws <see cref="InvalidOperationException"/>.</returns>
    public TReply Require() => this is Replied replied
        ? replied.Value
        : throw new InvalidOperationException($"Expected a reply of type {typeof(TReply)}, but the outcome was {this}."
            + (this is Failed ? $" What went wrong was told to {nameof(ActorNodeOptions.ActorFailed)}, where the actor lives." : string.Empty));
}
