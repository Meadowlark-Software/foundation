# Meadowlark.Foundation.Persistence.Postgres

EF Core on Postgres, configured the same way in every service.

Types are in `Meadowlark.Foundation.Persistence.Postgres`, and registration is in
`Meadowlark.Foundation.Persistence.Postgres.DependencyInjection`. Register everything on the `IHostApplicationBuilder`;
each method returns the builder. `AddPostgresContext`, `AddPostgresMigration`, `AddPostgresServices`, `AddOutbox`, and
`AddOutboxEvent` also have `IServiceCollection` overloads, for libraries.

## Settings

`PostgresContext`, `PostgresMigration`, `OutboxSettings`, `SessionSettings`, and `CollisionRetrySettings` hold each
feature's settings, with the recommended defaults. Create them in code, change them with `with`, or read them from a
configuration section with Hosting's `SettingsReader`, which rejects keys the record does not have:

```csharp
var outbox = SettingsReader.Read<OutboxSettings>(builder.Configuration, "Orders:Outbox");
builder.AddOutbox<OrdersContext>(outbox);
```

A value out of range, such as an empty `ConnectionStringName` or a `BatchSize` of 0, makes the registration throw one
exception that names every such value.

## Contexts

```csharp
builder.AddPostgresContext<OrdersContext>(new PostgresContext { ConnectionStringName = "orders-db" });
```

This registers the context on Npgsql with the connection string `ConnectionStrings:orders-db`, and throws at startup if
it is not set, except under `dotnet ef`. Tables, columns, keys, and indexes get snake_case names, and the migrations
history table goes in the schema the model's `HasDefaultSchema` sets, so each context keeps its own.

A database migrated without these defaults, with EF's names and the history in `public`, keeps them with
`SnakeCaseNames = false` and `HistorySchema = "public"`. Changing either later renames everything or applies every
migration again.

## Migration job

A separate host, run before the services start, migrates the database and stops:

```csharp
var builder = Host.CreateApplicationBuilder(args);
builder.AddPostgresContext<OrdersContext>(orders);
builder.AddPostgresMigration<OrdersContext>();
builder.AddPostgresMigrationJob();
await builder.Build().RunAsync();
```

Contexts are migrated in the order they are added. If the job fails, the process exits with a nonzero code. A context
whose history table records none of its migrations, while tables its model maps already exist, fails the job: the
history is elsewhere, and every migration would be applied again. Set `HistorySchema` and `HistoryTable` to where it is.

In tests, `services.MigratedContexts()` lists the migrated contexts in order, without building a container, so a test
can check that none was left out. `host.Services.ContextsWithPendingModelChanges()`, on the built migration host, lists
the contexts whose model differs from their migrations' snapshot; assert that it is empty, so a registration change
that needs a migration fails the test instead of the deploy. The test project must reference every project that holds
migrations, as the migration host does.

## Development data

```csharp
builder.AddPostgresDevelopmentData<OrdersContext, StarterOrders>();
```

On the migration host, this has the job add rows to a developer's database through
`IDevelopmentData<OrdersContext>.SeedAsync` after migrating every context. It registers nothing outside the
`Development` environment, so the rows never reach a shared database. The job runs at every start, so `SeedAsync` must
leave existing rows alone, such as by returning if the table has any. Data for a context the job does not migrate fails
the job before it migrates anything.

## Application role

The migration job connects as the database owner. When `Persistence:ApplicationRole:Name` and `Password` are set, it
creates that role or resets its password, and grants it use of each migrated schema and read and write access to its
tables and sequences, except the migrations history and `data_protection_keys` tables, which it can only read. Services
connect as that role.

The job fails, changing nothing, if the role already has more rights than that: if it is, or is a member of, the role
the job connects as; owns, or is a member of the owner of, a migrated schema or an object in one; is a member of a
predefined role such as `pg_read_all_data`, `pg_write_all_data`, or `pg_monitor`; or has `SUPERUSER`, `CREATEROLE`,
`CREATEDB`, `BYPASSRLS`, or `REPLICATION`.

The server receives only the password's SCRAM-SHA-256 hash, so its statement log cannot hold the password; the
password must be printable ASCII. Last, the job signs in as the role, with the same host, database, and SSL settings,
and fails if it cannot, such as when the role lacks `CONNECT` or the server's authentication rules reject it. With
neither the name nor the password set, as in tests, the job logs a warning and leaves roles alone; with only one of
them, `AddPostgresMigrationJob` throws.

### Narrower rights

By default the role can read, insert, update, and delete the rows of every table, granted again on each run. A context
whose tables need less passes a `PostgresMigration`:

```csharp
builder.AddPostgresMigration<PricesContext>(new PostgresMigration
{
    ApplicationRoleRights = TableRights.Select | TableRights.Insert | TableRights.Delete,
});
```

