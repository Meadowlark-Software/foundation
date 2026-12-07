# Meadowlark.Foundation.AppHost

What every Meadowlark service's Aspire app host shares: its Postgres database, the migration job that runs before the
service, the least-privilege role the service connects as, and the health probes the service defaults answer.

```csharp
var builder = DistributedApplication.CreateBuilder(args);

var database = builder.AddServiceDatabase("orders", "../Persistence.Migrations.Host/Persistence.Migrations.Host.csproj");

builder
    .AddDotnetProject("orders-api", "../Web.Api.Host/Web.Api.Host.csproj")
    .WithServiceDatabase(database)
    .WithHealthProbes();

await builder.Build().RunAsync();
```

- **The database.** `builder.AddServiceDatabase(name, migrations)` adds a Postgres container, `<name>-postgres`, with
  its data in a volume, so it survives a restart, and its database, `<name>-db`, called `<name>` on the server. `name`
  is lowercase letters, digits and hyphens.
- **The application role.** Services connect as a role that may read and change rows but not tables, `<name>_app`
  with each hyphen an underscore. Its password is a parameter, `<name>-db-app-password`, a secret of 32 letters and
  digits generated on the first run and kept in the app host's user secrets, so give the app host a `UserSecretsId`.
  A deployment asks for it like any other secret parameter.
- **The migration job.** `migrations` is the migration host's project file, relative to the app host's directory. It
  runs as `<name>-migrations`, after the database is up, with the administrator's connection string,
  `ConnectionStrings__<name>-db`, and the role in `Persistence__ApplicationRole__Name` and `Password`, which
  `Meadowlark.Foundation.Persistence.Postgres`'s migration job reads to create the role, or set its password, and grant
  it the migrated schemas.
- **A service.** `WithServiceDatabase(database)` gives a service `ConnectionStrings__<name>-db`, which signs in as the
  application role, never as the administrator, and starts it only once the database is up and the migration job has
  exited successfully. `database.ApplicationConnectionString` is the same connection string, for a resource that takes
  it some other way.
- **Health probes.** `WithHealthProbes()` gives a .NET project an HTTP endpoint, `health`, on the port it is told in
  `Health__Port`, where `Meadowlark.Foundation.ServiceDefaults`' health server listens, and keeps it out of the
  service's other endpoints, so the API never serves on it. Aspire probes liveness at `/health/live` and readiness at
  `/health/ready`, with five seconds to answer. Aspire marks its probes experimental; this package uses them on its
  callers' behalf, so an Aspire update that changes them changes this package, not the app host.
- **Departing from the defaults.** `ServiceDatabaseOptions` names another role, `ApplicationRole`, or leaves out the
  volume, `DataVolume = false`. Everything else goes through the builders `ServiceDatabase` returns: `Server`, such as
  `database.Server.WithImageTag("17.6")` or `WithPgAdmin()`; `Database`; and `Migrations`, such as
  `database.Migrations.WithEnvironment("DataProtection__Protection", "Certificate")`.
