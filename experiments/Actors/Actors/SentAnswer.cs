namespace Meadowlark.Foundation.Actors;

/// <summary>What came back once a message that was sent is handled.</summary>
/// <param name="Reply">The reply, if the message wants one and it is there already.</param>
/// <param name="IsLater">Whether the reply comes later, in a message of its own.</param>
internal sealed record SentAnswer(byte[]? Reply, bool IsLater)
{
    /// <summary>Gets the span that sent the message, if it is traced.</summary>
    public string? Trace { get; init; }

    public static SentAnswer None { get; } = new(null, false);
}
