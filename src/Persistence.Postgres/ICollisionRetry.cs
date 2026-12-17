using Microsoft.EntityFrameworkCore;

namespace Meadowlark.Foundation.Persistence.Postgres;

/// <summary>Provides methods that retry work that fails with a Postgres serialization failure or deadlock.</summary>
/// <remarks>
/// Unlike <see cref="ISerializableWork"/>, it opens no transaction: the body opens and commits its own, at the isolation
/// level it needs, or runs without one.
/// </remarks>
public interface ICollisionRetry
{
    /// <summary>Runs <paramref name="body"/>, retrying it up to <see cref="CollisionRetrySettings.MaxAttempts"/> times in all.</summary>
    /// <typeparam name="T">The type of the body's result.</typeparam>
    /// <param name="context">The context the body uses.</param>
    /// <param name="body">The work to run.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task whose result is the result of the attempt that succeeded.</returns>
    /// <remarks>
    /// Before each retry, the context's tracked changes are cleared and a transaction the body left open is rolled back.
    /// Each attempt must be safe to run again: a transaction the body committed stays committed.
    /// </remarks>
    Task<T> RunAsync<T>(DbContext context, Func<CancellationToken, Task<T>> body, CancellationToken cancellationToken);

    /// <summary>Runs <paramref name="body"/>, retrying it up to <see cref="CollisionRetrySettings.MaxAttempts"/> times in all.</summary>
    /// <param name="context">The context the body uses.</param>
    /// <param name="body">The work to run.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <remarks>The context is reset before each retry as for <see cref="RunAsync{T}"/>.</remarks>
    Task RunAsync(DbContext context, Func<CancellationToken, Task> body, CancellationToken cancellationToken);
}
