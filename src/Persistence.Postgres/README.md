# Meadowlark.Foundation.Persistence.Postgres

EF Core on Postgres, the same way in every service. Types are in `Meadowlark.Foundation.Persistence.Postgres`;
registration is in `Meadowlark.Foundation.Persistence.Postgres.DependencyInjection`.

- **Contexts.** `builder.AddPostgresContext<OrdersContext>(new PostgresContext { ConnectionStringName = "orders-db" })`
  registers the context on Npgsql with the connection string `ConnectionStrings:orders-db`, and throws at startup when
  it is not set (except under `dotnet ef`, which needs none). `PostgresContext` also sets the migrations assembly, the
  history table's schema and name, and `SnakeCaseNames`, which names tables and columns in snake_case.
- **Migration job.** A separate host, run before the services start, migrates the database and stops:

  ```csharp
  var builder = Host.CreateApplicationBuilder(args);
  builder.AddPostgresContext<OrdersContext>(orders);
  builder.Services.AddPostgresMigration<OrdersContext>();
  builder.AddPostgresMigrationJob();
  await builder.Build().RunAsync();
  ```

  Contexts are migrated in the order they are added. When it fails, the process exits with a non-zero code.
- **Application role.** The migration job connects as the database owner. When `Persistence:ApplicationRole:Name` and
  `Password` are set, it then creates that role, or sets its password, and grants it use of each migrated schema and
  read and write on its tables and sequences, and no more. Services connect as that role. Without a password the job
  logs a warning and leaves roles alone.
- **Job lock.** `builder.AddPostgresJobLock("jobs-db")` runs each scheduled job in one process of the service at a
  time, through a session-level advisory lock on the database `ConnectionStrings:jobs-db` names; every process must
  name the same one. A process holds a job's lock on a connection of its own, not pooled and with keepalives, so the
  lock is freed when the process stops, dies or is cut off, and another process takes the job over within the
  schedule's `RetryWhileHeldElsewhere`. Advisory locks need no privileges, so the application role can hold them.
- **Serializable work.** `ISerializableWork.RunAsync(context, body, cancellationToken)` runs `body` in a Serializable
  transaction and runs it again, up to five attempts, when Postgres reports a serialization failure or deadlock. The
  body commits with `context.Database.CommitTransactionAsync` when its work should stand.
  `AddPostgresContext` registers it; `services.AddPostgresServices()` registers it alone.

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

Retry waits use the registered `TimeProvider`; `AddPostgresServices` registers `TimeProvider.System` when none is.
