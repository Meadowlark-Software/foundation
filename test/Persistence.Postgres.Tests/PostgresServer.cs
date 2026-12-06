using Meadowlark.Foundation.Persistence.Postgres.Testing;

[assembly: AssemblyFixture(typeof(Meadowlark.Foundation.Persistence.Postgres.Tests.PostgresServer))]

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

public sealed class PostgresServer() : PostgresServerFixture(PostgresServer.Image)
{
    public const string Image = "postgres:18.6";
}
