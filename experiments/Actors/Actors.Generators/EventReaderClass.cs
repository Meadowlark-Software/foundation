namespace Meadowlark.Foundation.Actors.Generators;

/// <summary>What the generator writes for an actor that reads events.</summary>
/// <param name="Event">The union of events.</param>
/// <param name="IsProjection">Whether it is a projection, and not a reaction.</param>
internal sealed record EventReaderClass(string Event, bool IsProjection);
