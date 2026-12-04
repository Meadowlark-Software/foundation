namespace Meadowlark.Foundation.Persistence.Postgres.Outbox;

/// <summary>Handles an event delivered from an outbox, at least once: a handler must cope with the same event twice.</summary>
public interface IOutboxHandler<in TEvent>
    where TEvent : class
{
    /// <summary>Handles one event; when it throws, the event is delivered again later.</summary>
    Task HandleAsync(TEvent message, CancellationToken cancellationToken);
}
