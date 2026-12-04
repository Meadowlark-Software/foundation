# Meadowlark.Foundation.Persistence.Postgres.Testing

A real Postgres for tests, so persistence tests run against the production engine. `PostgresTestServer` starts one
server in a container (Docker, or Podman with its Docker socket) and creates an empty database for each test that asks.

Start it once per test run, for example from an xUnit v3 assembly fixture:

```csharp
[assembly: AssemblyFixture(typeof(PostgresServer))]

public sealed class PostgresServer : IAsyncLifetime
{
    private readonly PostgresTestServer _server = new("postgres:18.6");

    public async ValueTask InitializeAsync() => await _server.StartAsync(TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync() => _server.DisposeAsync();

    public Task<string> CreateDatabaseAsync(CancellationToken cancellationToken) => _server.CreateDatabaseAsync(cancellationToken);
}
```

A test takes `PostgresServer` through its constructor and calls `CreateDatabaseAsync` for a connection string to a
database of its own, as the server's administrator. The container, and every database in it, goes when the run ends.
