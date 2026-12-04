using Microsoft.EntityFrameworkCore;

namespace Meadowlark.Foundation.Persistence.Postgres.Outbox;

/// <summary>
/// Events to deliver once <typeparamref name="TContext"/>'s changes are saved: they are rows of its outbox table, so they
/// commit with the data they describe, or not at all.
/// </summary>
public interface IOutbox<TContext>
    where TContext : DbContext
{
    /// <summary>Adds an event to the context; it is written with the context's next save, and delivered after.</summary>
    /// <exception cref="InvalidOperationException">The event type was not added with <c>AddOutboxEvent</c> for this context.</exception>
    void Add<TEvent>(TEvent message)
        where TEvent : class;
}
