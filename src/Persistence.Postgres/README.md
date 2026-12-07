# Meadowlark.Foundation.Persistence.Postgres

EF Core on Postgres, the same way in every service. Types are in `Meadowlark.Foundation.Persistence.Postgres`;
registration is in `Meadowlark.Foundation.Persistence.Postgres.DependencyInjection`.

- **Contexts.** `builder.AddPostgresContext<OrdersContext>(new PostgresContext { ConnectionStringName = "orders-db" })`
  registers the context on Npgsql with the connection string `ConnectionStrings:orders-db`, and throws at startup when
  it is not set (except under `dotnet ef`, which needs none). `PostgresContext` also sets the migrations assembly, the
  history table's schema and name, and `SnakeCaseNames`, which names tables and columns in snake_case. Code that
  registers on an `IServiceCollection` calls `services.AddPostgresContext<OrdersContext>(configuration, context)`,
  which does the same, reading the connection string from the configuration it is given.
- **Migration job.** A separate host, run before the services start, migrates the database and stops:

  ```csharp
  var builder = Host.CreateApplicationBuilder(args);
  builder.AddPostgresContext<OrdersContext>(orders);
  builder.Services.AddPostgresMigration<OrdersContext>();
  builder.AddPostgresMigrationJob();
  await builder.Build().RunAsync();
  ```

  Contexts are migrated in the order they are added. When it fails, the process exits with a non-zero code.
  `services.MigratedContexts()` lists them in that order, read from the registrations without building a container,
  so a test can check that no context was left out.
- **Application role.** The migration job connects as the database owner. When `Persistence:ApplicationRole:Name` and
  `Password` are set, it then creates that role, or sets its password, and grants it use of each migrated schema and
  read and write on its tables and sequences, except the migration history and the `data_protection_keys` table, which
  it may only read, and no more. It fails, changing nothing, when the role already exists with more than that: when it is, or is a member of, the role the
  job connects as; owns, or is a member of the owner of, a migrated schema or a table, view, sequence or function in
  one; is a member of a predefined role that reads or writes every table, the server's files or programs, or other
  sessions, such as `pg_read_all_data`, `pg_write_all_data` or `pg_monitor`; or has `SUPERUSER`, `CREATEROLE`,
  `CREATEDB`, `BYPASSRLS` or `REPLICATION`. Services connect as that role. The server is sent only the password's
  SCRAM-SHA-256 hash, never the password, so its statement log cannot hold it; the password must therefore be printable
  ASCII. With neither the name nor the password, as in tests, the job logs a warning and leaves roles alone; with only
  one of them, `AddPostgresMigrationJob` fails.
- **Job lock.** `builder.AddPostgresJobLock("jobs-db")` runs each scheduled job in one process of the service at a
  time, through a session-level advisory lock on the database `ConnectionStrings:jobs-db` names; every process must
  name the same one. A process holds a job's lock on a connection of its own, not pooled and with keepalives, so the
  lock is freed when the process stops, dies or is cut off, and another process takes the job over within the
  schedule's `RetryWhileHeldElsewhere`. Advisory locks need no privileges, so the application role can hold them.
- **Serializable work.** `ISerializableWork.RunAsync(context, body, cancellationToken)` runs `body` in a Serializable
  transaction and runs it again, up to five attempts, when Postgres reports a serialization failure or deadlock. The
  body commits with `context.Database.CommitTransactionAsync` when its work should stand.
  `AddPostgresContext` registers it; `services.AddPostgresServices()` registers it alone.
- **Retry on a collision.** `ICollisionRetry.RunAsync(context, body, cancellationToken)` is the same retry without the
  transaction: the body opens its own, at the isolation level it needs, such as Repeatable Read, and commits it, or runs
  without one. Before the next attempt, the context's tracked changes are cleared and a transaction the body left open
  is rolled back; one it committed stays, so each attempt must be safe to run again. It is registered beside
  `ISerializableWork`.
