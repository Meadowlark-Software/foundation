namespace Meadowlark.Foundation.Actors;

/// <summary>A message saved with its sender's state, until its receiver has handled it.</summary>
/// <param name="Number">Its place among all its sender has sent.</param>
/// <param name="Kind">The receiver's kind.</param>
/// <param name="Key">The receiver's key.</param>
/// <param name="Json">The message.</param>
/// <param name="WantsReply">Whether it is a request whose reply its sender handles.</param>
internal sealed record UnsentMessage(ulong Number, string Kind, string Key, byte[] Json, bool WantsReply);
