# Meadowlark.Foundation.AppHost

Adds a service's Postgres database, migration job, health probes and client to an Aspire app host.

```csharp
var builder = DistributedApplication.CreateBuilder(args);

var database = builder.AddServiceDatabase("orders", "../Persistence.Migrations.Host/Persistence.Migrations.Host.csproj");

builder
    .AddDotnetProject("orders-api", "../Web.Api.Host/Web.Api.Host.csproj")
    .WithServiceDatabase(database)
    .WithHealthProbes();

await builder.Build().RunAsync();
```

## Service database

`AddServiceDatabase(name, migrations)` adds a Postgres container, `<name>-postgres`, with its data in a volume, and its
database, `<name>-db`, called `<name>` on the server. `name` is lowercase letters, digits and hyphens. When the app host
publishes, the volume is named `<name>-postgres-data`, so publishing from another checkout finds the same data.

Services connect as an application role, `<name>_app` with each hyphen replaced by an underscore, which can read and
change rows but not tables. Its password is a secret parameter, `<name>-db-app-password`, generated on the first run and
kept in the app host's user secrets, so give the app host a `UserSecretsId`.

The migration job, `<name>-migrations`, runs the project `migrations` names, relative to the app host's directory, after
the database is up. It gets the administrator's connection string and the role in `Persistence__ApplicationRole__Name`
and `Persistence__ApplicationRole__Password`, which `Meadowlark.Foundation.Persistence.Postgres`'s migration job reads
to create the role and grant it the migrated schemas. When published to Docker Compose, the server gets a `pg_isready`
healthcheck, unless the app host sets one, and the migration job waits for it to pass.

`WithServiceDatabase(database)` gives a service `ConnectionStrings__<name>-db`, which signs in as the application role,
and starts the service only after the migration job exits successfully. `database.ApplicationConnectionString` is the
same connection string, for a resource that takes it another way.

`ServiceDatabaseOptions` sets another `ApplicationRole` or turns off the volume with `DataVolume = false`. Change
anything else through the builders `ServiceDatabase` returns:

```csharp
database.Server.WithImageTag("17.6");
database.Migrations.WithEnvironment("DataProtection__Protection", "Certificate");
```

A package that adds the database on another server, as `Meadowlark.Foundation.AppHost.Azure` does, follows the same
conventions through `ServiceDatabaseConventions`. `PublishTarget.EnvironmentOf` gets the compute environment a resource
is published to.

## Health probes

`WithHealthProbes()` gives a .NET project an internal HTTP endpoint, `health`, on the port it gets in `Health__Port`,
where `Meadowlark.Foundation.ServiceDefaults`' health server listens. Aspire probes liveness at `/health/live` and
readiness at `/health/ready`. The endpoint never serves the API and is never external, even when
`WithExternalHttpEndpoints()` is called after `WithHealthProbes()`; a model read without starting the app, such as a
test's, shows it internal only when `WithExternalHttpEndpoints()` is called first. Aspire marks its probes experimental.

When the app host publishes, the endpoint listens on port 8081 in the container, or on the port
`new HealthProbeOptions { PublishedPort = 9091 }` sets; it must differ from the service's other ports. When the app host
runs, Aspire picks a free port. A port the app host changes with `WithEndpoint("health", …)` is the one every probe
uses, and publishing stops when another endpoint uses it too.

When published to Docker Compose, the service gets a healthcheck that calls `/health/live` every 30 seconds with bash's
`/dev/tcp`, so another service can wait for it with `condition: service_healthy`. A healthcheck the app host sets with
`PublishAsDockerComposeService` is kept instead.

A chiseled image has no shell, so the healthcheck fails there and the service never becomes healthy. The .NET SDK picks
a chiseled image for a project with `PublishAot=true`, or when `ContainerFamily` names a chiseled family. For such a
service, set a base image with bash in `ContainerBaseImage`, set a healthcheck its image can run with
`PublishAsDockerComposeService`, or, when nothing waits on the service, set one whose `Test` is `["NONE"]`.

## Client

`WithClient(name, appDirectory, buildDirectory)` gives a service its JavaScript client from the same origin:

