namespace Meadowlark.Foundation.Actors;

/// <summary>Represents an event as a log keeps it.</summary>
/// <param name="Number">Its place in the stream. Numbers only grow, but may skip some.</param>
/// <param name="Key">What it is about.</param>
/// <param name="Json">The event.</param>
public sealed record LoggedEvent(ulong Number, string Key, byte[] Json);
