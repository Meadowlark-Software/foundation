namespace Meadowlark.Foundation.Actors;

/// <summary>A message an actor set aside, as it kept failing to handle it.</summary>
/// <typeparam name="TMessage">The actor's protocol.</typeparam>
/// <typeparam name="TKey">The type of its keys.</typeparam>
/// <param name="Key">The actor's key.</param>
/// <param name="Command">Which message it is.</param>
/// <param name="Message">The message, or why it can no longer be read.</param>
public sealed record SetAside<TMessage, TKey>(TKey Key, CommandId Command, DecodeOutcome<TMessage> Message);
