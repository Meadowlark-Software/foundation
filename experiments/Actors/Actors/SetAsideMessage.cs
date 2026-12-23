namespace Meadowlark.Foundation.Actors;

/// <summary>A message an actor kept failing to handle.</summary>
/// <param name="Command">Which durable command it was.</param>
/// <param name="Json">The message.</param>
internal sealed record SetAsideMessage(CommandId Command, byte[] Json);
