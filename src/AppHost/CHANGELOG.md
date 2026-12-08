# Meadowlark.Foundation.AppHost changelog

Each entry starts with **Added**, **Changed**, **Fixed**, **Removed** or **Upgrading**; an **Upgrading** entry says
what a consumer changes to take the version. Changes waiting for a release are under **Unreleased**.

## Unreleased

- **Added** `PublishBehindContainerAppsIngress()`, for a service published to Azure Container Apps: it sets
  `ASPNETCORE_FORWARDEDHEADERS_ENABLED` and `ForwardedHeaders__TrustAnyProxy`, so the service takes the visitor's address
  and scheme from the ingress, the only thing that can reach the container, and `Meadowlark.Foundation.Web` starts.
  `PublishBehindContainerAppsIngress(ingressNetwork)` trusts only that network instead. Run here, neither changes
  anything. Aspire sets `ASPNETCORE_FORWARDEDHEADERS_ENABLED` on every published project, so a published web host that
  calls neither, and lists no proxy, stops as it starts.
- **Added** `ProjectHost.BuildAsync(resource, entryPoint, options)`, in `Meadowlark.Foundation.AppHost.Testing`, for a
  service's tests: it reads the environment the app host's model gives a resource, as published by default, and runs
  the host's entry point with exactly that until it has built its host, so a key the app host gives and the host does
  not read, which `AddSettings` refuses, fails the test instead of the deploy. `ProjectHostOptions` reads the
  environment as run instead, and gives values in place of the app host's expressions.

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
