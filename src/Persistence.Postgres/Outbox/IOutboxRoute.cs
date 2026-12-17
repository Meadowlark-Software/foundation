namespace Meadowlark.Foundation.Persistence.Postgres.Outbox;

/// <summary>Defines how one event type of a context's outbox is delivered to its handler.</summary>
// No member uses TContext: it makes each context's routes a service type of their own, so the container gives a context's
// outbox its own routes and not another's.
// ReSharper disable once UnusedTypeParameter
internal interface IOutboxRoute<TContext>
{
    Type EventType { get; }

    Task DeliverAsync(string payload, CancellationToken cancellationToken);
}
