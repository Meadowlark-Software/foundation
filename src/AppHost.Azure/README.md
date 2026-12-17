# Meadowlark.Foundation.AppHost.Azure

Publishes an Aspire app host to Azure Container Apps: the service database on Azure Database for PostgreSQL, Key Vault
data protection, the forwarded headers of the ingress, allowed hosts and low-cost settings. When the app host runs, the
database is the Postgres container from `Meadowlark.Foundation.AppHost`.

```csharp
using Meadowlark.Foundation.AppHost;
using Meadowlark.Foundation.AppHost.Azure;

var builder = DistributedApplication.CreateBuilder(args);

IResourceBuilder<AzureKeyVaultResource>? vault = null;
if (builder.ExecutionContext.IsPublishMode)
{
    builder.AddAzureContainerAppEnvironment("orders-env");
    vault = builder.AddAzureKeyVault("orders-vault");
}

var database = builder.AddAzureServiceDatabase("orders", "../Persistence.Migrations.Host/Persistence.Migrations.Host.csproj");

var api = builder
    .AddDotnetProject("orders-api", "../Web.Api.Host/Web.Api.Host.csproj")
    .WithServiceDatabase(database)
    .WithHealthProbes()
    .WithExternalHttpEndpoints()
    .WithAzureAllowedHosts()
    .PublishBehindContainerAppsIngressTrustingAnyProxy();

if (vault is not null)
{
    api.WithKeyVaultDataProtection(vault);
    database.Migrations.WithKeyVaultDataProtection(vault);
}

await builder.Build().RunAsync();
```

## Service database

`AddAzureServiceDatabase(name, migrations, options)` calls `AddServiceDatabase` when the app host runs, or publishes to
a compute environment other than Azure Container Apps, such as Docker Compose. `database.Local` is what it returned,
such as for `database.Local?.Server.WithPgWeb()`, and `Server` and `Vault` are `null`. The choice is made from the
compute environments added before the call: Azure when there is none or one is a Container Apps environment. Add
environments first; one added later that would change the choice stops the app host when it starts.

When published to Azure, it adds instead:

- an Azure Database for PostgreSQL flexible server, `<name>-postgres`, which uses password authentication;
- a Key Vault, `<name>-postgres-kv`, that holds the administrator's connection string, which only the migration job can
  read;
- the database, `<name>-db`, called `<name>` on the server;
- the same application role and password as `AddServiceDatabase`;
- the migration job, `<name>-migrations`, as a Container Apps job.

`database.Server` and `database.Vault` are their builders, such as for `database.Server?.ConfigureInfrastructure(...)`.
`ServiceDatabaseOptions.DataVolume` applies only to the Postgres container.

### Migrations

`aspire deploy` runs the migration job in its own step, `migrate-<name>`, after the job is provisioned, waits for it to
succeed, and only then provisions the container apps of the services given the database, so they never run against an
older schema. The step starts the job through Azure Resource Manager as the identity `aspire deploy` signs in with,
which needs permission to start jobs in the resource group, as Contributor gives. A job that fails, or is still running
after 35 minutes, stops the deployment. A deployment of the Bicep by other means must start the job with
`az containerapp job start` before the services are updated.

### Services

`WithServiceDatabase(database)` gives a service `ConnectionStrings__<name>-db`, which signs in as the application role,
and starts it after the database is up and the migration job has finished. When published to Azure, the connection
string names the server's host on port 5432 with `SSL Mode=VerifyFull`, and the service gets no role on the server's
vault, so it cannot read the administrator's login.

The services and the migration job connect only when the server's certificate names its host and chains to a root
their container trusts. The .NET images include the system's certificates, so rebuild them periodically; an image of
your own needs `ca-certificates`. The migration job connects first, so a certificate it cannot verify stops the
deployment before the services change.

Aspire's flexible server allows connections from any address in Azure. For a server reached only from a virtual network,
add a private endpoint for `database.Server` with `Aspire.Hosting.Azure.Network`.

### Taking over an existing database

