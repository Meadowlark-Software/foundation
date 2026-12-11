# Meadowlark.Foundation.AppHost

What every Meadowlark service's Aspire app host shares: its Postgres database, the migration job that runs before the
service, the least-privilege role the service connects as, the health probes the service defaults answer, and the
client the service serves from its own origin.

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
  is lowercase letters, digits and hyphens. Published, the volume is `<name>-postgres-data`, so publishing from another
  checkout finds the same data; run here, Aspire names it for the app host's directory. Published to Docker Compose,
  the server gets a healthcheck, `pg_isready` over TCP, unless the app host sets one, and the migration job waits for
  it to pass, not merely for the container to start.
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
  callers' behalf, so an Aspire update that changes them changes this package, not the app host. The endpoint is never
  external, run or published, even when `WithExternalHttpEndpoints()` is called after `WithHealthProbes()`. It is put
  back to internal as the app starts, as Aspire gives no earlier moment, so a model read without starting the app, such
  as a test's, sees it internal only when `WithExternalHttpEndpoints()` is called first.
- **Health probes, published.** Run here, Aspire picks a free health port, as the services share this machine's
  network. Published, the endpoint listens on 8081 in the container, or on
  `WithHealthProbes(new HealthProbeOptions { PublishedPort = 9091 })`, so the platform's probes know where to ask; it
  must differ from the service's other ports. Being internal, it gets an internal port mapping from Container Apps,
  which takes one external endpoint, and Compose exposes it only to the Compose network. Published to Docker Compose,
  the service gets a healthcheck that asks `/health/live` every 30 seconds, with 5 to answer, 3 retries and 30 seconds
  to start, so Docker shows a service that stops answering as unhealthy, and another may wait for it with
  `condition: service_healthy`. The .NET images have no curl, so it asks
  with bash's `/dev/tcp`. A healthcheck the app host sets itself with `PublishAsDockerComposeService` is kept instead.
  A port the app host moves with `WithEndpoint("health", …)` is the one `Health__Port`, the probes and the healthcheck
  use, and publishing stops when the health port is another endpoint's too.

  A chiseled image has no shell, so the healthcheck fails there and the service never turns healthy. The .NET SDK
  picks one itself for a project with `PublishAot=true`, as it does when `ContainerFamily` names a chiseled family. For
  such a service, either give it a base image with bash in `ContainerBaseImage`, or set a healthcheck its image can
  run with `PublishAsDockerComposeService`, or, when nothing waits on the service, one whose `Test` is `["NONE"]`,
  which Compose takes as no healthcheck.
- **The client.** `WithClient(name, appDirectory, buildDirectory)` gives a service its JavaScript client from the same
  origin, so the app host says once what runs here and what is published:

  ```csharp
  builder
      .AddDotnetProject("orders-api", "../Web.Api.Host/Web.Api.Host.csproj")
      .WithHealthProbes()
      .WithClient("orders-client", "../../angular-app", "dist/orders-app/browser");
  ```

  Run here, the client's development server runs as `name`, with its `start` script, after the service starts, on an
  external HTTP endpoint whose port it is told in `PORT`, and with the service's address, such as
  `services__orders-api__http__0`, to pass the API's paths on to. Published, the client is built in a Node.js image,
  with `npm ci` and `npm run build`, on the version its `.nvmrc` names, and `buildDirectory`, relative to
  `appDirectory`, is copied into the service's image as `wwwroot`, which `Meadowlark.Foundation.Web`'s `UseWebDefaults`
  and `MapApi` serve, with the API's paths and `/health` kept from the pages. The client itself is not deployed, to
  Azure Container Apps or Docker Compose, so the service is the one that answers. Keep `node_modules/` and the build's
  folders out of the image with a `.dockerignore` in the client's directory, as `@meadowlark-software/schematics` makes
  one. `ClientOptions` gives another `RunScript`, a fixed `DevServerPort`, such as 4200, and, for a client whose build
  needs more than its own directory, such as another workspace of the same npm project, a `PublishDockerfile` of its
  own and the `PublishContext` it builds from, both relative to the app host's directory; its build must end under
  `/app`, as Aspire's does. `WaitsForService = false` starts the development server beside the service rather than
  after it, for one that needs nothing from the service to start, such as Astro's, which then is not held up by the
  database and migrations. The client the call returns takes what else its development server needs, such as
  `WithEnvironment("API_URL", api.GetEndpoint("http"))`; published, nothing reads it. An app host whose tests run
  without the development server keeps the call when it publishes, which is what puts the client in the image:

  ```csharp
  if (builder.ExecutionContext.IsPublishMode || !builder.Configuration.GetValue<bool>("Frontend:Skip"))
  {
      api.WithClient("orders-site", "../../frontend/web", "dist", new ClientOptions { WaitsForService = false });
  }
  ```
