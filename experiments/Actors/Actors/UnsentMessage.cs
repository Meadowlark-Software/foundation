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

    /// <summary>Gets the span of the handler that sent it, if it is traced.</summary>
    public string? Trace { get; init; } = Activity.Current?.Id;

    /// <summary>Gets the request it is the reply to, if it is a reply and not a message of the receiver's protocol.</summary>
    public CommandId? RepliesTo { get; init; }
}
