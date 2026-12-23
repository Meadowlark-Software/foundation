namespace Meadowlark.Foundation.Actors;

/// <summary>Defines where the events of streams are kept.</summary>
/// <remarks>It sets its own time limits, and throws when it cannot tell whether it did what was asked.</remarks>
public interface IEventLog
{
    /// <summary>Adds an event to the end of a stream, unless it is there already.</summary>
    /// <param name="stream">The stream's name. It need not exist yet.</param>
    /// <param name="key">What the event is about.</param>
    /// <param name="json">The event.</param>
    /// <param name="publishedAt">When it was published, to keep with it. That may be long before, if the log was down.</param>
    /// <param name="id">
    /// Which event of its publisher's this is. One publisher adds its events about one key in order, each until that succeeds, so a
    /// repeat is of the last that it added.
    /// </param>
    /// <param name="cancellationToken">Stops the wait, though the event may then be added.</param>
    /// <returns>A task that completes when the event is kept.</returns>
    ValueTask AppendAsync(string stream, string key, byte[] json, DateTimeOffset publishedAt, CommandId id, CancellationToken cancellationToken);

    /// <summary>Finds the end of a stream.</summary>
    /// <param name="stream">The stream's name. It need not exist yet.</param>
    /// <param name="cancellationToken">Stops the search.</param>
    /// <returns>Where the stream ends now.</returns>
    ValueTask<EventLogEnd> FindEndAsync(string stream, CancellationToken cancellationToken);

    /// <summary>Reads a stream in order, and goes on as events are added.</summary>
    /// <param name="stream">The stream's name.</param>
    /// <param name="after">The number of the last event not wanted, or 0 for all.</param>
    /// <param name="cancellationToken">Ends the reading, which has no other end.</param>
    /// <returns>The events.</returns>
    IAsyncEnumerable<LoggedEvent> ReadAsync(string stream, ulong after, CancellationToken cancellationToken);
}
