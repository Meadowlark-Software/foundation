# Meadowlark.Foundation.Persistence.Postgres.Testing

A Postgres server in a container for tests, so persistence tests run against the production engine, with an empty
database for each test.

```csharp
[assembly: AssemblyFixture(typeof(PostgresServer))]

public sealed class PostgresServer() : PostgresServerFixture("postgres:18.7");
```

The server runs in Docker, or in Podman with its Docker socket. If it has not started within a few minutes, the
fixture fails with a message naming the image; pass a start limit to its constructor to wait longer or less.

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

Code that cannot take the fixture through a constructor, such as a field initializer, reads
`PostgresServerFixture.Current`.

## EF Core contexts

`TestDatabase<TContext>` is a test's own database for a context, configured as `AddPostgresContext` configures it, with
its tables created when the first context is asked for. `CreateContextAsync` also takes an `IInterceptor`, for a test
that acts in the middle of the context's work. `TestSerializableWork.Instance` is the `ISerializableWork` that
`AddPostgresServices` registers, for a store the test builds by hand.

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

`PostgresTestServer` is the same server without xUnit: start it once per run and dispose it when the run ends.

```csharp
var server = new PostgresTestServer("postgres:18.7");
await server.StartAsync(cancellationToken);
var connectionString = await server.CreateDatabaseAsync(cancellationToken);
```
