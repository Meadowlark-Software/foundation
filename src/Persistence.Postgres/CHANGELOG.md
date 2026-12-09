# Meadowlark.Foundation.Persistence.Postgres changelog

Each entry starts with **Added**, **Changed**, **Fixed**, **Removed** or **Upgrading**; an **Upgrading** entry says
what a consumer changes to take the version. Changes waiting for a release are under **Unreleased**.

## Unreleased

## 0.7.0 (2026-12-09)

- **Changed** After keeping the application role in step, the migration job signs in as it, to the same host and
  database with the same SSL settings, and fails, naming the role and the database, when it cannot. Before, a role the
  services could not sign in as, such as one without `CONNECT` on the database, passed the deploy and failed only once
  the services started.
- **Upgrading** If the migration job now fails saying the application role cannot sign in, fix what the error names
  before the services start, such as with `GRANT CONNECT ON DATABASE <database> TO <role>`.
- **Added** `AddPostgresMigration<TContext>(PostgresMigration)` and `TableRights`: a context can give the application
  role fewer rights than reading, adding, changing and deleting rows, on all its tables with
  `ApplicationRoleRights` or on some entity types' tables with `ApplicationRoleRightsByEntity`, such as no `UPDATE` on a
  table whose rows are only added and deleted. Every right stays the default.

## 0.6.0 (2026-12-09)

- **Changed** Depends on `Meadowlark.Foundation.DataProtection` 0.2.0, which checks the `DataProtection` settings, and
  loads the certificate or key, only when the host starts or the keys are first read or stored, so a service's host is
  built, and its options, including the keys table, are checked, without them.
- **Upgrading** Follow the Upgrading entries of `Meadowlark.Foundation.DataProtection` 0.2.0, which this version brings
  with it.

## 0.5.1 (2026-12-08)

- **Changed** Depends on `Meadowlark.Foundation.Hosting` 0.4.1, which adds `AddLocalSettings`.

## 0.5.0 (2026-12-07)

- **Added** `AddPostgresDevelopmentData<TContext, TData>()` and `IDevelopmentData<TContext>`: in `Development` only, the
  migration job adds a developer's starting rows after migrating.
- **Added** `HasRowVersion`, `ExpectVersion` and `SaveUnlessChangedAsync`, in the `Concurrency` namespace: an entity's
  version is the row's `xmin`, an edit says which version it was made to, and a save of a row changed since answers
  false instead of overwriting it, for the endpoint to answer 409.
- **Changed** An outbox event whose handler has failed `OutboxSettings.MaxAttempts` times, 80 unless set (about three days), is stuck: it
  is logged once as critical and no longer tried, but stays in the table. Before, every event was tried for ever.
- **Added** `IStuckOutboxMessages<TContext>`, registered by `AddOutbox`, lists stuck events with their last error, and
  sends one, or all, back to be tried at once.
- **Added** Metrics on the `Meadowlark.Foundation.Persistence.Postgres` meter: `meadowlark.outbox.deliveries`, counted
  by outbox, event and outcome, and `meadowlark.outbox.delivery.wait`, how long a delivered event waited.
- **Upgrading** An outbox whose events may fail for longer than about three days before someone fixes the handler sets
  `MaxAttempts` higher; otherwise, watch for the critical log or the `stuck` outcome and retry with
  `IStuckOutboxMessages`.
- **Changed** Depends on `Meadowlark.Foundation.Hosting` 0.4.0, and keys each session by `PersonKey()`, the same rule
  as before.
- **Changed** `ContextsWithPendingModelChanges` throws an `InvalidOperationException` naming the context and its
  `PostgresContext.MigrationsAssembly` when that assembly cannot be loaded, because the project calling it does not
  reference it, instead of EF's `FileNotFoundException`, which named only the assembly.

## 0.4.0 (2026-12-07)

- **Added** `IServiceProvider.ContextsWithPendingModelChanges()`, the contexts the migration job migrates whose model
  differs from their migrations' snapshot, each built as the job builds it, without connecting. A test of the
  migration host asserts it is empty, so a change to how a context is registered, such as `SnakeCaseNames` turning on
  by default, fails the test instead of the deploy.
