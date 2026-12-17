namespace Meadowlark.Foundation.Actors;

/// <summary>Whether an actor's mailbox took a message.</summary>
public closed record TellOutcome
{
    /// <summary>The mailbox took the message.</summary>
    public sealed record Delivered : TellOutcome;

    /// <summary>The mailbox was full.</summary>
    public sealed record MailboxFull : TellOutcome;

    /// <summary>The actor has stopped, or is stopping.</summary>
    public sealed record Stopped : TellOutcome;
}
