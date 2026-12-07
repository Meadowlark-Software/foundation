using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

public sealed class ContextRegistrationTests
{
    private const string MissingConnection = "missing-db";
    private const string PublicSchema = "public";
    private const string HistoryTable = "\"__EFMigrationsHistory\"";

    private readonly PostgresServer _server;

    public ContextRegistrationTests(PostgresServer server)
    {
        _server = server;
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AContextConnectsWithTheConnectionStringItNames()
    {
        var builder = TestHosts.Builder(await _server.CreateDatabaseAsync(Token));
        builder.AddPostgresContext<OrdersContext>(TestHosts.Orders);
        using var host = builder.Build();
        await using var scope = host.Services.CreateAsyncScope();

        Assert.True(await scope.ServiceProvider.GetRequiredService<OrdersContext>().Database.CanConnectAsync(Token));
    }

    [Fact]
    public void AMissingConnectionStringIsRefusedByName()
    {
        var builder = TestHosts.Builder("Host=unused");

        var error = Assert.Throws<InvalidOperationException>(
            () => builder.AddPostgresContext<OrdersContext>(new PostgresContext { ConnectionStringName = MissingConnection }));

        Assert.Equal($"No connection string named {MissingConnection} is set for OrdersContext; expected ConnectionStrings:{MissingConnection}.", error.Message);
    }

    [Theory]
    [InlineData(true, "items", "item_name")]
    [InlineData(false, "Items", "ItemName")]
    public void SnakeCaseNamesAreUsedUnlessTurnedOff(bool snakeCase, string table, string column)
    {
        var builder = TestHosts.Builder("Host=unused");
        builder.AddPostgresContext<OrdersContext>(TestHosts.Orders with { SnakeCaseNames = snakeCase });
        using var host = builder.Build();
        using var scope = host.Services.CreateScope();

        var item = scope.ServiceProvider.GetRequiredService<OrdersContext>().Model.FindEntityType(typeof(Item));

        Assert.Equal(table, item?.GetTableName());
        Assert.Equal(column, item?.FindProperty(nameof(Item.ItemName))?.GetColumnName());
    }

    [Fact]
    public void SnakeCaseNamesAreOnByDefault() =>
        Assert.True(new PostgresContext { ConnectionStringName = TestHosts.OrdersConnection }.SnakeCaseNames);

    [Theory]
    [InlineData(null, OrdersContext.Schema)]
    [InlineData(PublicSchema, PublicSchema)]
    public async Task TheHistoryTableGoesInTheContextsDefaultSchemaUnlessAnotherIsSet(string? historySchema, string expected)
    {
        var builder = TestHosts.Builder(await _server.CreateDatabaseAsync(Token));
        builder.AddPostgresContext<OrdersContext>(TestHosts.Orders with { HistorySchema = historySchema });
        using var host = builder.Build();
        await using var scope = host.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<OrdersContext>();

        await context.Database.MigrateAsync(Token);

        Assert.Equal(
            [expected],
            await context.Database.SqlQuery<string>($"SELECT table_schema AS \"Value\" FROM information_schema.tables WHERE table_name = '__EFMigrationsHistory'").ToListAsync(Token));
    }

    // dotnet ef and migration bundles reach the history table through the script, without the migration job.
    [Fact]
    public void TheMigrationScriptKeepsTheHistoryInTheContextsDefaultSchema()
    {
        var builder = TestHosts.Builder("Host=unused");
        builder.AddPostgresContext<OrdersContext>(TestHosts.Orders);
        using var host = builder.Build();
        using var scope = host.Services.CreateScope();

        var script = scope.ServiceProvider.GetRequiredService<OrdersContext>().GetService<IMigrator>()
            .GenerateScript(options: MigrationsSqlGenerationOptions.Idempotent);

        var mentions = script.Split(HistoryTable).Length - 1;
        Assert.NotEqual(0, mentions);
        Assert.Equal(mentions, script.Split($"{OrdersContext.Schema}.{HistoryTable}").Length - 1);
    }

    [Fact]
    public void AContextWithNoDefaultSchemaLeavesItsHistoryTableUnqualified()
    {
        var builder = TestHosts.Builder("Host=unused");
        builder.AddPostgresContext<BareContext>(new PostgresContext { ConnectionStringName = TestHosts.OrdersConnection, ReadinessCheck = false });
        using var host = builder.Build();
        using var scope = host.Services.CreateScope();

        var script = scope.ServiceProvider.GetRequiredService<BareContext>().GetService<IHistoryRepository>().GetCreateIfNotExistsScript();

        Assert.Contains($"CREATE TABLE IF NOT EXISTS {HistoryTable}", script, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheHistoryTableGoesWhereTheContextSays()
    {
        var database = await _server.CreateDatabaseAsync(Token);
        var builder = TestHosts.Builder(database);
        builder.AddPostgresContext<OrdersContext>(TestHosts.Orders with { HistoryTable = "ef_history" });
        using var host = builder.Build();
        await using var scope = host.Services.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<OrdersContext>();

        await context.Database.MigrateAsync(Token);

        Assert.Equal(
            1,
            await context.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM information_schema.tables WHERE table_schema = 'orders' AND table_name = 'ef_history'").SingleAsync(Token));
    }

    [Fact]
    public async Task AContextRegisteredOnTheServicesConnectsAndIsCheckedForReadiness()
    {
        var builder = TestHosts.Builder(await _server.CreateDatabaseAsync(Token));
        builder.Services.AddPostgresContext<OrdersContext>(builder.Configuration, TestHosts.Orders);
        using var host = builder.Build();
        await using var scope = host.Services.CreateAsyncScope();

        Assert.True(await scope.ServiceProvider.GetRequiredService<OrdersContext>().Database.CanConnectAsync(Token));
        var report = await host.Services.GetRequiredService<HealthCheckService>().CheckHealthAsync(Token);
        Assert.Equal(["postgres-orders-db"], report.Entries.Keys);
        Assert.Single(builder.Services, d => d.ServiceType == typeof(ISerializableWork));
    }

    [Fact]
    public void AMissingConnectionStringIsRefusedByNameOnTheServicesToo()
    {
        var builder = TestHosts.Builder("Host=unused");

        var error = Assert.Throws<InvalidOperationException>(
            () => builder.Services.AddPostgresContext<OrdersContext>(builder.Configuration, new PostgresContext { ConnectionStringName = MissingConnection }));

        Assert.Equal($"No connection string named {MissingConnection} is set for OrdersContext; expected ConnectionStrings:{MissingConnection}.", error.Message);
    }

    [Fact]
    public void RegisteringAContextAddsSerializableWork()
    {
        var builder = TestHosts.Builder("Host=unused");

        builder.AddPostgresContext<OrdersContext>(TestHosts.Orders);

        Assert.Equal(typeof(RetryingSerializableWork), Assert.Single(builder.Services, d => d.ServiceType == typeof(ISerializableWork)).ImplementationType);
    }
}
