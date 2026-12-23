namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>What the generator writes for an actor that reads events.</summary>
/// <param name="Event">The union of events.</param>
/// <param name="About">What an event is about.</param>
/// <param name="Key">The type of the actor's own key.</param>
/// <param name="IsProjection">Whether it is a projection, and not a reaction.</param>
/// <param name="KeysTakeInfo">Whether its <c>KeysOf</c> takes an <c>EventInfo</c> after the event.</param>
internal sealed record EventReaderClass(string Event, string About, string Key, bool IsProjection, bool KeysTakeInfo);
