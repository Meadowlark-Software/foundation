using Microsoft.EntityFrameworkCore;

namespace Meadowlark.Foundation.Persistence.Postgres;

/// <summary>
/// Work decided and recorded as one step: each attempt runs in a Serializable transaction of its own, and an attempt
/// Postgres fails as a serialization failure or deadlock is run again, so it sees what the winner did. The body commits
/// with <c>context.Database.CommitTransactionAsync</c> when its work should stand; a body that returns or throws without
/// committing leaves nothing behind.
/// </summary>
public interface ISerializableWork
{
    /// <summary>Runs <paramref name="body"/> until it gets through, up to a few attempts, and returns what it returns.</summary>
    /// <remarks>Changes the context tracked in a failed attempt are cleared before the next.</remarks>
    Task<T> RunAsync<T>(DbContext context, Func<CancellationToken, Task<T>> body, CancellationToken cancellationToken);

    /// <summary>Runs <paramref name="body"/> until it gets through, up to a few attempts.</summary>
    Task RunAsync(DbContext context, Func<CancellationToken, Task> body, CancellationToken cancellationToken);
}
