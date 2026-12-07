# Meadowlark.Foundation.AppHost changelog

Each entry starts with **Added**, **Changed**, **Fixed**, **Removed** or **Upgrading**; an **Upgrading** entry says
what a consumer changes to take the version. Changes waiting for a release are under **Unreleased**.

## Unreleased

## 0.1.0 (2026-12-07)

- **Added** `builder.AddServiceDatabase(name, migrations)`, for an Aspire app host: a Postgres container with its data
  in a volume, its database, a generated secret for the application role's password, kept in the app host's user
  secrets, and the migration job, which waits for the database, migrates it as the administrator and keeps the role in
  step. It returns a `ServiceDatabase`, whose `Server`, `Database` and `Migrations` builders change what it made, and
  `ServiceDatabaseOptions` names another role or leaves out the volume.
- **Added** `WithServiceDatabase(database)`, which gives a service the application role's connection string, never the
  administrator's, and starts it once the database is up and the migration job has finished.
- **Added** `WithHealthProbes()`, which gives a .NET project a `health` endpoint on the port `Health__Port` names, kept
  out of its other endpoints, and probes `/health/live` and `/health/ready` there, as
  `Meadowlark.Foundation.ServiceDefaults` answers them.