Azure names each resource from its name in the app host, such as `postgres-<suffix>` for a server named `postgres`, so
publishing a database deployed under other names with the defaults adds a new, empty server beside it. Give its names,
and the deployment changes the existing resources instead:

```csharp
var database = builder.AddAzureServiceDatabase(
    "quartermaster",
    "../MigrationService/MigrationService.csproj",
    names: new AzureServiceDatabaseNames { Server = "postgres", Vault = "postgres-vault", Migrations = "migrations" });
```

The names apply only when the app host publishes. The database on the server is called `name`, so choose the name that
matches it. Aspire names the administrator's login and password parameters `<server>-username` and `<server>-password`,
so the deployment's saved ones are reused. Before the first deployment that takes it over:

- Keep the server's settings, such as its size, storage and version, with `database.Server?.ConfigureInfrastructure`,
  or the deployment changes them to Aspire's defaults.
- Services now get `ConnectionStrings__<name>-db`; read that name in place of the old one. Aspire adds its secret to the
  vault and leaves the old one there.
- The migration job must create the application role, as `Meadowlark.Foundation.Persistence.Postgres`'s migration host
  does from `Persistence__ApplicationRole__Name` and `Persistence__ApplicationRole__Password`. On its first run, it
  creates the role and grants it rows, but not tables, in the schemas of the contexts it migrates, before any service
  changes. Add every context the services use to the job, or its schema stays closed to them. The job checks that the
  role owns no tables, so a service that changes tables at run time, such as by creating a partition, must move that
  into a migration first.
- Keep each context's migration history where it is. For a history table `ef_migrations_history` in each context's own
  schema, set `PostgresContext`'s `HistoryTable = "ef_migrations_history"` and `HistorySchema` to that schema, and keep
  `SnakeCaseNames` as the model was made. The migration host refuses to start when a context's tables exist but its
  history table records none of its migrations.

## Lower cost

An app with few users can run for a few dollars a month.

`PublishAsOneContainerAppReplica()` runs the service as one replica, and
`PublishAsOneContainerAppReplica(stopWhenIdle: true)` as none while idle, so the first request after an idle period
waits a few seconds. By default, a container app
adds a replica for every ten concurrent requests, up to ten, and each replica keeps its own rate-limit counts and runs
every scheduled job. A service that must stay up through a restart sets its own scale with `PublishAsAzureContainerApp`
instead.

`WithLogAnalyticsLimits(retentionInDays, dailyCapInGb)`, on the Container Apps environment, sets the retention of the
Log Analytics workspace Aspire creates for it, from 30 to 730 days, and the GB it ingests per UTC day. Log Analytics'
first 5 GB a month are free, about 0.15 GB a day. An environment given its own workspace with
`WithAzureLogAnalyticsWorkspace` fails to publish; set the limits on that workspace instead.

```csharp
builder.AddAzureContainerAppEnvironment("orders-env").WithLogAnalyticsLimits(retentionInDays: 30, dailyCapInGb: 0.15);
```

`WithLogAnalyticsLimits(new LogAnalyticsLimits { RetentionInDays = 90 })` makes the cap optional. If called more than
once, the last call's values apply, including removing an earlier cap.

`database.Server?.WithLowestCost(backupRetentionInDays)`, or the same on any `AddAzurePostgresFlexibleServer`, sets the
server to Burstable `Standard_B1ms`, 32 GB of storage, backups kept for 7 to 35 days in its region only, and no high
availability. A Burstable server runs slowly once it has spent the credits it earns while idle, and without high
availability it is down while Azure patches it. A server published with `PublishAsExisting` is left unchanged.

## Data protection

`WithKeyVaultDataProtection(vault)` has a service published to Azure Container Apps encrypt its data protection keys
with a Key Vault key, as `Meadowlark.Foundation.DataProtection.Azure`'s `AzureKeyVault` protection reads it. It:

- provisions an RSA key, `data-protection`, that can only wrap and unwrap, once per vault, so every service given the
  same vault shares it;
