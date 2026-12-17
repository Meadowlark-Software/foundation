using Microsoft.EntityFrameworkCore;

namespace Meadowlark.Foundation.Persistence.Postgres.Outbox;

/// <summary>Defines a method that adds events to deliver once <typeparamref name="TContext"/>'s changes are saved.</summary>
/// <typeparam name="TContext">The context whose outbox table holds the events.</typeparam>
/// <remarks>Events are rows of the outbox table, so they commit with the data they describe, or not at all.</remarks>
public interface IOutbox<TContext>
    where TContext : DbContext
{
    /// <summary>Adds an event to the context. It is written by the context's next save and delivered after.</summary>
    /// <typeparam name="TEvent">The type of the event.</typeparam>
    /// <param name="message">The event to deliver.</param>
    /// <exception cref="InvalidOperationException">The event type was not added with <c>AddOutboxEvent</c> for this context.</exception>
    void Add<TEvent>(TEvent message)
        where TEvent : class;
}
