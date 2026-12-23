using System.Diagnostics;

namespace Meadowlark.Foundation.Actors;

/// <summary>A message saved with its sender's state, until its receiver has handled it.</summary>
/// <param name="Number">Its place among all its sender has sent.</param>
/// <param name="Kind">The receiver's kind.</param>
/// <param name="Key">The receiver's key.</param>
/// <param name="Json">The message.</param>
/// <param name="WantsReply">Whether it is a request whose reply its sender handles.</param>
internal sealed record UnsentMessage(ulong Number, string Kind, string Key, byte[] Json, bool WantsReply)
{
    /// <summary>The kind that stands for an ask, whose key is where that waits, as node/id.</summary>
    public const string ToAsk = "";

    // No kind's name has a slash.
    private const string ToStream = "events/";

    /// <summary>Gets the name of the stream this is an event for, if it is one and not a message.</summary>
    public string? Stream => Kind.StartsWith(ToStream, StringComparison.Ordinal) ? Kind[ToStream.Length..] : null;

    /// <summary>Gets the span of the handler that sent it, if it is traced.</summary>
    public string? Trace { get; init; } = Activity.Current?.Id;

    /// <summary>Gets the request it is the reply to, if it is a reply and not a message of the receiver's protocol.</summary>
    public CommandId? RepliesTo { get; init; }

    /// <summary>Gets when it was published, if it is an event.</summary>
    public DateTimeOffset? PublishedAt { get; init; }

    /// <summary>Makes an event to publish, which its outbox then numbers.</summary>
    public static UnsentMessage Event(string stream, string key, byte[] json, DateTimeOffset publishedAt) =>
        new(Number: 0, Kind: ToStream + stream, Key: key, Json: json, WantsReply: false) { PublishedAt = publishedAt };
}
