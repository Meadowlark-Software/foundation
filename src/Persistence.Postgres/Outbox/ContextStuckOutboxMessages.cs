using Microsoft.EntityFrameworkCore;

namespace Meadowlark.Foundation.Persistence.Postgres.Outbox;

/// <summary>Provides an <see cref="IStuckOutboxMessages{TContext}"/> that reads and retries stuck events through the context.</summary>
internal sealed class ContextStuckOutboxMessages<TContext> : IStuckOutboxMessages<TContext>
    where TContext : DbContext
{
    private readonly TContext _context;
    private readonly int _maxAttempts;
    private readonly TimeProvider _time;

    public ContextStuckOutboxMessages(TContext context, OutboxEvents<TContext> events, TimeProvider time)
    {
        _context = context;
        _maxAttempts = events.Settings.MaxAttempts;
        _time = time;
    }

    public async Task<IReadOnlyList<StuckOutboxMessage>> ListAsync(CancellationToken cancellationToken) =>
        await Stuck()
            .OrderBy(message => message.Id)
            .Select(message => new StuckOutboxMessage
            {
                Id = message.Id,
                Type = message.Type,
                CreatedAt = message.CreatedAt,
                Attempts = message.Attempts,
                LastError = message.LastError,
            })
            .ToListAsync(cancellationToken);

    public async Task<bool> RetryAsync(long id, CancellationToken cancellationToken) =>
        await Retry(Stuck().Where(message => message.Id == id), cancellationToken) > 0;

    public Task<int> RetryAllAsync(CancellationToken cancellationToken) => Retry(Stuck(), cancellationToken);

    private IQueryable<OutboxMessage> Stuck() => _context.Set<OutboxMessage>().Where(message => message.Attempts >= _maxAttempts);

    private Task<int> Retry(IQueryable<OutboxMessage> messages, CancellationToken cancellationToken)
    {
        var now = _time.GetUtcNow();
        return messages.ExecuteUpdateAsync(
            update => update.SetProperty(message => message.Attempts, 0).SetProperty(message => message.NextAttemptAt, now),
            cancellationToken);
    }
}
