using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

public sealed class MigratedElsewhereTests
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(60);

    private readonly PostgresServer _server;

    public MigratedElsewhereTests(PostgresServer server)
    {
        _server = server;
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    // A database migrated with every context's history in public, as before Persistence.Postgres 0.3.0, found no
    // history in the context's own schema, and the job applied the first migration again, failing on a table that exists.
    [Fact]
    public async Task AContextWhoseTablesExistButWhoseHistoryIsElsewhereIsRefusedNamingWhereToLook()
    {
        var database = await _server.CreateDatabaseAsync(Token);
        await RunAsync(MigrationHost(database, TestHosts.Orders with { HistorySchema = "public" }));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => RunAsync(MigrationHost(database, TestHosts.Orders)));

        Assert.StartsWith($"{nameof(OrdersContext)} has no migration recorded in its history table __EFMigrationsHistory, but its tables \"orders\".\"Items\" already exist", error.Message, StringComparison.Ordinal);
        Assert.Contains("PostgresContext.HistorySchema", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AContextMigratedWhereItsHistoryIsMigratesAgainWithNothingToDo()
    {
        var database = await _server.CreateDatabaseAsync(Token);
        var orders = TestHosts.Orders with { HistorySchema = "public" };
        await RunAsync(MigrationHost(database, orders));

        await RunAsync(MigrationHost(database, orders));
    }

    private static HostApplicationBuilder MigrationHost(string database, PostgresContext orders)
    {
        var builder = TestHosts.Builder(database);
        builder.AddPostgresContext<OrdersContext>(orders);
        builder.AddPostgresMigration<OrdersContext>();
        builder.AddPostgresMigrationJob();
        return builder;
    }

    private static async Task RunAsync(HostApplicationBuilder builder)
    {
        using var host = builder.Build();
        await host.RunAsync(Token).WaitAsync(Patience, TimeProvider.System, Token);
    }
}
