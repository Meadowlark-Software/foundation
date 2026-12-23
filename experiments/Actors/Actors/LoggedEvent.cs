namespace Meadowlark.Foundation.Actors;

/// <summary>Represents an event as a log keeps it.</summary>
/// <param name="Number">Its place in the stream. Numbers only grow, but may skip some.</param>
/// <param name="Key">What it is about.</param>
/// <param name="Json">The event.</param>
/// <param name="PublishedAt">When it was published, the same at each reading.</param>
public sealed record LoggedEvent(ulong Number, string Key, byte[] Json, DateTimeOffset PublishedAt)
{
    /// <summary>Gets when it was published, to the millisecond, as that is how it goes on to an actor.</summary>
    public DateTimeOffset PublishedAt { get; } = DateTimeOffset.FromUnixTimeMilliseconds(PublishedAt.ToUnixTimeMilliseconds());
}