- **Changed** The migration job refuses a context whose history table records none of its migrations while tables
  its model maps already exist, naming them and `PostgresContext.HistorySchema`, and migrates nothing more. The
  database was migrated with the history elsewhere, such as in `public` before 0.3.0, and the job would otherwise apply
  every migration again from the first, failing on a table that exists.

## 0.3.0 (2026-12-07)

- **Changed** `AddPostgresDataProtection` and `AddPostgresDataProtectionKeys` moved to
  `PostgresDataProtectionHostApplicationBuilderExtensions`, in the same namespace, so a call compiles as it is; code
  built against 0.2 is rebuilt.
- **Added** `IHostApplicationBuilder` forms of `AddPostgresMigration<TContext>`, `AddPostgresServices`,
  `AddOutbox<TContext>` and `AddOutboxEvent<TContext, TEvent, THandler>`, which return the builder, so a composition
  root registers everything on the builder, beside `AddPostgresContext` and `AddPostgresMigrationJob`. The
  `IServiceCollection` forms stay, for library code.
- **Changed** `PostgresContext.SnakeCaseNames` is on by default, so a context's tables, columns, keys and indexes get
  snake_case names unless it is turned off.
- **Changed** When `PostgresContext.HistorySchema` is null, a context's migrations history table goes in the schema
  its model's `HasDefaultSchema` sets, so each context keeps its own history without saying so. Before, EF left the
  table unqualified, so Postgres put it in the first schema of the search path, usually `public`, and every context of
  the database shared it. A model with no default schema still leaves it unqualified.
- **Upgrading** Keep an already migrated database as it is. A context that did not set `SnakeCaseNames` sets
  `SnakeCaseNames = false`, or its next migration renames every table, column, key and index. A context whose model
  calls `HasDefaultSchema` and that did not set `HistorySchema` sets `HistorySchema = "public"`, or whichever schema
  `SELECT table_schema FROM information_schema.tables WHERE table_name = '__EFMigrationsHistory'` gives, or the
  migration job, finding no history, applies every migration again. A context that set `SnakeCaseNames = true` and
  `HistorySchema` to its model's default schema, as a repository made by the template does, may drop both.
- **Changed** In the build that writes an API's OpenAPI document, which `ApiDocumentBuild.IsRunning` from
  `Meadowlark.Foundation.Hosting` tells, nothing connects to a database: `AddPostgresContext` needs no connection
  string and uses none that is set, and adds no readiness check; `AddPostgresDataProtection` keeps the keys in memory and
  does not call `SharedDataProtection.Protect`; `AddPostgresJobLock` needs no connection string and adds no lock; and
  the sessions' sweeper, like every scheduled job, does not run. Before, that build needed a placeholder connection
  string, and read the keys from, and took the sweeper's lock on, whatever database it named.
- **Upgrading** A service that kept that build off the database itself, such as with a placeholder connection string,
  an in-memory key store or `Jobs:session-sweeper:Enabled=false` set only under `GetDocument.Insider`, can drop it.

- **Changed** A service no longer makes data protection keys, and the migration job's application role may only read
  a migrated schema's `data_protection_keys` table. Whoever could write as the application, such as through SQL
  injection or with the role's password, could add a key they knew, which ASP.NET accepts even when
  `ProtectKeysWith…` encrypts its own, and forge sessions with it, or rewrite or delete every key.
- **Added** `builder.AddPostgresDataProtectionKeys<TContext>()`, for the migration host: after migrating, the job
  stores data protection keys for a year ahead, each taking over two days before the one before it expires, through
  `Meadowlark.Foundation.DataProtection`. Given `importFrom`, the store the keys were kept in before, such as ASP.NET's
  Redis store, it first copies its keys and revocations into the table, as they are, so what they protected stays
  readable.
- **Changed** `AddPostgresDataProtection` and `AddPostgresDataProtectionKeys` take a `SharedDataProtection`, in place of
  the `protect` callback, with an `ApplicationName` that several services, such as an API and a worker, can share.
