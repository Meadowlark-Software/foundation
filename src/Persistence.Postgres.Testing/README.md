# Meadowlark.Foundation.Persistence.Postgres.Testing

A Postgres server in a container for persistence tests, with an empty database for each test.

```csharp
[assembly: AssemblyFixture(typeof(PostgresServer))]

public sealed class PostgresServer() : PostgresServerFixture("postgres:18.7");
```

The server runs in Docker, or in Podman with its Docker socket. Its image must be
Postgres 15 or later.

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

Derive one class from `TestDatabase<TContext>` for each context, and give it the service's own registration. Each
instance is then a test's own database, with the tables and services the service has.

```csharp
internal sealed class NotesDatabase() : TestDatabase<NotesContext>(
    (builder, database) => builder.AddNotesPersistence(database));

public sealed class NoteRepositoryTests
{
    private readonly NotesDatabase _database = new();

    [Fact]
    public async Task AddedNoteIsFound()
    {
        await using var scope = await _database.CreateScopeAsync(TestContext.Current.CancellationToken);
        var repository = scope.ServiceProvider.GetRequiredService<INoteRepository>();
        // ...
    }
}
```

The tables come from the context's migrations, or from its model if it has none. They are created once for each derived
class, and each test's database is a copy. If the registration names a `MigrationsAssembly`, reference the project that
builds it from the test project.

`CreateContextAsync` creates a context instead of a scope. Pass it an `IInterceptor` to act in the middle of the
context's work. For a store the test builds by hand, `TestSerializableWork.Instance` is the `ISerializableWork` that
`AddPostgresServices` registers.

## The migration job

`MigratedDatabase.MigrateAsync` runs the service's own migration job on a database, with an application role, and
`ApplicationRoleMayAsync` checks what Postgres lets that role do.

```csharp
var database = await MigratedDatabase.MigrateAsync(
    await server.CreateDatabaseAsync(cancellationToken),
    "orders-db",
    builder =>
    {
        builder.AddOrdersMigration("orders-db");
        builder.AddPostgresMigrationJob();
    },
    cancellationToken);

Assert.False(await database.ApplicationRoleMayAsync("DELETE FROM orders.payments", cancellationToken));
```

`ApplicationRoleConnectionString` connects as the role, for running the service's own stores as a deployment does.

## Other test frameworks

`PostgresTestServer` is the same server without xUnit. Start it once per run and dispose it when the run ends.

```csharp
var server = new PostgresTestServer("postgres:18.7");
await server.StartAsync(cancellationToken);
var connectionString = await server.CreateDatabaseAsync(cancellationToken);
```
