# Meadowlark.Foundation.AppHost

What every Meadowlark service's Aspire app host shares: its Postgres database, the migration job that runs before the
service, the least-privilege role the service connects as, and the health probes the service defaults answer.

```csharp
var builder = DistributedApplication.CreateBuilder(args);

var database = builder.AddServiceDatabase("orders", "../Persistence.Migrations.Host/Persistence.Migrations.Host.csproj");

builder
    .AddDotnetProject("orders-api", "../Web.Api.Host/Web.Api.Host.csproj")
    .WithServiceDatabase(database)
    .WithHealthProbes()
    .PublishBehindContainerAppsIngress();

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
- **Azure Container Apps.** `PublishBehindContainerAppsIngress()`, published, sets `ASPNETCORE_FORWARDEDHEADERS_ENABLED`
  and `ForwardedHeaders__TrustAnyProxy`, so the service takes the visitor's address and scheme from the
  `X-Forwarded-For` and `X-Forwarded-Proto` the ingress sends. The ingress is the only thing that can reach the container,
  and it has no fixed address to list; without the headers every visitor would seem to be the ingress, and the rate
  limits would count them as one. Aspire sets `ASPNETCORE_FORWARDEDHEADERS_ENABLED` on every published project, and
  `Meadowlark.Foundation.Web` stops the start when it is set with no proxy listed and `TrustAnyProxy` not set, so a web
  service published without this, or a proxy of its own, does not start. Where something besides the ingress can reach
  the container, `PublishBehindContainerAppsIngress("100.100.0.0/16")` trusts only the network the ingress comes from.
  Run here, it changes nothing.

## Testing what the app host gives a service

A host whose settings are checked, with `AddSettings` or `AddWebDefaults`, stops as it starts on a key it does not
read. A key the app host sets and the host does not read therefore passes every test that builds the host with
settings of its own, and stops the deploy. `ProjectHost.BuildAsync`, in `Meadowlark.Foundation.AppHost.Testing`, reads
the environment the app host's model gives a resource, through Aspire's `ExecutionConfigurationBuilder`, and runs the
host's entry point with exactly that environment until it has built its host. The host's composition runs, with its
settings checks and the options checked as it starts, and the host is not run: no hosted service starts, and nothing is
migrated or connected to.

The test project references the app host, the host, `Aspire.Hosting.Testing` and this package, and builds the app host's
model as `aspire publish` does:

```csharp
using System.Reflection;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
using Meadowlark.Foundation.AppHost.Testing;

public sealed class DeploymentTests
{
    [Fact]
    public async Task TheMigrationJobStartsWithWhatADeploymentGivesIt()
    {
        var token = TestContext.Current.CancellationToken;
        await using var appHost = await DistributedApplicationTestingBuilder.CreateAsync<Projects.AppHost>(["--operation", "publish"], token);
        var migrations = appHost.Resources.OfType<IResourceWithEnvironment>().Single(resource => resource.Name == "orders-migrations");

        // Published, the connection string is the expression a deployment resolves, which the host would parse.
        using var host = await ProjectHost.BuildAsync(
            migrations,
            Assembly.Load("Orders.Persistence.Migrations.Host"),
            new ProjectHostOptions
            {
                Values = new Dictionary<string, string> { ["ConnectionStrings__orders-db"] = "Host=localhost;Database=orders;Username=test;Password=test" },
            },
            token);
    }
}
```

- **What the host is given.** Each variable is given as the configuration the host would read from it, `__` as `:`,
  and with the `DOTNET_` or `ASPNETCORE_` prefix also without it, as command-line arguments, so the test process's own
  variables stay as they are for the tests beside it. They still reach the host, as they always do. The host's
  environment is `Production`, as deployed, unless the app host names another, and its content root is the project's
  directory, so it reads its own `appsettings.json`.
- **Values.** Published, a value a deployment resolves is the expression it resolves, such as
  `{orders-db.connectionString}`. `ProjectHostOptions.Values` gives another value for a variable the app host gives;
  naming one it does not give is refused, so the host is never given a key a deployment does not give it.
- **Run.** `ProjectHostOptions.Operation = DistributedApplicationOperation.Run` reads what a running app host gives
  instead. Build the model in the same operation, so the branches it takes on `IsPublishMode` are the ones being
  tested. Run, every endpoint the values name must be allocated, so the app must have been started.
- **A failure** is an `InvalidOperationException` naming the host and the resource, with what the host threw, such as
  `Orders:Unread is not a setting OrdersSettings reads`, as its message and inner exception.
- **The entry point** is the assembly's: a top-level `Program`, async or not. `ProjectHost` stops it as it builds the
  host, through the announcement the generic host makes, as `WebApplicationFactory` does.
