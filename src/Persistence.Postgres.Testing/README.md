# Meadowlark.Foundation.Persistence.Postgres.Testing

A real Postgres for tests, so persistence tests run against the production engine. `PostgresTestServer` starts one
server in a container (Docker, or Podman with its Docker socket) and creates an empty database for each test that asks.

`PostgresServerFixture` holds one server for an xUnit v3 test assembly: it starts the server before the assembly's
first test and removes it, with every database in it, after the last. Derive a sealed class that names the image, and
declare it as the assembly's fixture:

```csharp
[assembly: AssemblyFixture(typeof(PostgresServer))]

public sealed class PostgresServer() : PostgresServerFixture("postgres:18.6");
```

A test takes `PostgresServer` through its constructor and calls `CreateDatabaseAsync` for a connection string to a
database of its own, as the server's administrator:

```csharp
public sealed class NoteRepositoryTests
{
    private readonly PostgresServer _server;

    public NoteRepositoryTests(PostgresServer server)
    {
        _server = server;
    }

    [Fact]
    public async Task AddedNoteIsFound()
    {
        var connectionString = await _server.CreateDatabaseAsync(TestContext.Current.CancellationToken);
        // ...
    }
}
```

A class fixture or collection fixture can take it through its constructor too. Code that a test builds itself, such
as a helper that makes a `DbContext`, is handed the fixture by the test rather than finding it through a static.

Outside xUnit, create a `PostgresTestServer` with the image, call `StartAsync` once, and dispose it when the run ends.
database of its own, as the server's administrator. The container, and every database in it, goes when the run ends.

The connection string has pooling off (`Pooling=false`). Npgsql keeps a pool of idle connections for each connection
string, so with pooling on, a run with a database per test could hold more connections than the server allows, 100 by
default. Do not turn it back on.
