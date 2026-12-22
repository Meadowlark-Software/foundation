namespace Meadowlark.Foundation.Actors;

/// <summary>How a message was sent to another node.</summary>
/// <param name="Confirm">What the sender waits for.</param>
/// <param name="Wait">For how long.</param>
/// <param name="Command">Which durable command it is, if one.</param>
internal sealed record Sending(WireConfirm Confirm, TimeSpan Wait, CommandId? Command);