`ApplicationRoleRightsByEntity` sets the rights for the tables of some entity types instead. An owned or derived type
takes its owner's or base type's rights unless listed, a table several types share gets every right any of them has,
and the package's own tables, such as the outbox and sessions, keep what their stores need. Widening the rights again
grants them on the next run. An entity type the model
does not have fails the job before it migrates anything.

## Job lock

```csharp
builder.AddPostgresJobLock("jobs-db");
```

This runs each scheduled job in one process of the service at a time, through a session-level advisory lock on the
database `ConnectionStrings:jobs-db` names; every process must name the same database. Each lock is held on its own
unpooled connection with keepalives, so it is freed when the process stops, dies, or is cut off, and another process
takes the job over within the schedule's `RetryWhileHeldElsewhere`. Advisory locks need no privileges, so the
application role can hold them.

## Serializable work

`ISerializableWork.RunAsync(context, body, cancellationToken)` runs `body` in a Serializable transaction and retries it
after a serialization failure or deadlock: up to five attempts in all, 20, 40, 60, and 80 milliseconds apart. The body
commits with `context.Database.CommitTransactionAsync`; otherwise nothing it did is kept. `AddPostgresContext`
registers it, and `builder.AddPostgresServices()` registers it alone.

## Collision retry

`ICollisionRetry.RunAsync(context, body, cancellationToken)` is the same retry without the transaction: the body opens
its own, at the isolation level it needs, and commits it, or runs without one. Before each retry, the context's tracked
changes are cleared and a transaction the body left open is rolled back; a committed one stays, so each attempt must be
safe to run again.

`builder.AddPostgresServices(new CollisionRetrySettings { MaxAttempts = 8 })` changes the attempts, and `WaitStep` the
waits, for both services, whether it is called before or after the methods that register them. Waits use the
registered `TimeProvider`; `AddPostgresServices` registers `TimeProvider.System` if none is registered.

## Data protection keys

```csharp
builder.AddPostgresDataProtection<OrdersContext>(protection);
```

This reads ASP.NET's data protection keys, which protect session cookies and anything else the service protects, from
the context's `data_protection_keys` table, through `Meadowlark.Foundation.DataProtection`, whose README says how the
keys are shared, encrypted, and revoked. Call `modelBuilder.HasDataProtectionKeys()` in the context and add a migration;
without it, the host fails to start.

Services create no keys. The migration host calls `builder.AddPostgresDataProtectionKeys<OrdersContext>(protection)`,
with the same `SharedDataProtection`, and after migrating the job stores keys for a year ahead; it must run at least
once a year. The application role can only read the table, so someone who can write as the service, such as through
SQL injection, cannot add a known key and forge sessions.

Outside development, encrypt the keys with a key held elsewhere, as `SharedDataProtection.FromConfiguration` reads from
the `DataProtection` section, such as a certificate or Azure Key Vault through
`Meadowlark.Foundation.DataProtection.Azure`. Unencrypted, anyone who can read the table or a backup of it can forge a
session or read one stored by `AddPostgresSessions`. These settings are checked only when the host starts or the keys
are first used, so a test can build the host without them.

To move keys from another store, such as Redis, use `AddPostgresDataProtectionKeys<OrdersContext>(protection,
importFrom)`, which first copies them into the table, so data they protected stays readable.

## Sessions

```csharp
builder.AddPostgresSessions<OrdersContext>();
```

This stores the cookie sign-in's sessions, such as `AddCookieSignIn`'s in `Meadowlark.Foundation.Web`, in the context's
`sessions` table, so the cookie holds only a random key. Call `modelBuilder.HasSessions()` in the context and add a
migration; without it, the host fails to start. Each request reads its session's row.

Ending a session deletes its row, so copies of the cookie stop working too.
`IPersonSessions.EndAllAsync(person, cancellationToken)` ends every session of one person, such as after a password
change; `person` is their `NameIdentifier` claim at sign-in, or their `Name` if they have none.

With `AddCookieSignIn`, signing in on a request that already carries a session ends that session and gives the new one
its own key, which a cookie planted beforehand does not hold. An app with its own cookie scheme must call
`HttpContext.SignOutAsync` first, or the old key opens the new session.

The rows hold the person's claims protected with data protection, so every process must share its keys, as
`AddPostgresDataProtection` arranges. A job named `session-sweeper` removes expired rows hourly; pass a
`SessionSettings` to change its `SweepInterval`, `SweeperJobName`, or `RetryAfterFailure`.

## Outbox

An outbox stores events with the data they describe, in the same transaction, and delivers them after it commits.
Types are in `Meadowlark.Foundation.Persistence.Postgres.Outbox`:

