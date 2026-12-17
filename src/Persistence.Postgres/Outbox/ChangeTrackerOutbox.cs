using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace Meadowlark.Foundation.Persistence.Postgres.Outbox;

/// <summary>Provides an <see cref="IOutbox{TContext}"/> that adds each event to the context's change tracker, so the caller's save writes it.</summary>
internal sealed class ChangeTrackerOutbox<TContext> : IOutbox<TContext>
    where TContext : DbContext
{
    private readonly TContext _context;
    private readonly OutboxEvents<TContext> _events;
    private readonly TimeProvider _time;

    public ChangeTrackerOutbox(TContext context, OutboxEvents<TContext> events, TimeProvider time)
    {
        _context = context;
        _events = events;
        _time = time;
    }

    public void Add<TEvent>(TEvent message)
        where TEvent : class
    {
        var now = _time.GetUtcNow();
        _context.Add(new OutboxMessage
        {
            Type = _events.NameOf(typeof(TEvent)),
            Payload = JsonSerializer.Serialize(message, OutboxJson.Options),
            CreatedAt = now,
            NextAttemptAt = now,
        });
    }
}
