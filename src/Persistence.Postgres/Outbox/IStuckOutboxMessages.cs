using Microsoft.EntityFrameworkCore;

namespace Meadowlark.Foundation.Persistence.Postgres.Outbox;

/// <summary>
/// Provides methods that list and retry the events of <typeparamref name="TContext"/>'s outbox whose deliveries failed
/// <see cref="OutboxSettings.MaxAttempts"/> times.
/// </summary>
/// <typeparam name="TContext">The context whose outbox holds the events.</typeparam>
/// <remarks>Use it for a status page, and to retry events once their handler is fixed.</remarks>
public interface IStuckOutboxMessages<TContext>
    where TContext : DbContext
{
    /// <summary>Lists every stuck event, oldest first, without its payload.</summary>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task whose result is the stuck events.</returns>
    Task<IReadOnlyList<StuckOutboxMessage>> ListAsync(CancellationToken cancellationToken);

    /// <summary>Makes a stuck event due for delivery now and resets its attempt count.</summary>
    /// <param name="id">The ID of the stuck event.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>
    /// A task whose result is <see langword="true"/> if a stuck event has <paramref name="id"/>; otherwise,
    /// <see langword="false"/>.
    /// </returns>
    /// <remarks>A later pass of the delivery job delivers the event.</remarks>
    Task<bool> RetryAsync(long id, CancellationToken cancellationToken);

    /// <summary>Makes every stuck event due for delivery now and resets its attempt count.</summary>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task whose result is the number of events made due.</returns>
    /// <remarks>Later passes of the delivery job deliver the events.</remarks>
    Task<int> RetryAllAsync(CancellationToken cancellationToken);
}

/// <summary>Represents an outbox event set aside as stuck.</summary>
public sealed record StuckOutboxMessage
{
    /// <summary>Gets the event's row ID.</summary>
    public required long Id { get; init; }

    /// <summary>Gets the name the event's type was added with.</summary>
    public required string Type { get; init; }

    /// <summary>Gets the time the event was saved.</summary>
    public required DateTimeOffset CreatedAt { get; init; }

    /// <summary>Gets the number of failed deliveries.</summary>
    public required int Attempts { get; init; }

    /// <summary>Gets the error of the latest failed delivery.</summary>
    public string? LastError { get; init; }
}
