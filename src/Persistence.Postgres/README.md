# Meadowlark.Foundation.Persistence.Postgres

EF Core on Postgres, the same way in every service. Types are in `Meadowlark.Foundation.Persistence.Postgres`;
registration is in `Meadowlark.Foundation.Persistence.Postgres.DependencyInjection`. A composition root registers
everything on its `IHostApplicationBuilder`, as below, and each call returns the builder; `AddPostgresContext`,
`AddPostgresMigration`, `AddPostgresServices`, `AddOutbox` and `AddOutboxEvent` also have `IServiceCollection` forms,
for library code that registers on the services alone.

Each feature that can be tuned takes a settings record whose defaults are the baseline: `PostgresContext`,
`PostgresMigration`, `OutboxSettings`, `SessionSettings` and `CollisionRetrySettings`. Each is given in code, changed
from its defaults with `with`, or read from a configuration section with Hosting's `SettingsReader`, which refuses a
key the record does not read:

```csharp
var outbox = SettingsReader.Read<OutboxSettings>(builder.Configuration, "Orders:Outbox");
builder.AddOutbox<OrdersContext>(outbox);
```

A value out of range, such as an empty `ConnectionStringName` or a `BatchSize` of 0, stops the registration with one
message naming every such value.

- **Contexts.** `builder.AddPostgresContext<OrdersContext>(new PostgresContext { ConnectionStringName = "orders-db" })`
  registers the context on Npgsql with the connection string `ConnectionStrings:orders-db`, and throws at startup when
  it is not set (except under `dotnet ef`, which needs none). Tables, columns, keys and indexes get snake_case names,
  and the migrations history table goes in the schema the model's `HasDefaultSchema` sets, so each context keeps its
  own. `PostgresContext` also sets the migrations assembly and the history table's name, and changes those defaults:
  `SnakeCaseNames = false` keeps EF's names, and `HistorySchema` puts the history elsewhere. A database migrated
  without them, with EF's names and the history in `public`, keeps them with `SnakeCaseNames = false` and
  `HistorySchema = "public"`; changing either later renames everything or applies every migration again. Code that
  registers on an `IServiceCollection` calls `services.AddPostgresContext<OrdersContext>(configuration, context)`,
  which does the same, reading the connection string from the configuration it is given.
- **Migration job.** A separate host, run before the services start, migrates the database and stops:

  ```csharp
  var builder = Host.CreateApplicationBuilder(args);
  builder.AddPostgresContext<OrdersContext>(orders);
  builder.AddPostgresMigration<OrdersContext>();
  builder.AddPostgresMigrationJob();
  await builder.Build().RunAsync();
  ```

  Contexts are migrated in the order they are added. When it fails, the process exits with a non-zero code. A context
  whose history table records none of its migrations while tables its model maps already exist is refused, naming
  them, as the database was migrated with the history somewhere else and every migration would be applied again;
  `HistorySchema` and `HistoryTable` say where it is.
  `services.MigratedContexts()` lists them in that order, read from the registrations without building a container,
  so a test can check that no context was left out. `host.Services.ContextsWithPendingModelChanges()`, on the
  migration host built but not run, lists the contexts whose model differs from their migrations' snapshot, built as
  the job builds them; a test asserts it is empty, so a change to how a context is registered fails the test, not the
  deploy. The test's project references every project that holds migrations, as the migration host does; one it
  cannot load fails the check with the context's name and the assembly's.
- **Development data.** `builder.AddPostgresDevelopmentData<OrdersContext, StarterOrders>()` on the migration host has
  the job add rows a developer's database starts with, after migrating every context, through
  `IDevelopmentData<OrdersContext>.SeedAsync(context, cancellationToken)`. It registers nothing outside `Development`,
  so the rows never reach a shared database. The job runs at every start, so `SeedAsync` leaves rows already there
  alone, such as by returning when the table has any. Data for a context the job does not migrate fails it before it
  migrates anything.
