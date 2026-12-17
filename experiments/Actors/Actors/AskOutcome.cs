namespace Meadowlark.Foundation.Actors;

/// <summary>The reply to a request, or why there is none.</summary>
/// <typeparam name="TReply">The reply's type.</typeparam>
public closed record AskOutcome<TReply>
{
    /// <summary>The actor replied.</summary>
    /// <param name="Value">The reply.</param>
    public sealed record Replied(TReply Value) : AskOutcome<TReply>;

    /// <summary>The actor had stopped, or was stopping, so the request was not delivered.</summary>
    public sealed record Stopped : AskOutcome<TReply>;

    /// <summary>
    /// The mailbox had no room, or no reply came, in time. A request that was delivered may still be handled, and its
    /// reply is then dropped.
    /// </summary>
    public sealed record TimedOut : AskOutcome<TReply>;
}
