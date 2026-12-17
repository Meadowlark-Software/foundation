# Meadowlark.Foundation.Persistence.Postgres.Testing

A Postgres server in a container for tests, so persistence tests run against the production engine.

## xUnit v3

`PostgresServerFixture` holds one server for a test assembly: it starts before the first test and is removed, with
every database in it, after the last. Derive a sealed class that names the image and declare it as the assembly's
fixture:

```csharp
[assembly: AssemblyFixture(typeof(PostgresServer))]

public sealed class PostgresServer() : PostgresServerFixture("postgres:18.7");
```

A test takes `PostgresServer` through its constructor and calls `CreateDatabaseAsync` for a connection string to an
empty database of its own, as the server's administrator:

```csharp
public sealed class NoteRepositoryTests(PostgresServer server)
{
    [Fact]
    public async Task AddedNoteIsFound()
    {
        var connectionString = await server.CreateDatabaseAsync(TestContext.Current.CancellationToken);
        // ...
    }
}
```

A class fixture or collection fixture can take it through its constructor too. Pass the fixture to helpers, such as one
that creates a `DbContext`, instead of reaching it through a static.

## Other test frameworks

Create a `PostgresTestServer` with the image, call `StartAsync` once, and dispose it when the run ends. It needs Docker,
or Podman with its Docker socket.

## Connection pooling

The connection string has pooling off (`Pooling=false`). With pooling on, a run with a database per test could hold more
connections than the server allows, 100 by default. Do not turn it back on.
