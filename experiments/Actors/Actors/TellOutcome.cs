namespace Meadowlark.Foundation.Actors;

/// <summary>Whether a message was accepted for an actor. Accepted never means handled.</summary>
public closed record TellOutcome
{
    /// <summary>The mailbox took the message or, from a plain tell to another process, the transport did.</summary>
    public sealed record Accepted : TellOutcome;

    /// <summary>The mailbox was full.</summary>
    public sealed record MailboxFull : TellOutcome;

    /// <summary>The actor has stopped, or is stopping.</summary>
    public sealed record Stopped : TellOutcome;

    /// <summary>The actor lives on a node that did not answer. It may still have taken the message.</summary>
    /// <param name="Node">The node that owns the actor.</param>
    public sealed record Unreachable(string Node) : TellOutcome;

    /// <summary>The node that was asked cannot take the message, such as one built with another version of the protocol.</summary>
    /// <param name="Reason">What it refused, and what it expected.</param>
    public sealed record Refused(string Reason) : TellOutcome;
}
