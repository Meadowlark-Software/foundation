# Meadowlark.Foundation.Persistence.Postgres

EF Core on Postgres, with a migration job, a job lock, collision retries, data protection keys, sessions, an outbox,
keyset paging, and optimistic concurrency.

```csharp
var protection = SharedDataProtection.FromConfiguration(builder);
builder.AddPostgresContext<OrdersContext>(new PostgresContext { ConnectionStringName = "orders-db" });
builder.AddPostgresDataProtection<OrdersContext>(protection);
builder.AddPostgresSessions<OrdersContext>();
builder.AddPostgresJobLock("orders-db");
```

The registration methods are in `Meadowlark.Foundation.Persistence.Postgres.DependencyInjection`. Most features have
their own namespace, such as `Meadowlark.Foundation.Persistence.Postgres.Outbox`. For libraries, `AddPostgresContext`,
`AddPostgresMigration`, `AddPostgresServices`, `AddOutbox`, and `AddOutboxEvent` also have `IServiceCollection`
overloads.

## Settings

`PostgresContext`, `PostgresMigration`, `OutboxSettings`, `SessionSettings`, and `CollisionRetrySettings` hold each
feature's settings. Create them in code, or read them from a configuration section with `SettingsReader` in
`Meadowlark.Foundation.Hosting`.

```csharp
var outbox = SettingsReader.Read<OutboxSettings>(builder.Configuration, "Orders:Outbox");
builder.AddOutbox<OrdersContext>(outbox);
```

## Contexts

`AddPostgresContext` registers a context on Npgsql with snake_case names, its migrations history in the schema its
model's `HasDefaultSchema` sets, and a readiness check of its database. A database migrated with EF's own names keeps
them through `PostgresContext`'s `SnakeCaseNames` and `HistorySchema`.

`PostgresContext.FromConfiguration` reads `ConnectionStringName` and `MigrationsAssembly` from the `Persistence`
section. Set the rest in code.

```csharp
builder.AddPostgresContext<OrdersContext>(PostgresContext.FromConfiguration(builder.Configuration) with
{
    SnakeCaseNames = false,
    HistorySchema = "public",
});
```

## Migration job

Run a separate host before the services start to migrate the database. It also creates the application role the
services connect as, from the `Persistence:ApplicationRole` section, with only the rights they need, and then stops.

```csharp
var builder = Host.CreateApplicationBuilder(args);
builder.AddPostgresContext<OrdersContext>(orders);
builder.AddPostgresMigration<OrdersContext>();
builder.AddPostgresMigrationJob();
await builder.Build().RunAsync();
```

To give the role fewer rights on a context's tables, pass a `PostgresMigration` with `ApplicationRoleRights` for every
table or `ApplicationRoleRightsByEntity` for some.

```csharp
builder.AddPostgresMigration<PricesContext>(new PostgresMigration
{
    ApplicationRoleRights = TableRights.Select | TableRights.Insert | TableRights.Delete,
});
```

`AddPostgresDevelopmentData` makes the job add rows from an `IDevelopmentData<TContext>` to a developer's database. In a
test, use `MigratedContexts` to check that no context was left out, and `ContextsWithPendingModelChanges` to check that
none needs a migration.

```csharp
builder.AddPostgresDevelopmentData<OrdersContext, StarterOrders>();
```

## Job lock

`AddPostgresJobLock` runs each scheduled job of `Meadowlark.Foundation.Jobs` in one process of the service at a time,
through a Postgres advisory lock. Add it when the service runs in more than one process.

## Retrying collisions

`ISerializableWork` runs work in a Serializable transaction and retries it after a serialization failure or deadlock.
The body must commit the transaction. `ICollisionRetry` is the same retry for a body that opens its own transaction, or
none. Pass `CollisionRetrySettings` to `AddPostgresServices` to change how both retry.

```csharp
await work.RunAsync(context, async token =>
{
    var order = await context.Orders.SingleAsync(order => order.Id == id, token);
    order.Ship();
    await context.SaveChangesAsync(token);
    await context.Database.CommitTransactionAsync(token);
}, cancellationToken);
```

## Data protection keys

`AddPostgresDataProtection` reads ASP.NET's data protection keys from the context's table. The migration job stores them
with `AddPostgresDataProtectionKeys`, and the services can only read them. `SharedDataProtection` in
`Meadowlark.Foundation.DataProtection` sets how the keys are shared and encrypted. Call
`modelBuilder.HasDataProtectionKeys()` in the context and add a migration.

```csharp
// On the migration host:
builder.AddPostgresDataProtectionKeys<OrdersContext>(protection);
```

## Sessions

`AddPostgresSessions` stores the sessions of a cookie sign-in, such as `AddCookieSignIn` in `Meadowlark.Foundation.Web`,
in the context's table. The cookie holds only a random key, and ending a session ends every copy of it. Call
`modelBuilder.HasSessions()` in the context and add a migration.

Signing out with `AddCookieSignIn` then ends every session of the person. To end anyone's sessions, such as after a
password change, use `IPersonSignOuts` in `Meadowlark.Foundation.Hosting`.

```csharp
await signOuts.SignOutEverywhereAsync(user.RequiredPersonKey(), cancellationToken);
```

## Outbox

An outbox stores events in the same transaction as the data they describe. After it commits, a scheduled job delivers
each event to its `IOutboxHandler<TEvent>` at least once. `IStuckOutboxMessages<TContext>` lists and retries the events
that kept failing.

```csharp
builder.AddOutbox<OrdersContext>(new OutboxSettings { JobName = "orders-outbox" });
builder.AddOutboxEvent<OrdersContext, OrderPlaced, OrderPlacedHandler>("order-placed");

// In OrdersContext.OnModelCreating, then add a migration:
modelBuilder.HasOutbox();

// Wherever the order is saved:
context.Orders.Add(order);
outbox.Add(new OrderPlaced(order.Id));
await context.SaveChangesAsync(cancellationToken);
```

## Paging

`ToPageAsync` reads a query one page at a time by keyset. A deep page costs the same as the first, and rows added or
removed between pages do not make later rows repeat or be skipped. The page is `null` if the cursor is not valid;
`OkOrBadCursor` in `Meadowlark.Foundation.Web` turns that into a 400 problem.

```csharp
static readonly KeysetOrder<Order, DateTimeOffset, long> Newest =
    new(order => order.PlacedAt, order => order.Id, Descending: true);

var page = await context.Orders.Where(order => order.CustomerId == customerId)
    .ToPageAsync(Newest, new PageRequest(after, size), cancellationToken);
return page?.Select(OrderSummary.Of);
```

## Optimistic concurrency

`HasRowVersion` maps a `uint` property to the row's `xmin`, so no migration adds a column. Return the version with what
an endpoint reads. `ExpectVersion` and `SaveUnlessChangedAsync` then save an edit only if the row has not changed since.

```csharp
modelBuilder.Entity<Note>().HasRowVersion(note => note.Version);

context.ExpectVersion(note, edit.Version);
note.Text = edit.Text;
return await context.SaveUnlessChangedAsync(cancellationToken)
    ? TypedResults.NoContent()
    : Problems.Failed(409, "changed");
```
