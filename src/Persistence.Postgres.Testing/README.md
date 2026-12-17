# Meadowlark.Foundation.Persistence.Postgres.Testing

A Postgres server in a container for tests, so persistence tests run against the production engine, with an empty
database for each test.

```csharp
[assembly: AssemblyFixture(typeof(PostgresServer))]

public sealed class PostgresServer() : PostgresServerFixture("postgres:18.7");
```

The server runs in Docker, or in Podman with its Docker socket.

## xUnit v3

`PostgresServerFixture` holds one server for a test assembly, from before its first test until after its last. A test
takes the derived fixture through its constructor and calls `CreateDatabaseAsync` for a connection string to an empty
database of its own.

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

## Other test frameworks

`PostgresTestServer` is the same server without xUnit: start it once per run and dispose it when the run ends.

```csharp
var server = new PostgresTestServer("postgres:18.7");
await server.StartAsync(cancellationToken);
var connectionString = await server.CreateDatabaseAsync(cancellationToken);
```
