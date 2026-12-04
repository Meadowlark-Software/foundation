using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

/// <summary>Builds hosts the way a service's composition root would.</summary>
internal static class TestHosts
{
    public const string OrdersConnection = "orders-db";
    public const string StockConnection = "stock-db";

    public static readonly PostgresContext Orders = new() { ConnectionStringName = OrdersConnection, HistorySchema = OrdersContext.Schema };
    public static readonly PostgresContext Stock = new() { ConnectionStringName = StockConnection, HistorySchema = StockContext.Schema };

    public static HostApplicationBuilder Builder(string connectionString, Dictionary<string, string?>? settings = null)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"ConnectionStrings:{OrdersConnection}"] = connectionString,
            [$"ConnectionStrings:{StockConnection}"] = connectionString,
        });
        builder.Configuration.AddInMemoryCollection(settings ?? []);
        return builder;
    }

    public static HostApplicationBuilder MigrationHost(string connectionString, Dictionary<string, string?>? settings = null)
    {
        var builder = Builder(connectionString, settings);
        builder.AddPostgresContext<OrdersContext>(Orders);
        builder.AddPostgresContext<StockContext>(Stock);
        builder.Services.AddPostgresMigration<OrdersContext>();
        builder.Services.AddPostgresMigration<StockContext>();
        builder.AddPostgresMigrationJob();
        return builder;
    }
}
