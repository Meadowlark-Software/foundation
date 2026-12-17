namespace Meadowlark.Foundation.Persistence.Postgres.Outbox;

/// <summary>Defines a method that handles an event delivered from an outbox.</summary>
/// <typeparam name="TEvent">The type of the event.</typeparam>
/// <remarks>
/// Delivery is at least once and only roughly in order, so a handler must cope with receiving the same event twice.
/// </remarks>
public interface IOutboxHandler<in TEvent>
    where TEvent : class
{
    /// <summary>Handles one event.</summary>
    /// <param name="message">The event to handle.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <remarks>If it throws, the event is delivered again later.</remarks>
    Task HandleAsync(TEvent message, CancellationToken cancellationToken);
}
