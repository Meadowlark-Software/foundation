using Meadowlark.Foundation.Persistence.Postgres.Testing;
using Xunit.Sdk;
using Xunit.v3;

[assembly: AssemblyFixture(typeof(Meadowlark.Foundation.Persistence.Postgres.Tests.PostgresServer))]

// Each test has a database of its own and mostly waits for the server, so one class's tests need not wait for each other.
[assembly: Parallelization(Mode = ParallelMode.All)]

namespace Meadowlark.Foundation.Persistence.Postgres.Tests;

public sealed class PostgresServer() : PostgresServerFixture(PostgresServer.Image)
{
    public const string Image = "postgres:18.7";
}