- gives the service's managed identity Key Vault Crypto User on the vault, in addition to any role it already has;
- sets `DataProtection__Protection=AzureKeyVault`, `DataProtection__KeyVaultKeyId` to the key's URI without a version,
  and `DataProtection__ManagedIdentityClientId` to the client ID of the service's user-assigned identity;
- turns off the container app's `runtime.dotnet.autoConfigureDataProtection`, which Aspire turns on.

A Container Apps job published with `PublishAsAzureContainerAppJob`, such as the migration job, gets the same role and
settings.

The vault can be one the service already uses, such as the server's vault. A service that references a vault keeps the
vault's default role, Key Vault Secrets User, so the migration job can still read the administrator's connection string.
A service given the database with `WithServiceDatabase` gets only Crypto User on that vault. A separate vault for the
key keeps the services' rights on the two apart, and its purge protection apart from the server's.

When published anywhere else, only the key is provisioned. When the app host runs, it does nothing. On Docker Compose,
`WithCertificateDataProtection()` in `Meadowlark.Foundation.AppHost` does the same with a certificate.

### Purge protection

Losing the key signs everyone out and leaves the protected data unreadable, so the vault gets purge protection: a
deleted vault and its keys can be recovered for its retention period, 90 days by default, and no one can purge them
before then. Before the first deployment, note that:

- Azure never turns purge protection off.
- A deleted vault keeps its name for the retention period, so a deployment torn down and recreated within it cannot
  create a vault of the same name: recover the deleted one with `az keyvault recover`, or wait.
- On a vault already deployed without it, the next deployment turns it on, permanently.

A vault that is created and torn down often, such as one for tests, can opt out:

```csharp
api.WithKeyVaultDataProtection(vault, new KeyVaultDataProtectionOptions { PurgeProtection = false });
```

Every service given the same vault must use the same setting, or the app host throws `InvalidOperationException`.
Turning it off has no effect on a vault that already has it. A vault published with `PublishAsExisting` is left
unchanged.

## Forwarded headers

The Container Apps ingress forwards the visitor's address and scheme in `X-Forwarded-For` and `X-Forwarded-Proto`, and
has no fixed address to list as a proxy. `PublishBehindContainerAppsIngressTrustingAnyProxy()` sets
`ASPNETCORE_FORWARDEDHEADERS_ENABLED` and `ForwardedHeaders__TrustAnyProxy` when the service is published to Container
Apps. Otherwise, it does nothing, and the service lists its proxy itself.

```csharp
builder
    .AddDotnetProject("orders-api", "../Web.Api.Host/Web.Api.Host.csproj")
    .PublishBehindContainerAppsIngressTrustingAnyProxy();
```

Trusting any sender is safe only when the ingress is the only thing that can reach the container. In an environment
joined to a virtual network, or with other apps that call the service directly, use
`PublishBehindContainerAppsIngress(ContainerAppsBuilderExtensions.IngressNetwork)`, which trusts only
`100.100.0.0/16` in `ForwardedHeaders__KnownNetworks__0`. Azure does not document where the ingress's requests come
from, so check the address requests come from after the first deployment.

A service is published to Container Apps when it is bound to a Container Apps environment with
`WithComputeEnvironment`, or when that environment is the app host's only compute environment.

## Allowed hosts

`WithAzureAllowedHosts()` sets `AllowedHosts`, when the service is published to Azure Container Apps, to the host name
Azure gives its container app: `<service>.<environment's domain>` when its `http` endpoint is external, or
`<service>.internal.<environment's domain>` when it is not. `Meadowlark.Foundation.Web` refuses to start outside
Development without it. Other names, such as a custom domain, follow, separated by `;`:

```csharp
var siteHost = builder.AddParameter("site-host");
api.WithAzureAllowedHosts(ReferenceExpression.Create($"{siteHost}"));
```

Otherwise, it does nothing, so the app host sets `AllowedHosts` itself there. A service with no `http` endpoint fails to
publish with an `InvalidOperationException`. A later setting of `AllowedHosts` replaces this one.
