using System.Data;
using Meadowlark.Foundation.Persistence.Postgres.Testing;
using Microsoft.EntityFrameworkCore.Storage;

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

public sealed class TestSerializableWorkTests
{
    private readonly TestDatabase<OrdersContext> _database = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task WorkRunsInASerializableTransaction()
    {
        await using var context = await _database.CreateContextAsync(Token);

        var isolation = await TestSerializableWork.Instance.RunAsync(
            context,
            _ => Task.FromResult(context.Database.CurrentTransaction?.GetDbTransaction().IsolationLevel),
            Token);

        Assert.Equal(IsolationLevel.Serializable, isolation);
    }
}