```csharp
builder.AddOutbox<OrdersContext>(new OutboxSettings { JobName = "orders-outbox" });
builder.AddOutboxEvent<OrdersContext, OrderPlaced, OrderPlacedHandler>("order-placed");

// In OrdersContext.OnModelCreating, then add a migration:
modelBuilder.HasOutbox();

// Inside ISerializableWork.RunAsync or any other transaction:
context.Orders.Add(order);
outbox.Add(new OrderPlaced(order.Id));
await context.SaveChangesAsync(cancellationToken);
```

`IOutbox<TContext>.Add` adds the event to the context as a row of its `outbox_messages` table, so it commits with the
order or not at all. A scheduled job named `JobName` reads due events oldest first, up to `BatchSize` a pass, passes
each to its `IOutboxHandler<TEvent>`, and deletes it; when the outbox is empty it checks again after `PollInterval`.

A handler that throws leaves its event in the table with the error, retried after `FirstRetry` (10 seconds), doubling
each time up to `LongestRetry` (1 hour). After `MaxAttempts` (80, about three days) the event is stuck: logged once as
critical and kept, but no longer retried. `IStuckOutboxMessages<TContext>` lists stuck events with their last error and
retries one or all of them, for an operator's page once the handler is fixed.

Delivery is at least once and only roughly in order, so a handler must cope with receiving an event twice. An event is
stored as JSON under the name it was added with, so renaming its type does not strand stored rows. Add
`AddPostgresJobLock` when the service runs in more than one process.

The `Meadowlark.Foundation.Persistence.Postgres` meter counts deliveries in `meadowlark.outbox.deliveries`, tagged by
outbox, event, and outcome (`delivered`, `failed`, or `stuck`), and records in `meadowlark.outbox.delivery.wait` how
long each delivered event waited, in seconds.

## Paging

`ToPageAsync` reads a query one page at a time by keyset, so a deep page costs the same as the first, and rows added or
removed between pages do not make later rows repeat or be skipped. Types are in
`Meadowlark.Foundation.Persistence.Postgres.Paging`:

```csharp
static readonly KeysetOrder<Order, DateTimeOffset, long> Newest = new(order => order.PlacedAt, order => order.Id, Descending: true);

var page = await context.Orders.Where(order => order.CustomerId == customerId)
    .ToPageAsync(Newest, new PageRequest(after, size), cancellationToken);
return page.OkOrBadCursor(OrderSummary.Of);
```

An order sorts by one key, then by a unique key that breaks ties, both in the same direction. Neither key may be null;
an index on the two lets Postgres read each page from the index. A page holds `size` rows, 50 by default and at most
200, and `Next`, the cursor to the next page, or `null` after the last. A cursor from another order, or text that is
not a cursor, makes `ToPageAsync` return `null`, which `OkOrBadCursor` turns into a 400 problem whose `code` is
`badCursor`; the client should restart from the first page.

## Optimistic concurrency

`HasRowVersion` maps a `uint` property to the row's `xmin`, which Postgres changes on every update, so no migration adds
a column. An endpoint returns the version with what it reads and takes it back with an edit; the save fails if the row
has changed since. Types are in `Meadowlark.Foundation.Persistence.Postgres.Concurrency`:

```csharp
modelBuilder.Entity<Note>().HasRowVersion(note => note.Version);

var note = await context.Notes.SingleOrDefaultAsync(note => note.Id == id, cancellationToken);
if (note is null) return Problems.Failed(404, "notFound");
context.ExpectVersion(note, edit.Version);
note.Text = edit.Text;
return await context.SaveUnlessChangedAsync(cancellationToken) ? TypedResults.NoContent() : Problems.Failed(409, "changed");
```

`SaveUnlessChangedAsync` saves nothing and returns `false` if a row it updates or deletes has changed since the
expected version; the context keeps its changes. `ExpectVersion` throws for a type with no row version.

## Readiness

`AddPostgresContext` adds a health check of its database, named `postgres-` followed by the connection string's name,
once per database. It connects as the service does and has five seconds to answer. `/health/ready` runs it and
`/health/live` does not, so a database outage takes processes out of rotation without restarting them. Set
`ReadinessCheck = false` when another check covers the same database, such as Aspire's Npgsql integration; a database
shared by several contexts is checked if any of them leaves it on.

## The API document build

While `ApiDocumentBuild.IsRunning`, from `Meadowlark.Foundation.Hosting`, is `true`, nothing connects to a database, so
the API registers as usual: `AddPostgresContext` needs and uses no connection string and adds no readiness check;
`AddPostgresDataProtection` keeps keys in memory and does not call `SharedDataProtection.Protect`;
`AddPostgresJobLock` needs no connection string; and no scheduled job runs.
