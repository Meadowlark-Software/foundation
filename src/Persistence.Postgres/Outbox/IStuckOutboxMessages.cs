using Microsoft.EntityFrameworkCore;

namespace Meadowlark.Foundation.Persistence.Postgres.Outbox;

/// <summary>
/// The events of <typeparamref name="TContext"/>'s outbox whose deliveries failed <see cref="OutboxSettings.MaxAttempts"/>
/// times and were set aside, for a status page to show and, once their handler is fixed, to try again.
/// </summary>
public interface IStuckOutboxMessages<TContext>
    where TContext : DbContext
{
    /// <summary>Every stuck event, oldest first, without its payload.</summary>
    Task<IReadOnlyList<StuckOutboxMessage>> ListAsync(CancellationToken cancellationToken);

    /// <summary>Tries the stuck event <paramref name="id"/> again at once, from its first attempt; false when no stuck event has it.</summary>
    Task<bool> RetryAsync(long id, CancellationToken cancellationToken);

    /// <summary>Tries every stuck event again at once, each from its first attempt, and says how many there were.</summary>
    Task<int> RetryAllAsync(CancellationToken cancellationToken);
}

/// <summary>An event of an outbox set aside as stuck.</summary>
public sealed record StuckOutboxMessage
{
    /// <summary>Its row's ID.</summary>
    public required long Id { get; init; }

    /// <summary>The name its type was added with.</summary>
    public required string Type { get; init; }

    /// <summary>When it was saved.</summary>
    public required DateTimeOffset CreatedAt { get; init; }

    /// <summary>How many deliveries failed.</summary>
    public required int Attempts { get; init; }

    /// <summary>Why the last one failed.</summary>
    public string? LastError { get; init; }
}