- **Departing from the defaults.** `ServiceDatabaseOptions` names another role, `ApplicationRole`, or leaves out the
  volume, `DataVolume = false`. Everything else goes through the builders `ServiceDatabase` returns: `Server`, such as
  `database.Server.WithImageTag("17.6")` or `WithPgAdmin()`; `Database`; and `Migrations`, such as
  `database.Migrations.WithEnvironment("DataProtection__Protection", "Certificate")`.
- **A database placed elsewhere.** A package that adds the service database on another server, as
  `Meadowlark.Foundation.AppHost.Azure` does, follows the same conventions through `ServiceDatabaseConventions`: the
  role `RoleOf(name, options)` gives, the password parameter `AddRolePassword(builder, name)` adds, and the variables
  `RoleNameVariable` and `RolePasswordVariable` the migration job reads them from. `PublishTarget.EnvironmentOf` gives
  the compute environment a resource is published to, as this package decides it.
- **The hosts a service answers for.** `WithAllowedHosts(hosts)` sets `AllowedHosts` when published, to each of
  `hosts` separated by `;`, such as `ReferenceExpression.Create($"{builder.AddParameter("orders-allowed-hosts")}")`;
  `Meadowlark.Foundation.Web` refuses to start outside Development without it. Run here it changes nothing. On Azure
  Container Apps, `Meadowlark.Foundation.AppHost.Azure`'s `WithAzureAllowedHosts` adds the name Azure gives the service.
- **Behind a proxy on Docker Compose.** `PublishBehindComposeProxy(ComposeProxyBuilderExtensions.DockerNetworks)` has a
  service published to Compose take the visitor's address and scheme from the headers a proxy beside it forwards, such
  as Caddy's, when they come from that network: `172.16.0.0/12`, Docker's, or a parameter, for a server that runs
  Podman, whose networks are in `10.89.0.0/16`. It sets `ASPNETCORE_FORWARDEDHEADERS_ENABLED` and
  `ForwardedHeaders__KnownNetworks__0`. Run here, or published anywhere else, it changes nothing; on Azure Container
  Apps, `PublishBehindContainerAppsIngress` does the same for the ingress.
- **Data protection on Docker Compose.** `WithCertificateDataProtection()` has a service published to Docker Compose
  encrypt its data protection keys with a certificate, as `Meadowlark.Foundation.DataProtection`'s `Certificate` way
  reads it: it mounts the PFX file the parameter `data-protection-certificate-file` names on the Docker host, read-only,
  at `/run/secrets/data-protection.pfx`, and sets `DataProtection__Protection=Certificate`,
  `DataProtection__CertificatePath` and `DataProtection__CertificatePassword`, from the secret parameter
  `data-protection-certificate-password`. Every service it is called for shares the two parameters, so they share the
  keys. The two parameters are added only when a service is published to Compose, so a deploy to anywhere else never
  asks for them. Run here, where development needs no encryption, or published anywhere else, it changes nothing. Losing the certificate signs everyone out and leaves whatever the keys
  protected unreadable, so keep a copy apart from the server. On Azure, `Meadowlark.Foundation.AppHost.Azure`'s
  `WithKeyVaultDataProtection(vault)` does the same with a Key Vault key.

  ```csharp
  builder
      .AddDotnetProject("orders-api", "../Web.Api.Host/Web.Api.Host.csproj")
      .WithCertificateDataProtection();
  ```

## Testing what the app host gives a service

`Meadowlark.Foundation.AppHost.Testing` builds a service's host, in a test, with the environment the app host's model
gives it.

What a service published to Azure Container Apps needs, such as `PublishBehindContainerAppsIngress`, is in
`Meadowlark.Foundation.AppHost.Azure`.
