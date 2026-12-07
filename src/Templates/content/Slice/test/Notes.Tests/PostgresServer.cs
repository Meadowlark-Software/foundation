using Meadowlark.Foundation.Persistence.Postgres.Testing;

[assembly: AssemblyFixture(typeof(Meadowlark.Starling.Notes.Tests.PostgresServer))]

namespace Meadowlark.Starling.Notes.Tests;

public sealed class PostgresServer() : PostgresServerFixture("postgres:18.6");
