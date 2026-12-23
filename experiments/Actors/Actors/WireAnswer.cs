namespace Meadowlark.Foundation.Actors;

/// <summary>What became of a message sent to another node.</summary>
internal enum WireAnswer
{
    Accepted,
    MailboxFull,
    Stopped,
    Refused,
    Handled,
    Failed,
    TimedOut,

    /// <summary>The actor is not on the node that was asked, which did nothing.</summary>
    Moved,
}