- **Application role.** The migration job connects as the database owner. When `Persistence:ApplicationRole:Name` and
  `Password` are set, it then creates that role, or sets its password, and grants it use of each migrated schema and
  read and write on its tables and sequences, except the migration history and the `data_protection_keys` table, which
  it may only read, and no more. It fails, changing nothing, when the role already exists with more than that: when it is, or is a member of, the role the
  job connects as; owns, or is a member of the owner of, a migrated schema or a table, view, sequence or function in
  one; is a member of a predefined role that reads or writes every table, the server's files or programs, or other
  sessions, such as `pg_read_all_data`, `pg_write_all_data` or `pg_monitor`; or has `SUPERUSER`, `CREATEROLE`,
  `CREATEDB`, `BYPASSRLS` or `REPLICATION`. Services connect as that role. The server is sent only the password's
  SCRAM-SHA-256 hash, never the password, so its statement log cannot hold it; the password must therefore be printable
  ASCII. Last, the job signs in as the role, to the same host and database with the same SSL settings, and fails when
  it cannot, such as when the role lacks `CONNECT` on the database or the server's authentication rules refuse it, so
  the deploy stops before the services fail. With neither the name nor the password, as in tests, the job logs a
  warning and leaves roles alone; with only one of them, `AddPostgresMigrationJob` fails.
- **Narrower rights.** The role may read, add, change and delete the rows of every table, re-granted on each run. A
  context whose tables need less passes a `PostgresMigration` when it is added to the job:
  `builder.AddPostgresMigration<PricesContext>(new PostgresMigration { ApplicationRoleRights = TableRights.Select | TableRights.Insert | TableRights.Delete })`
  for every table of the context, or `ApplicationRoleRightsByEntity = new Dictionary<Type, TableRights> { [typeof(PricePoint)] = ... }`
  for the tables of some entity types. An owned or derived type takes its owner's or base type's rights unless named,
  a table several types share gets every right any of them is given, and the tables of the package's own stores, such
  as the outbox and the sessions, keep what those stores need. Widening them again grants the rights on the next run.
  An entity type the model does not have fails the job before it migrates anything.
- **Job lock.** `builder.AddPostgresJobLock("jobs-db")` runs each scheduled job in one process of the service at a
  time, through a session-level advisory lock on the database `ConnectionStrings:jobs-db` names; every process must
  name the same one. A process holds a job's lock on a connection of its own, not pooled and with keepalives, so the
  lock is freed when the process stops, dies or is cut off, and another process takes the job over within the
  schedule's `RetryWhileHeldElsewhere`. Advisory locks need no privileges, so the application role can hold them.
- **Serializable work.** `ISerializableWork.RunAsync(context, body, cancellationToken)` runs `body` in a Serializable
  transaction and runs it again, up to five attempts in all, 20, 40, 60 and 80 milliseconds apart, when Postgres reports
  a serialization failure or deadlock. The
  body commits with `context.Database.CommitTransactionAsync` when its work should stand.
  `AddPostgresContext` registers it; `builder.AddPostgresServices()` registers it alone.
- **Retry on a collision.** `ICollisionRetry.RunAsync(context, body, cancellationToken)` is the same retry without the
  transaction: the body opens its own, at the isolation level it needs, such as Repeatable Read, and commits it, or runs
  without one. Before the next attempt, the context's tracked changes are cleared and a transaction the body left open
  is rolled back; one it committed stays, so each attempt must be safe to run again. It is registered beside
  `ISerializableWork`. `builder.AddPostgresServices(new CollisionRetrySettings { MaxAttempts = 8 })` changes how
  often both try and `WaitStep` how long they wait, before or after the calls that register them.
