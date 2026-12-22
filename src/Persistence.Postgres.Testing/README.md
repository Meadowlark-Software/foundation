# Meadowlark.Foundation.Persistence.Postgres.Testing

A Postgres server in a container for persistence tests, with an empty database for each test.

```csharp
[assembly: AssemblyFixture(typeof(PostgresServer))]

public sealed class PostgresServer() : PostgresServerFixture("postgres:18.7");
```

The server runs in Docker, or in Podman with its Docker socket.

## xUnit v3

`PostgresServerFixture` runs one server for a test assembly. A test takes the derived fixture through its constructor
and calls `CreateDatabaseAsync` for a connection string to its own empty database.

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

Code that cannot take the fixture through a constructor, such as a field initializer, reads
`PostgresServerFixture.Current`.

## EF Core contexts

`TestDatabase<TContext>` is a test's own database for a context, with the context's tables, configured as
`AddPostgresContext` configures it. Pass `CreateContextAsync` an `IInterceptor` to act in the middle of the context's
work. For a store the test builds by hand, `TestSerializableWork.Instance` is the `ISerializableWork` that
`AddPostgresServices` registers.

```csharp
public sealed class NoteStoreTests
{
    private readonly TestDatabase<NotesContext> _database = new();

    [Fact]
    public async Task AddedNoteIsFound()
    {
        await using var context = await _database.CreateContextAsync(TestContext.Current.CancellationToken);
        var store = new EfNoteStore(context, TestSerializableWork.Instance);
        // ...
    }
}
```

Set `SnakeCaseNames` as the context's `PostgresContext` sets it, so the test's tables have the production names.

## Other test frameworks

`PostgresTestServer` is the same server without xUnit. Start it once per run and dispose it when the run ends.

```csharp
var server = new PostgresTestServer("postgres:18.7");
await server.StartAsync(cancellationToken);
var connectionString = await server.CreateDatabaseAsync(cancellationToken);
```
