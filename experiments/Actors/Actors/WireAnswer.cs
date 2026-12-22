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
}
