namespace Meadowlark.Foundation.Persistence.Postgres.Outbox;

/// <summary>Defines how one event type of a context's outbox is delivered to its handler.</summary>
// No member uses TContext. It gives each context's routes their own service type, so the container resolves only that
// context's routes for its outbox.
// ReSharper disable once UnusedTypeParameter
internal interface IOutboxRoute<TContext>
{
    Type EventType { get; }

    Task DeliverAsync(string payload, CancellationToken cancellationToken);
}