- **Data protection keys.** `builder.AddPostgresDataProtection<OrdersContext>(protection)` reads ASP.NET's data
  protection keys, which protect session cookies and anything else a service protects, from the context's
  `data_protection_keys` table, through `Meadowlark.Foundation.DataProtection`, whose README says how the keys are
  shared, stored, encrypted, moved and revoked. Call `modelBuilder.HasDataProtectionKeys()` in the context and add a
  migration; without it, the host fails to start. A service makes no keys: the migration host calls
  `builder.AddPostgresDataProtectionKeys<OrdersContext>(protection)`, with the same `SharedDataProtection`, and after
  migrating the context the job stores enough for a year ahead, so the keys go on rotating between deploys; it must run
  at least once a year. The application role may only read the table, so whoever could write as the service, such as
  through SQL injection or with the role's password, cannot add a key they know and forge sessions with it. Outside
  development, encrypt the keys with a key held elsewhere, as `SharedDataProtection.FromConfiguration` reads from the
  `DataProtection` section, such as with a certificate, or with Azure Key Vault through
  `Meadowlark.Foundation.DataProtection.Azure`; unencrypted, whoever can read the table, or a backup of it, can forge a
  session or read one kept by `AddPostgresSessions`. Those settings are checked, and the certificate or key loaded,
  only when the host starts or the keys are first read or stored, so a test can build the host without them. A service whose keys were kept elsewhere, such as in Redis, moves
  them with `AddPostgresDataProtectionKeys<OrdersContext>(protection, importFrom)`, which copies them into the table
  first, so what they protected stays readable.
- **Sessions.** `builder.AddPostgresSessions<OrdersContext>()` keeps the sessions of the cookie sign-in, such as
  `AddCookieSignIn`'s in `Meadowlark.Foundation.Web`, in the context's `sessions` table, so the cookie holds only a
  random key. Ending a session deletes its row, so a copy of the cookie stops working too, and
  `IPersonSessions.EndAllAsync(person, cancellationToken)` ends every session of one person, such as after a password
  change: `person` is their `NameIdentifier` claim at signing in, or their `Name` when they have none. Each request
  reads its session's row. With `AddCookieSignIn`, signing in on a request that already carries a session ends that one
  and gives the new one a key of its own, which a cookie planted beforehand does not hold; an app with a cookie scheme
  of its own calls `HttpContext.SignOutAsync` first, or the old key opens the new session. The rows hold the person's claims protected by data protection, so every
  process must share its keys, as `AddPostgresDataProtection` does. A job named `session-sweeper` removes lapsed rows
  hourly; `AddPostgresSessions<OrdersContext>(new SessionSettings { SweepInterval = TimeSpan.FromMinutes(15) })` sweeps
  more often, and `SweeperJobName` and `RetryAfterFailure` name the job and its wait after a failure. Call `modelBuilder.HasSessions()` in the context and add a migration; without it, the host fails to start.
- **Readiness.** `AddPostgresContext` adds a health check of its database, `postgres-` and the connection string's name,
  once for contexts that share one. It connects as the service does and has five seconds to answer. The health
  server's `/health/ready` runs it, and `/health/live` does not, so a database outage takes processes out of rotation
  without restarting them. `PostgresContext { ReadinessCheck = false }` leaves it out, such as when Aspire's Npgsql
  integration already checks the same database; a database shared by contexts is checked if any of them leaves it on.
- **The API document build.** The build that writes an API's OpenAPI document starts its host with no database, and
  `ApiDocumentBuild.IsRunning`, in `Meadowlark.Foundation.Hosting`, tells it. There nothing connects to one, so the API
  registers as it always does: `AddPostgresContext` needs no connection string, uses none that is set, and adds no
  readiness check; `AddPostgresDataProtection` makes and keeps the keys in memory and does not call
  `SharedDataProtection.Protect`, which may need settings or a key vault the build has none of; `AddPostgresJobLock`
  needs no connection string; and no scheduled job, the sessions' sweeper or the outbox's, runs.

