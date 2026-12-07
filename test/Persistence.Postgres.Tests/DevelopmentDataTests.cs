using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;
using Meadowlark.Foundation.Persistence.Postgres.Migrations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

public sealed class DevelopmentDataTests
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(60);

    private readonly PostgresServer _server;

    public DevelopmentDataTests(PostgresServer server)
    {
        _server = server;
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task InDevelopmentTheJobAddsTheRowsAfterMigratingAndLeavesThemAloneWhenRunAgain()
    {
        var database = await _server.CreateDatabaseAsync(Token);

        await RunAsync(Host(database, Environments.Development));
        await RunAsync(Host(database, Environments.Development));

        Assert.Equal(["gadget", "widget"], await ItemsAsync(database));
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public async Task OutsideDevelopmentNoRowIsAdded(string environment)
    {
        var database = await _server.CreateDatabaseAsync(Token);

        await RunAsync(Host(database, environment));

        Assert.Empty(await ItemsAsync(database));
    }

    [Fact]
    public async Task DataForAContextTheJobDoesNotMigrateFailsTheJobBeforeItMigratesAnything()
    {
        var database = await _server.CreateDatabaseAsync(Token);
        var builder = TestHosts.Builder(database);
        builder.Environment.EnvironmentName = Environments.Development;
        builder.AddPostgresContext<OrdersContext>(TestHosts.Orders);
        builder.AddPostgresContext<StockContext>(TestHosts.Stock);
        builder.AddPostgresMigration<StockContext>();
        builder.AddPostgresMigrationJob();
        builder.AddPostgresDevelopmentData<OrdersContext, StarterItems>();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => RunAsync(builder));

        Assert.Equal(
            "StarterItems is development data for OrdersContext, which the migration job does not migrate; add AddPostgresMigration<OrdersContext>().",
            error.Message);
        Assert.Empty(await ScalarsAsync(database, "SELECT schema_name::text FROM information_schema.schemata WHERE schema_name = 'stock'"));
    }

    [Fact]
    public void TheSameDataTwiceIsRefused()
    {
        var builder = Microsoft.Extensions.Hosting.Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = Environments.Development });
        builder.AddPostgresDevelopmentData<OrdersContext, StarterItems>();

        Assert.Throws<InvalidOperationException>(() => builder.AddPostgresDevelopmentData<OrdersContext, StarterItems>());
    }

    private static HostApplicationBuilder Host(string database, string environment)
    {
        var builder = TestHosts.Builder(database);
        builder.Environment.EnvironmentName = environment;
        builder.AddPostgresContext<OrdersContext>(TestHosts.Orders);
        builder.AddPostgresMigration<OrdersContext>();
        builder.AddPostgresMigrationJob();
        builder.AddPostgresDevelopmentData<OrdersContext, StarterItems>();
        return builder;
    }

    private static async Task RunAsync(HostApplicationBuilder builder)
    {
        using var host = builder.Build();
        await host.RunAsync(Token).WaitAsync(Patience, TimeProvider.System, Token);
    }

    private static Task<List<string>> ItemsAsync(string database) =>
        ScalarsAsync(database, """SELECT "ItemName" FROM orders."Items" ORDER BY 1""");

    private static async Task<List<string>> ScalarsAsync(string connectionString, string sql)
    {
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(Token);
        await using var command = new NpgsqlCommand(sql, connection);
        await using var reader = await command.ExecuteReaderAsync(Token);
        var values = new List<string>();
        while (await reader.ReadAsync(Token))
        {
            values.Add(reader.GetString(0));
        }

        return values;
    }

    private sealed class StarterItems : IDevelopmentData<OrdersContext>
    {
        public async Task SeedAsync(OrdersContext context, CancellationToken cancellationToken)
        {
            if (await context.Items.AnyAsync(cancellationToken))
            {
                return;
            }

            context.Items.AddRange(new Item { ItemName = "widget" }, new Item { ItemName = "gadget" });
            await context.SaveChangesAsync(cancellationToken);
        }
    }
}
