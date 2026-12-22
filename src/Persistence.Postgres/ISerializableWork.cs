using Microsoft.EntityFrameworkCore;

namespace Meadowlark.Foundation.Persistence.Postgres;

/// <summary>
/// Provides methods that run work in a Serializable transaction, retrying it after a serialization failure or deadlock.
/// </summary>
/// <remarks>
/// Each attempt runs in its own transaction. The body must commit it with
/// <c>context.Database.CommitTransactionAsync</c>; if the body returns or throws without committing, the transaction is
/// rolled back. Work is retried as <see cref="ICollisionRetry"/> does, with the same <see cref="CollisionRetrySettings"/>.
/// </remarks>
public interface ISerializableWork
{
    /// <summary>Runs <paramref name="body"/> in a Serializable transaction, retrying it after a collision.</summary>
    /// <typeparam name="T">The type of the body's result.</typeparam>
    /// <param name="context">The context the transaction is opened on.</param>
    /// <param name="body">The work to run.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task whose result is the result of the attempt that succeeded.</returns>
    /// <remarks>The context's tracked changes are cleared before each retry.</remarks>
    Task<T> RunAsync<T>(DbContext context, Func<CancellationToken, Task<T>> body, CancellationToken cancellationToken);

    /// <summary>Runs <paramref name="body"/> in a Serializable transaction, retrying it after a collision.</summary>
    /// <param name="context">The context the transaction is opened on.</param>
    /// <param name="body">The work to run.</param>
    /// <param name="cancellationToken">The token to monitor for cancellation requests.</param>
    /// <returns>A task that represents the asynchronous operation.</returns>
    /// <remarks>The context's tracked changes are cleared before each retry.</remarks>
    Task RunAsync(DbContext context, Func<CancellationToken, Task> body, CancellationToken cancellationToken);
}