- **Upgrading** Replace `AddPostgresDataProtection<TContext>(protect)` with
  `AddPostgresDataProtection<TContext>(new SharedDataProtection { Protect = protect })`. In the migration host, call
  `AddPostgresDataProtectionKeys` with the same context and `SharedDataProtection`, and run the job at least once a
  year. A service with no key that has not expired cannot protect anything until the job has run. A service that set
  its own application discriminator sets `ApplicationName` to it instead, or it can no longer read what it protected.
- **Fixed** The migration job also fails, naming `Persistence:ApplicationRole:Name`, when that role owns, or is a
  member of the owner of, a table, view, sequence or function in a migrated schema, or is a member of
  `pg_read_all_data`, `pg_write_all_data`, `pg_read_server_files`, `pg_write_server_files`,
  `pg_execute_server_program`, `pg_signal_backend`, `pg_monitor`, `pg_checkpoint` or `pg_create_subscription`. It set
  such a role's password and kept those rights, so the services ran with them.
- **Upgrading** If the migration job now fails naming `Persistence:ApplicationRole:Name`, give the objects the error
  names to the role the migrations connect as, or take the predefined roles it names from the application role.
- **Changed** `AddPostgresDataProtection` and `AddPostgresSessions` stop the host from starting, with an
  `OptionsValidationException` naming `HasDataProtectionKeys()` or `HasSessions()` and the context, when the context's
  model lacks it. Before, the first read of the key ring or the first sign-in failed, with an error naming an internal
  type.
- **Changed** `AddPostgresMigrationJob` fails when `Persistence:ApplicationRole:Name` is set without
  `Persistence:ApplicationRole:Password`, as it already did for the password without the name. Before, the job only
  logged a warning and skipped the grants, so the tables the latest migrations added stayed closed to the role.
- **Upgrading** If the migration host now fails naming `Persistence:ApplicationRole:Password`, set the password where
  the name is set, or remove the name where no role is wanted, such as in tests.
- **Changed** Depends on `Meadowlark.Foundation.Hosting` 0.3.0.

## 0.2.0 (2026-12-07)

- **Changed** Depends on `Meadowlark.Foundation.Hosting` 0.2.0.
- **Added** `services.MigratedContexts()` lists the contexts added with `AddPostgresMigration`, in the order the
  migration job migrates them, read from the registrations without building a container.
- **Added** `services.AddPostgresContext<TContext>(configuration, context)` registers a context on an
  `IServiceCollection`, reading its connection string from the configuration given, as the `IHostApplicationBuilder`
  overload does, so code that registers on the services alone need not take the builder.
- **Added** `PostgresContext.ReadinessCheck`, on by default: turned off, the context's database gets no `postgres-`
  readiness check, such as when Aspire's Npgsql integration already adds one.
- **Added** `ICollisionRetry` runs work again on a serialization failure or deadlock, as `ISerializableWork` does,
  but opens no transaction: the body opens its own at the isolation level it needs, or runs without one.
  `AddPostgresServices`, and so `AddPostgresContext`, registers it.
- **Fixed** Signing in on a request that already carries a session, which the cookie handler renews rather than
  replaces, now moves the session to the person signing in, so `IPersonSessions.EndAllAsync` ends it for them and no
  longer for whoever signed in on it before.
- **Fixed** The migration job fails, naming `Persistence:ApplicationRole:Name`, when that role already exists with more
  rights than the grants give it: when it is, or is a member of, the role the job connects as, owns a migrated schema
  or is a member of its owner, or has `SUPERUSER`, `CREATEROLE`, `CREATEDB`, `BYPASSRLS` or `REPLICATION`. It set
  such a role's password and kept its rights, so the services ran with them.
- **Upgrading** If the migration job now fails naming `Persistence:ApplicationRole:Name`, set it to a role made for
  the application alone, or a name no role has yet so the job makes one, or take the rights the error names from it.
- **Added** `AddPostgresDataProtection<TContext>(protect)`, which encrypts each data protection key before it is
  stored, such as with Azure Key Vault or a certificate, so reading the keys table is not enough to forge a session.

## 0.1.0

The changes up to this version are in the repository's commit history.
