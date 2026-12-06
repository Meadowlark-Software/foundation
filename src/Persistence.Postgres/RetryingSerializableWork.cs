using System.Data;
using Microsoft.EntityFrameworkCore;

namespace Meadowlark.Foundation.Persistence.Postgres;

/// <summary>Opens a Serializable transaction for each attempt of a collision retry.</summary>
internal sealed class RetryingSerializableWork : ISerializableWork
{
    private readonly ICollisionRetry _retry;

    public RetryingSerializableWork(ICollisionRetry retry)
    {
        _retry = retry;
    }

    public Task<T> RunAsync<T>(DbContext context, Func<CancellationToken, Task<T>> body, CancellationToken cancellationToken) =>
        _retry.RunAsync(
            context,
            async token =>
            {
                await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable, token);
                return await body(token);
            },
            cancellationToken);

    public Task RunAsync(DbContext context, Func<CancellationToken, Task> body, CancellationToken cancellationToken) =>
        RunAsync(
            context,
            async token =>
            {
                await body(token);
                return true;
            },
            cancellationToken);
}