- **Outbox.** Events written with the data they describe, in the same transaction, and delivered after it commits.
  Types are in `Meadowlark.Foundation.Persistence.Postgres.Outbox`:

  ```csharp
  builder.AddOutbox<OrdersContext>(new OutboxSettings { JobName = "orders-outbox" });
  builder.AddOutboxEvent<OrdersContext, OrderPlaced, OrderPlacedHandler>("order-placed");

  // In OrdersContext.OnModelCreating, then add a migration:
  modelBuilder.HasOutbox();

  // Wherever an order is placed, inside ISerializableWork.RunAsync or any other transaction:
  context.Orders.Add(order);
  outbox.Add(new OrderPlaced(order.Id));
  await context.SaveChangesAsync(cancellationToken);
  ```

  `IOutbox<TContext>.Add` puts the event in the context as a row of its `outbox_messages` table, so it commits with
  the order or not at all. A scheduled job, named by `JobName`, reads due events oldest first, up to `BatchSize` a
  pass, hands each to its `IOutboxHandler<TEvent>` and deletes it; with the outbox empty it looks again after
  `PollInterval`. A handler that throws leaves its event in the table with the error, tried again after `FirstRetry` (10
  seconds), doubling each time up to `LongestRetry` (an hour). After `MaxAttempts` (80, about three days) it is stuck: logged once as critical and
  no longer tried, but kept. `IStuckOutboxMessages<TContext>` lists stuck events with their last error and sends one,
  or all, back to be tried at once, for an operator's page once the handler is fixed. Delivery is at least once and only roughly in order, so a handler
  must cope with an event twice. An event is stored as JSON under the name it was added with, so renaming its type
  does not strand rows already written. Add `AddPostgresJobLock` when the service runs in more than one process.
  The `Meadowlark.Foundation.Persistence.Postgres` meter counts deliveries as `meadowlark.outbox.deliveries`, tagged
  by outbox, event and outcome (`delivered`, `failed` or `stuck`), and records in `meadowlark.outbox.delivery.wait`
  how long each delivered event waited, in seconds.

- **Paging.** `query.ToPageAsync(order, new PageRequest(after, size), cancellationToken)` reads one page of a query
  by where the last one ended, not by counting rows, so a deep page costs what the first does and rows added or removed
  between pages neither repeat nor skip the rest. Types are in `Meadowlark.Foundation.Persistence.Postgres.Paging`:

  ```csharp
  static readonly KeysetOrder<Order, DateTimeOffset, long> Newest = new(order => order.PlacedAt, order => order.Id, Descending: true);

  var page = await context.Orders.Where(order => order.CustomerId == customerId)
      .ToPageAsync(Newest, new PageRequest(after, size), cancellationToken);
  return page.OkOrBadCursor(OrderSummary.Of);
  ```

  An order sorts by one key, such as when an order was placed, then by a unique one, such as its ID, both the same way;
  neither may be null, and an index on the two lets Postgres read each page straight from it. A page holds `size` rows,
  50 unless asked and never more than 200, and `Next`, the cursor to the next page, null after the last. The cursor
  names its order, so one from another order, or text that is not a cursor, gives null, which `OkOrBadCursor` answers 400,
  as a problem whose `code` is `badCursor`, for the client to start again from the first page. With no argument it
  answers the rows as they are.

- **Edits that would overwrite someone else's.** Give an entity a `uint` version with `HasRowVersion` and it is the
  row's `xmin`, which Postgres changes on every update, so no migration adds a column. An endpoint sends the version
  with what it reads and takes it back with an edit; the save fails if the row has moved on since. Types are in
  `Meadowlark.Foundation.Persistence.Postgres.Concurrency`:

  ```csharp
  modelBuilder.Entity<Note>().HasRowVersion(note => note.Version);

  var note = await context.Notes.SingleOrDefaultAsync(note => note.Id == id, cancellationToken);
  if (note is null) return Problems.Failed(404, "notFound");
  context.ExpectVersion(note, edit.Version);
  note.Text = edit.Text;
  return await context.SaveUnlessChangedAsync(cancellationToken) ? TypedResults.NoContent() : Problems.Failed(409, "changed");
  ```

  `SaveUnlessChangedAsync` saves nothing and answers false when a row it updates or deletes was changed or deleted
  since the version expected; the context keeps its changes. `ExpectVersion` throws for a type with no row version.

Retry waits use the registered `TimeProvider`; `AddPostgresServices` registers `TimeProvider.System` when none is.
