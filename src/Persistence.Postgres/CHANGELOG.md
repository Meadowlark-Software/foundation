# Meadowlark.Foundation.Persistence.Postgres changelog

Each entry starts with **Added**, **Changed**, **Fixed**, **Removed** or **Upgrading**; an **Upgrading** entry says
what a consumer changes to take the version. Changes waiting for a release are under **Unreleased**.

## Unreleased

- **Changed** A service no longer makes data protection keys, and the migration job's application role may only read
  a migrated schema's `data_protection_keys` table. Whoever could write as the application, such as through SQL
  injection or with the role's password, could add a key they knew, which ASP.NET accepts even when
  `ProtectKeysWith…` encrypts its own, and forge sessions with it, or rewrite or delete every key.
- **Added** `builder.AddPostgresDataProtectionKeys<TContext>()`, and an overload taking `protect`, for the migration
  host: after migrating, the job stores data protection keys for a year ahead, each taking over two days before the
  one before it expires, encrypted as `protect` says.
- **Upgrading** In the migration host, call `AddPostgresDataProtectionKeys` with the context, and the same `protect`,
  given to the service's `AddPostgresDataProtection`, and run the job at least once a year. A service with no key
  that has not expired cannot protect anything until the job has run.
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