```csharp
builder
    .AddDotnetProject("orders-api", "../Web.Api.Host/Web.Api.Host.csproj")
    .WithHealthProbes()
    .WithClient("orders-client", "../../angular-app", "dist/orders-app/browser");
```

When the app host runs, the client's development server runs as `name` with its `start` script, after the service
starts, on an external HTTP endpoint whose port it gets in `PORT`, and with the service's address, such as
`services__orders-api__http__0`. Settings added to the returned builder, such as
`WithEnvironment("API_URL", api.GetEndpoint("http"))`, reach the development server.

When the app host publishes, the client is built in a Node.js image with `npm ci` and `npm run build`, on the version
its `.nvmrc` names, and `buildDirectory` is copied into the service's image as `wwwroot`, which
`Meadowlark.Foundation.Web` serves. The client itself is not deployed. Keep `node_modules/` and build folders out of the
image with a `.dockerignore` in the client's directory, as `@meadowlark-software/schematics` makes one.

`ClientOptions` sets another `RunScript`, a fixed `DevServerPort`, such as 4200, or, for a client whose build needs more
than its own directory, a `PublishDockerfile` and the `PublishContext` it builds from, both relative to the app host's
directory; the build must end under `/app`. `WaitsForService = false` starts the development server beside the service,
for one that needs nothing from the service to start.

An app host whose tests run without the development server must still call `WithClient` when it publishes, because the
call puts the client in the image:

```csharp
if (builder.ExecutionContext.IsPublishMode || !builder.Configuration.GetValue<bool>("Frontend:Skip"))
{
    api.WithClient("orders-site", "../../frontend/web", "dist", new ClientOptions { WaitsForService = false });
}
```

## Allowed hosts

`WithAllowedHosts(hosts)` sets `AllowedHosts` when the app host publishes, to `hosts` separated by `;`, such as
`ReferenceExpression.Create($"{builder.AddParameter("orders-allowed-hosts")}")`. `Meadowlark.Foundation.Web` refuses to
start outside Development without it. When the app host runs, it does nothing. On Azure Container Apps,
`WithAzureAllowedHosts` in `Meadowlark.Foundation.AppHost.Azure` adds the name Azure gives the service.

## Docker Compose behind a proxy

`PublishBehindComposeProxy(ComposeProxyBuilderExtensions.DockerNetworks)` has a service published to Compose take the
visitor's address and scheme from the forwarded headers of a proxy, such as Caddy, in that network. Pass a parameter
instead for a server that runs Podman, whose networks are in `10.89.0.0/16`. It sets
`ASPNETCORE_FORWARDEDHEADERS_ENABLED` and `ForwardedHeaders__KnownNetworks__0`. Otherwise, it does nothing; on Azure
Container Apps, `PublishBehindContainerAppsIngress` does the same for the ingress.

## Data protection on Docker Compose

`WithCertificateDataProtection()` has a service published to Compose encrypt its data protection keys with a
certificate, as `Meadowlark.Foundation.DataProtection`'s `Certificate` protection reads it:

```csharp
builder
    .AddDotnetProject("orders-api", "../Web.Api.Host/Web.Api.Host.csproj")
    .WithCertificateDataProtection();
```

It mounts the PFX file that the `data-protection-certificate-file` parameter names on the Docker host, read-only, at
`/run/secrets/data-protection.pfx`, and sets `DataProtection__Protection=Certificate`, `DataProtection__CertificatePath`
and `DataProtection__CertificatePassword`, from the secret parameter `data-protection-certificate-password`. Every
service shares the two parameters, so they share the keys. The parameters are added only when a service is published to
Compose, so a deployment anywhere else never asks for them. Otherwise, it does nothing.

Losing the certificate signs everyone out and leaves the protected data unreadable, so keep a copy apart from the
server. On Azure, `WithKeyVaultDataProtection(vault)` in `Meadowlark.Foundation.AppHost.Azure` does the same with a Key
Vault key.

## Testing

`Meadowlark.Foundation.AppHost.Testing` builds a service's host in a test with the environment the app host's model
gives it.
