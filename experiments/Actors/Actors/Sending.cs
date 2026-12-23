using System.Diagnostics;

namespace Meadowlark.Foundation.Actors;

/// <summary>How a message was sent to another node.</summary>
/// <param name="Confirm">What the sender waits for.</param>
/// <param name="Wait">For how long.</param>
internal sealed record Sending(WireConfirm Confirm, TimeSpan Wait)
{
    /// <summary>Gets which durable command it is, if one.</summary>
    public CommandId? Command { get; init; }

    /// <summary>Gets the event, if it is one from a stream and no message.</summary>
    public GivenEvent? Event { get; init; }

    /// <summary>Gets when it was given, if it must not be handled long after.</summary>
    public DateTimeOffset? SentAt { get; init; }

    /// <summary>Gets how many times it was sent before, and its handler failed.</summary>
    public int Failures { get; init; }

    /// <summary>Gets a value indicating whether its reply is to come with the answer.</summary>
    public bool WantsReply { get; init; }

    /// <summary>Gets the request it is the reply to, if it is a reply that comes later than the request was handled.</summary>
    public CommandId? RepliesTo { get; init; }

    /// <summary>Gets the span that sent it, if it is traced.</summary>
    public string? Trace { get; init; } = Activity.Current?.Id;

    /// <summary>Gets where its reply goes, if it was asked.</summary>
    public string? ReplyTo { get; init; }

    /// <summary>Gets the reply its asker has, if it follows the actor.</summary>
    public KnownReply? Known { get; init; }
}