- **Data protection keys.** `builder.AddPostgresDataProtection<OrdersContext>()` reads ASP.NET's data protection keys,
  which protect session cookies, from the context's `data_protection_keys` table, under the host's application name, so
  every process of a service reads what any of them protected, and another service's cannot. Call
  `modelBuilder.HasDataProtectionKeys()` in the context and add a migration; without it, the host fails to start. A
  service makes no keys: the migration host calls `builder.AddPostgresDataProtectionKeys<OrdersContext>()`, and after
  migrating the context the job stores enough for a year ahead, each taking over two days before the one before it
  expires, so the keys go on rotating between deploys. The job must run at least once a year, since a service whose
  keys have all expired cannot protect anything. The application role may only read the keys, as ASP.NET accepts a key
  stored unencrypted even when it encrypts its own, so whoever could add one, such as through SQL injection in any part
  of the service or with the role's password, could add a key they knew and forge sessions with it. Unless protected,
  the keys are stored as ASP.NET writes them, unencrypted, so whoever can read the table, or a backup of it, can forge
  a session or read one kept by `AddPostgresSessions`. Outside development, encrypt them with a key held elsewhere, by
  passing both calls the same `protect`, such as `protection => protection.ProtectKeysWithAzureKeyVault(keyId,
  credential)` from the `Azure.Extensions.AspNetCore.DataProtection.Keys` package, or
  `protection => protection.ProtectKeysWithCertificate(...)`. To revoke every key, such as after a leak, connect as the
  database owner, add a revocation with ASP.NET's `IKeyManager.RevokeAllKeys` or delete the rows, then run the job,
  which starts new keys at once; until it runs, the service cannot protect anything.
- **Sessions.** `builder.AddPostgresSessions<OrdersContext>()` keeps the sessions of the cookie sign-in, such as
  `AddCookieSignIn`'s in `Meadowlark.Foundation.Web`, in the context's `sessions` table, so the cookie holds only a
  random key. Ending a session deletes its row, so a copy of the cookie stops working too, and
  `IPersonSessions.EndAllAsync(person, cancellationToken)` ends every session of one person, such as after a password
  change: `person` is their `NameIdentifier` claim at signing in, or their `Name` when they have none. Each request
  reads its session's row. Signing in on a request that already carries a session keeps that session's key and gives it
  to whoever signs in, so call `HttpContext.SignOutAsync` first, which ends it, and the sign-in then gets a new key that
  a cookie planted beforehand does not hold. The rows hold the person's claims protected by data protection, so every
  process must share its keys, as `AddPostgresDataProtection` does. A job named `session-sweeper` removes lapsed rows
  hourly. Call `modelBuilder.HasSessions()` in the context and add a migration; without it, the host fails to start.
- **Readiness.** `AddPostgresContext` adds a health check of its database, `postgres-` and the connection string's name,
  once for contexts that share one. It connects as the service does and has five seconds to answer. The health
  server's `/health/ready` runs it, and `/health/live` does not, so a database outage takes processes out of rotation
  without restarting them. `PostgresContext { ReadinessCheck = false }` leaves it out, such as when Aspire's Npgsql
  integration already checks the same database; a database shared by contexts is checked if any of them leaves it on.

- **Outbox.** Events written with the data they describe, in the same transaction, and delivered after it commits.
  Types are in `Meadowlark.Foundation.Persistence.Postgres.Outbox`:

  ```csharp
  builder.Services.AddOutbox<OrdersContext>(new OutboxSettings { JobName = "orders-outbox" });
  builder.Services.AddOutboxEvent<OrdersContext, OrderPlaced, OrderPlacedHandler>("order-placed");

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
  `PollInterval`. A handler that throws leaves its event in the table with the error, tried again after 10 seconds,
  doubling each time up to an hour; none is dropped. Delivery is at least once and only roughly in order, so a handler
  must cope with an event twice. An event is stored as JSON under the name it was added with, so renaming its type
  does not strand rows already written. Add `AddPostgresJobLock` when the service runs in more than one process.

- **Paging.** `query.ToPageAsync(order, new PageRequest(after, size), cancellationToken)` reads one page of a query
  by where the last one ended, not by counting rows, so a deep page costs what the first does and rows added or removed
  between pages neither repeat nor skip the rest. Types are in `Meadowlark.Foundation.Persistence.Postgres.Paging`:

  ```csharp
  static readonly KeysetOrder<Order, DateTimeOffset, long> Newest = new(order => order.PlacedAt, order => order.Id, Descending: true);

  var page = await context.Orders.Where(order => order.CustomerId == customerId)
      .ToPageAsync(Newest, new PageRequest(after, size), cancellationToken);
  return page is null ? Problems.Failed(400, "badCursor") : TypedResults.Ok(page.Select(OrderSummary.Of));
  ```

  An order sorts by one key, such as when an order was placed, then by a unique one, such as its ID, both the same way;
  neither may be null, and an index on the two lets Postgres read each page straight from it. A page holds `size` rows,
  50 unless asked and never more than 200, and `Next`, the cursor to the next page, null after the last. The cursor
  names its order, so one from another order, or text that is not a cursor, gives null for the endpoint to refuse.

Retry waits use the registered `TimeProvider`; `AddPostgresServices` registers `TimeProvider.System` when none is.
