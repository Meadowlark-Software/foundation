using Microsoft.EntityFrameworkCore;

namespace Meadowlark.Foundation.Persistence.Postgres;

/// <summary>
/// Runs work again when Postgres fails it as a serialization failure or deadlock, so it sees what the winner did. Unlike
/// <see cref="ISerializableWork"/>, it opens no transaction: the body opens its own, at the isolation level it needs,
/// and commits it, or runs without one.
/// </summary>
public interface ICollisionRetry
{
    /// <summary>Runs <paramref name="body"/> until it gets through, up to a few attempts, and returns what it returns.</summary>
    /// <remarks>
    /// Before the next attempt, changes the context tracked in a failed one are cleared and a transaction the body left
    /// open on it is rolled back. Each attempt must be safe to run again: a transaction the body committed stays.
    /// </remarks>
    Task<T> RunAsync<T>(DbContext context, Func<CancellationToken, Task<T>> body, CancellationToken cancellationToken);

    /// <summary>Runs <paramref name="body"/> until it gets through, up to a few attempts.</summary>
    Task RunAsync(DbContext context, Func<CancellationToken, Task> body, CancellationToken cancellationToken);
}
