# Meadowlark.Foundation.AppHost

Adds a service's Postgres database, migration job, health probes and client to an Aspire app host.

```csharp
var builder = DistributedApplication.CreateBuilder(args);

var database = builder.AddServiceDatabase(
    "orders", "../Persistence.Migrations.Host/Persistence.Migrations.Host.csproj");

var api = builder
    .AddDotnetProject("orders-api", "../Web.Api.Host/Web.Api.Host.csproj")
    .WithServiceDatabase(database)
    .WithHealthProbes()
    .WithClient("orders-client", "../../angular-app", "dist/orders-app/browser");

await builder.Build().RunAsync();
```

## Service database

`AddServiceDatabase` adds a Postgres server, its database and a migration job that runs the given project. Services
connect as an application role that can change rows but not tables, with a generated password kept in the app host's
user secrets. `WithServiceDatabase` gives a service the role's connection string and starts it after the migrations.

`ServiceDatabaseOptions` changes the role or turns off the data volume; change anything else through the builders
`ServiceDatabase` returns.

```csharp
database.Server.WithImageTag("17.6");
database.Migrations.WithEnvironment("DataProtection__Protection", "Certificate");
```

A package that adds the database on another server, as `Meadowlark.Foundation.AppHost.Azure` does, follows the same
conventions through `ServiceDatabaseConventions` and `PublishTarget`.

## Health probes

`WithHealthProbes` gives a service an internal `health` endpoint, where `Meadowlark.Foundation.ServiceDefaults`' health
server listens, and probes its liveness and readiness. When published to Docker Compose, the service also gets a
healthcheck, so another service can wait for it. `HealthProbeOptions` sets the port it listens on when published.

```csharp
builder
    .AddDotnetProject("orders-worker", "../Jobs.Host/Jobs.Host.csproj")
    .WithHealthProbes(new HealthProbeOptions { PublishedPort = 9091 });
```

## Client

`WithClient` gives a service its JavaScript client from the same origin. When the app host runs, the client's
development server runs beside the service; when it publishes, the client is built and copied into the service's image,
which `Meadowlark.Foundation.Web` serves. `ClientOptions` changes the run script, the port, the publish Dockerfile and
whether the server waits for the service. `configureClient` adds any other setting to the client; settings chained after
`WithClient` go to the service.

```csharp
api.WithClient(
    "orders-site",
    "../../frontend/web",
    "dist",
    configureClient: site => site.WithEnvironment("API_URL", api.GetEndpoint("http")));
```

An app host whose tests run without the development server must still call `WithClient` when it publishes:

```csharp
if (builder.ExecutionContext.IsPublishMode || !builder.Configuration.GetValue<bool>("Frontend:Skip"))
{
    api.WithClient("orders-site", "../../frontend/web", "dist", new ClientOptions { WaitsForService = false });
}
```

## Publishing

`WithAllowedHosts` sets the host names a published service answers for, which `Meadowlark.Foundation.Web` requires
outside Development. `PublishBehindComposeProxy` has a service published to Docker Compose trust the forwarded headers
of a proxy, such as Caddy, in the given network. `WithCertificateDataProtection` has it encrypt its data protection keys
with a certificate file on the Docker host. Each does nothing when the app host runs.

```csharp
var siteHost = builder.AddParameter("orders-allowed-hosts");

api
    .WithAllowedHosts(ReferenceExpression.Create($"{siteHost}"))
    .PublishBehindComposeProxy(ComposeProxyBuilderExtensions.DockerNetworks)
    .WithCertificateDataProtection();
```

On Azure Container Apps, `Meadowlark.Foundation.AppHost.Azure` has `WithAzureAllowedHosts`,
`PublishBehindContainerAppsIngress` and `WithKeyVaultDataProtection` instead.

## Docker Compose server

`AddCaddyProxy` adds Caddy to a Compose environment when the app host publishes: it serves the site's name on ports 80
and 443, gets and renews the name's certificate itself, waits for the service to be healthy when it has a healthcheck,
and passes requests to the service, which it configures with `PublishBehindComposeProxy`.
`WithServicesRestartedUnlessStopped` restarts every service but one-off jobs, such as the migrations, after a crash or
the server's restart, and `WithJournaldLogging` sends every service's logs to the server's journal.

```csharp
var compose = builder
    .AddDockerComposeEnvironment("orders-env")
    .WithServicesRestartedUnlessStopped()
    .WithJournaldLogging();

var proxyNetwork = builder.AddParameter(
    "proxy-network", ComposeProxyBuilderExtensions.DockerNetworks, publishValueAsDefault: true);
compose.AddCaddyProxy("orders-proxy", siteHost, api, proxyNetwork);
api.WithAllowedHosts(ReferenceExpression.Create($"{siteHost}"));
```

## Testing

`Meadowlark.Foundation.AppHost.Testing` builds a service's host in a test with the environment the app host's model
gives it.
