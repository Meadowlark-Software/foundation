namespace Meadowlark.Foundation.Actors;

/// <summary>What is known of an event besides what it says. A reader's <c>Handle</c> and <c>KeysOf</c> may take it after the event.</summary>
/// <typeparam name="TKey">What an event of the stream is about.</typeparam>
/// <param name="Key">What this one is about: the key of the actor that published it.</param>
/// <param name="PublishedAt">When that actor published it, to the millisecond, by its node's clock. Two nodes' clocks may differ a little.</param>
/// <remarks>It is kept with the event, so it is the same each time that a projection is worked out.</remarks>
public sealed record EventInfo<TKey>(TKey Key, DateTimeOffset PublishedAt);
