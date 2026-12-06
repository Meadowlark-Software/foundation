using System.Data.Common;
using Microsoft.EntityFrameworkCore;

namespace Meadowlark.Foundation.Persistence.Postgres;

/// <summary>Retries a collided attempt after a short wait that grows with each attempt.</summary>
internal sealed class BackoffCollisionRetry : ICollisionRetry
{
    /// <summary>The most attempts made; the last failure is thrown.</summary>
    internal const int MaxAttempts = 5;

    // "could not serialize access" and "deadlock detected"
    private static readonly string[] RetryableSqlStates = ["40001", "40P01"];

    private static readonly TimeSpan WaitStep = TimeSpan.FromMilliseconds(20);

    private readonly TimeProvider _time;

    public BackoffCollisionRetry(TimeProvider time)
    {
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
            catch (Exception exception) when (attempt < MaxAttempts && IsCollision(exception))
            {
                // The next attempt cannot begin a transaction while the failed one's is still open.
                if (context.Database.CurrentTransaction is { } open)
                {
                    await open.DisposeAsync();
                }

                // The failed attempt's changes must not be saved by the next one.
                context.ChangeTracker.Clear();
                await Task.Delay(WaitStep * attempt, _time, cancellationToken);
            }
        }
    }

    public Task RunAsync(DbContext context, Func<CancellationToken, Task> body, CancellationToken cancellationToken) =>
        RunAsync(
            context,
            async token =>
            {
                await body(token);
                return true;
            },
            cancellationToken);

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
