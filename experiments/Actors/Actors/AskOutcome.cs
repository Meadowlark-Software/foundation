namespace Meadowlark.Foundation.Actors;

/// <summary>The reply to a request, or why there is none.</summary>
/// <typeparam name="TReply">The reply's type.</typeparam>
public closed record AskOutcome<TReply>
{
    /// <summary>The actor replied.</summary>
    /// <param name="Value">The reply.</param>
    public sealed record Replied(TReply Value) : AskOutcome<TReply>;

    /// <summary>The request was not accepted.</summary>
    /// <param name="Reason">Why.</param>
    public sealed record NotAccepted(TellOutcome Reason) : AskOutcome<TReply>;

    /// <summary>
    /// The mailbox had no room, or no reply came, in time. A request that was accepted may still be handled, and its
    /// reply is then dropped.
    /// </summary>
    public sealed record TimedOut : AskOutcome<TReply>;

    /// <summary>Gets the reply, for a caller to which its absence is a bug.</summary>
    /// <returns>The reply; any other outcome throws <see cref="InvalidOperationException"/>.</returns>
    public TReply Require() => this is Replied replied
        ? replied.Value
        : throw new InvalidOperationException($"Expected a reply of type {typeof(TReply)}, but the outcome was {this}.");
}
