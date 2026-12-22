using Meadowlark.Foundation.Persistence.Postgres.DependencyInjection;
using Meadowlark.Foundation.Persistence.Postgres.Testing;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

public sealed class OrdersDatabase : TestDatabase<OrdersContext>
{
    public OrdersDatabase()
        : base(Register)
    {
    }

    public OrdersDatabase(PostgresServerFixture server)
        : base(Register, server)
    {
    }

    // The hand-written migration creates tables with EF's names.
    private static void Register(IHostApplicationBuilder builder, string database) =>
        builder.AddPostgresContext<OrdersContext>(new PostgresContext { ConnectionStringName = database, SnakeCaseNames = false });
}
