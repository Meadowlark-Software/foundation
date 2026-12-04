namespace Meadowlark.Foundation.Persistence.Postgres.Outbox;

/// <summary>Delivers one event type of a context's outbox to its handler.</summary>
internal interface IOutboxRoute<TContext>
{
    Type EventType { get; }

    Task DeliverAsync(string payload, CancellationToken cancellationToken);
}
