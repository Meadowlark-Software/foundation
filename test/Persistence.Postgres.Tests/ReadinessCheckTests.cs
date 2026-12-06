using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

public sealed class ReadinessCheckTests
{
    private readonly PostgresServer _server;

    public ReadinessCheckTests(PostgresServer server)
    {
        _server = server;
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task EachDatabaseIsCheckedOnceAndIsReadyWhenItAnswers()
    {
        var builder = TestHosts.Builder(await _server.CreateDatabaseAsync(Token));
        builder.AddPostgresContext<OrdersContext>(TestHosts.Orders);
        builder.AddPostgresContext<ShopContext>(new PostgresContext { ConnectionStringName = TestHosts.OrdersConnection });
        builder.AddPostgresContext<StockContext>(TestHosts.Stock);

        var report = await CheckAsync(builder);

        Assert.Equal(["postgres-orders-db", "postgres-stock-db"], report.Entries.Keys.Order(StringComparer.Ordinal));
        Assert.Equal(HealthStatus.Healthy, report.Status);
    }

    [Fact]
    public async Task ADatabaseThatDoesNotAnswerIsNotReady()
    {
        var builder = TestHosts.Builder("Host=127.0.0.1;Port=1;Database=nowhere;Username=nobody;Password=none;Timeout=2");
        builder.AddPostgresContext<OrdersContext>(TestHosts.Orders);

        var report = await CheckAsync(builder);

        Assert.Equal(HealthStatus.Unhealthy, report.Entries["postgres-orders-db"].Status);
    }

    [Fact]
    public async Task TheCheckIsNotOneThatLivenessRuns()
    {
        var builder = TestHosts.Builder(await _server.CreateDatabaseAsync(Token));
        builder.AddPostgresContext<OrdersContext>(TestHosts.Orders);

        var report = await CheckAsync(builder, registration => registration.Tags.Contains("live"));

        Assert.Empty(report.Entries);
    }

    [Fact]
    public async Task AContextCanLeaveItsDatabaseUnchecked()
    {
        var builder = TestHosts.Builder(await _server.CreateDatabaseAsync(Token));
        builder.AddPostgresContext<OrdersContext>(TestHosts.Orders with { ReadinessCheck = false });
        builder.AddPostgresContext<StockContext>(TestHosts.Stock);

        var report = await CheckAsync(builder);

        Assert.Equal(["postgres-stock-db"], report.Entries.Keys);
    }

    [Fact]
    public async Task ADatabaseSharedByContextsIsCheckedWhenAnyOfThemAsks()
    {
        var builder = TestHosts.Builder(await _server.CreateDatabaseAsync(Token));
        builder.AddPostgresContext<OrdersContext>(TestHosts.Orders with { ReadinessCheck = false });
        builder.AddPostgresContext<ShopContext>(new PostgresContext { ConnectionStringName = TestHosts.OrdersConnection });

        var report = await CheckAsync(builder);

        Assert.Equal(["postgres-orders-db"], report.Entries.Keys);
    }

    private static async Task<HealthReport> CheckAsync(HostApplicationBuilder builder, Func<HealthCheckRegistration, bool>? predicate = null)
    {
        using var host = builder.Build();
        return await host.Services.GetRequiredService<HealthCheckService>().CheckHealthAsync(predicate, Token);
    }
}
