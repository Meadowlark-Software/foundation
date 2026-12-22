namespace Meadowlark.Foundation.Actors;

/// <summary>How a message was sent to another node.</summary>
/// <param name="Confirm">What the sender waits for.</param>
/// <param name="Wait">For how long.</param>
internal sealed record Sending(WireConfirm Confirm, TimeSpan Wait)
{
    /// <summary>Gets which durable command it is, if one.</summary>
    public CommandId? Command { get; init; }

    /// <summary>Gets how many times it was sent before, and its handler failed.</summary>
    public int Failures { get; init; }

    /// <summary>Gets a value indicating whether its reply is to come with the answer.</summary>
    public bool WantsReply { get; init; }

    /// <summary>Gets where its reply goes, if it was asked.</summary>
    public string? ReplyTo { get; init; }
}
