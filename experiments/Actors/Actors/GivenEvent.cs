namespace Meadowlark.Foundation.Actors;

/// <summary>What a log says of an event, on its way to an actor that reads it.</summary>
/// <param name="Key">What it is about, as text.</param>
/// <param name="PublishedAt">When it was published.</param>
internal sealed record GivenEvent(string Key, DateTimeOffset PublishedAt);
