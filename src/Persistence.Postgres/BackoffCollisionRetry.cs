using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Meadowlark.Foundation.Persistence.Postgres;

/// <summary>Retries a collided attempt after a short wait that grows with each attempt.</summary>
internal sealed class BackoffCollisionRetry : ICollisionRetry
{
    /// <summary>The failures another attempt can get past, since each came of another transaction running at the same time.</summary>
    private static readonly string[] RetryableSqlStates = [PostgresErrorCodes.SerializationFailure, PostgresErrorCodes.DeadlockDetected];

    private readonly CollisionRetrySettings _settings;
    private readonly TimeProvider _time;

    public BackoffCollisionRetry(CollisionRetrySettings settings, TimeProvider time)
    {
        _settings = settings;
        _time = time;
    }

    public async Task<T> RunAsync<T>(DbContext context, Func<CancellationToken, Task<T>> body, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await body(cancellationToken);
            }
            catch (Exception exception) when (attempt < _settings.MaxAttempts && IsCollision(exception))
            {
                // The next attempt cannot begin a transaction while the failed one's is still open.
                if (context.Database.CurrentTransaction is { } open)
                {
                    await open.DisposeAsync();
                }

                // The failed attempt's changes must not be saved by the next one.
                context.ChangeTracker.Clear();
                await Task.Delay(_settings.WaitStep * attempt, _time, cancellationToken);
            }
        }
    }

    public Task RunAsync(DbContext context, Func<CancellationToken, Task> body, CancellationToken cancellationToken) =>
        RunAsync(context, WorkBody.Returning(body), cancellationToken);

    internal static bool IsCollision(Exception exception)
    {
        for (var inner = exception; inner is not null; inner = inner.InnerException)
        {
            if (inner is DbException { SqlState: { } state } && RetryableSqlStates.Contains(state, StringComparer.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
