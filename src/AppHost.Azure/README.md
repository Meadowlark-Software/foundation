# Meadowlark.Foundation.AppHost.Azure

What a Meadowlark service's Aspire app host adds when it publishes to Azure Container Apps: the service database on
Azure Database for PostgreSQL flexible server, a Key Vault key for the service's data protection keys, and the host
names the service answers for. Run here, nothing changes: the database is the Postgres container `Meadowlark.Foundation.AppHost` makes. It is a package of its own
so an app host that never publishes to Azure takes none of Azure's packages.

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

## The service database

- **Run here.** `builder.AddAzureServiceDatabase(name, migrations, options)` calls `AddServiceDatabase` with the same
  arguments, so the container, its volume, the database, the application role's password and the migration job are
  exactly what that makes, and `database.Local` is what it returned, such as for `database.Local?.Server.WithPgWeb()`.
  `Server` and `Vault` are null.
- **Published elsewhere.** Published to a compute environment that is not Azure Container Apps, such as Docker
  Compose, it does what `AddServiceDatabase` does there, as run here, so one app host publishes to either without a
  branch of its own. It decides from the environments added before it is called, Azure when there is none or one is
  Container Apps', so add them first: one added after that would change the choice stops the app host as it starts.
- **Published to Azure.** It adds instead an Azure Database for PostgreSQL flexible server, `<name>-postgres`, that signs in with
  a password, as the services connect with a plain connection string; a Key Vault of its own, `<name>-postgres-kv`,
  where Aspire keeps the administrator's connection string; and the database, `<name>-db`, called `<name>` on the server.
  `database.Server` and `database.Vault` are their builders, such as for
  `database.Server?.ConfigureInfrastructure(...)` to change the server's size or backup retention. `Local` is null.
- **The application role.** The same as `AddServiceDatabase`'s: `<name>_app`, with each hyphen an underscore, or
  `ServiceDatabaseOptions.ApplicationRole`, and its password the secret parameter `<name>-db-app-password`.
  `ServiceDatabaseOptions.DataVolume` applies only run here.
- **The migration job.** Published, `<name>-migrations` is a Container Apps job, as a container app is started again
  whenever it exits. It is given the administrator's connection string from the server's vault, which only it may read,
  and the role in `Persistence__ApplicationRole__Name` and `Password`. `aspire deploy` runs it in a step of its own,
  `migrate-<name>`, once the job is provisioned, waits for it to succeed, and only then provisions the container apps
  of the services given the database, so they never run against an older schema. The step starts the job through
  Azure Resource Manager as the identity `aspire deploy` signs in with, which needs permission to start jobs in the
  resource group, as Contributor gives; a job that fails, or still runs after 35 minutes, stops the deploy. A deploy of
  the published Bicep by other means starts it with `az containerapp job start` before the services are updated.
- **A service.** `WithServiceDatabase(database)` gives a service `ConnectionStrings__<name>-db`, which signs in as the
  application role, and starts it once the database is up and the migration job has finished, where the platform runs
  waits. Published, its container app is provisioned only after the migration job has succeeded, and the connection string names the server's host on port 5432 with `SSL Mode=VerifyFull`, and the service
  is given no role on the server's vault: Aspire takes the host as a use of the server, and would otherwise let the
  service read the administrator's login.
- **The server's certificate.** The services and the migration job connect only when the server's certificate names its
  host and chains to a root their container's operating system trusts, so nothing between can pose as the server. The
  .NET images carry their system's certificates, which must hold the roots Azure's servers use, so rebuild them now and
  then; an image of your own needs `ca-certificates`. The migration job connects first, as the administrator and as the application role, so a
  certificate it cannot check stops the deploy there, with the services as they were.
- **Taking over a database already deployed.** Azure names each resource from its name in the app host, such as
  `postgres-<suffix>` for a server named `postgres`, so publishing a database deployed under other names with the
  defaults adds a new, empty server beside it. Give its names, and the deploy changes the resources it has instead:

  ```csharp
  var database = builder.AddAzureServiceDatabase(
      "quartermaster",
      "../MigrationService/MigrationService.csproj",
      names: new AzureServiceDatabaseNames { Server = "postgres", Vault = "postgres-vault", Migrations = "migrations" });
  ```

  The names apply only published. The database on the server is called `name`, so choose the name that matches it.
  Aspire names the administrator's login and password parameters after the server, `<server>-username` and
  `<server>-password`, so the deployment's saved ones are used again. Before the first deploy that takes it over:
  - Keep the server's settings, such as its size, storage and version, with `database.Server?.ConfigureInfrastructure`
    as the app host set them before, or the deploy changes them to Aspire's defaults.
  - Services now get `ConnectionStrings__<name>-db`, the same run here and published; read that name in place of the
    old one. Aspire adds its secret to the vault and leaves the old one there.
  - The migration job must be one that keeps the application role, such as `Meadowlark.Foundation.Persistence.Postgres`'s
    migration host, or one of the app's own that reads `Persistence__ApplicationRole__Name` and `Password` and does
    the same: the services sign in as that role, which the database does not have yet. On its first run the job
    creates it, with the generated `<name>-db-app-password`, and grants it rows, but not tables, in the schemas of the
    contexts it migrates, before `aspire deploy` changes any service. Every context the services use must be added to
    the job, or its schema stays closed to them. The tables stay the administrator's, as the job checks that the role
    owns none. A service that changes tables at run time, such as one that creates a partition, needs that moved into a
    migration first.
  - Keep each context's migration history where it is. The migration host takes it from `PostgresContext`: for a
    history table `ef_migrations_history` in each context's own schema, set `HistoryTable = "ef_migrations_history"`
    and `HistorySchema` to that schema, and keep `SnakeCaseNames` as the model was made. It refuses to start when a
    context's tables exist but its history table records none of its migrations, rather than apply them again.
- **Reaching the server.** Aspire's flexible server allows connections from any address in Azure. For a server reached
  only from a virtual network, add a private endpoint for `database.Server` with `Aspire.Hosting.Azure.Network`.

## Costing little

An app used by few people can run for a few dollars a month. Three calls keep the parts that cost most small.

- **Replicas.** `api.PublishAsOneContainerAppReplica()` runs the service as one replica, never more, and
  `PublishAsOneContainerAppReplica(stopWhenIdle: true)` as none while no request is under way, so the first request
  after a quiet spell waits a few seconds for it to start. Left to Azure, a container app adds a replica for every ten
  requests under way, up to ten, so a flood from anyone is paid for ten times over, and each replica keeps its own
  rate-limit counts and runs every scheduled job. The scale is set beside the app's own `PublishAsAzureContainerApp`
  customization, such as a custom domain; a service that must stay up through a restart sets its own scale there
  instead. Run here, or published elsewhere, it changes nothing.

- **Logs.** `environment.WithLogAnalyticsLimits(retentionInDays, dailyCapInGb)`, on the Container Apps environment, has
  the Log Analytics workspace Aspire makes for it keep logs for `retentionInDays`, from 30 to 730, and stop taking them
  in for the rest of the day, in UTC, once it has taken `dailyCapInGb` GB. Both figures are the app's: the retention is
  the one its privacy policy states, and the cap bounds the bill, as Log Analytics' first 5 GB a month are free, about
  0.15 GB a day. An environment given its own workspace with `WithAzureLogAnalyticsWorkspace` stops the publish, as
  the limits belong on that workspace.

  ```csharp
  builder.AddAzureContainerAppEnvironment("orders-env").WithLogAnalyticsLimits(retentionInDays: 30, dailyCapInGb: 0.15);
  ```

  `WithLogAnalyticsLimits(new LogAnalyticsLimits { RetentionInDays = 90 })` takes the same figures as a record, in
  which the cap is optional: with no `DailyCapInGb`, the workspace takes in all it is sent. Called again, the last
  call's figures apply, an earlier cap included.

- **Postgres.** `database.Server?.WithLowestCost(backupRetentionInDays)`, or the same on any
  `AddAzurePostgresFlexibleServer`, makes the server the cheapest Azure offers: Burstable `Standard_B1ms`, 32 GB of
  storage, backups kept for `backupRetentionInDays`, from 7, the default, to 35, in its region only, and no high
  availability. The server's other settings, such as its version, are left as they are, and a `ConfigureInfrastructure`
  called after it may change any of these. Aspire 17 makes the same server when told nothing, but does not promise to
  keep doing so, so the call keeps the cost from changing with an upgrade of Aspire. A server published with
  `PublishAsExisting` is left alone. A Burstable server runs slowly once it has spent the credits it earns while idle,
  and without high availability it is down while Azure patches it.

## Data protection

`WithKeyVaultDataProtection(vault)` has a service encrypt its data protection keys with a Key Vault key, as
`Meadowlark.Foundation.DataProtection.Azure`'s `AzureKeyVault` way reads it. Published to Azure Container Apps, it:

- provisions an RSA key, `data-protection`, that may only wrap and unwrap, in `vault`, once per vault, so every service
  given the same vault shares it;
- gives the service's managed identity Key Vault Crypto User on the vault, beside any role it already has there;
- sets `DataProtection__Protection=AzureKeyVault`, `DataProtection__KeyVaultKeyId` to the key's URI without a version,
  and `DataProtection__ManagedIdentityClientId` to the client ID of the user-assigned identity Aspire gives the service;
- turns off the container app's own `runtime.dotnet.autoConfigureDataProtection`, which Aspire turns on for every .NET
  project, so the platform configures nothing of its own beside the key the service is given.

A Container Apps job, such as the migration job `AddAzureServiceDatabase` adds, which stores the keys ahead of the
services, takes it too: published with `PublishAsAzureContainerAppJob`, it is given the same role and settings, and
nothing is turned off, as a job has no platform data protection.

The vault may be one the service already uses, such as the server's vault `AddAzureServiceDatabase` makes. Aspire gives
a service that references a vault, such as through one of its secrets, the vault's default role, Key Vault Secrets User,
only while the service has no role of its own on it, so the Crypto User role would take it away. The service keeps it:
the migration job, given its server's vault, can still read the administrator's connection string. A service given the
database with `WithServiceDatabase`, which has no role on that vault, gets Crypto User alone, so it still cannot. A
vault of its own for the key keeps the services' rights on the two apart, and its purge protection off the server's.

The service is published to Container Apps when it is bound to a Container Apps environment with
`WithComputeEnvironment`, or when that environment is the app host's only compute environment; published anywhere else,
only the key is provisioned. Run here, where development needs no encryption, it changes nothing.

### Purge protection

Losing the key signs everyone out and leaves whatever the keys protected unreadable, so, published, the vault given to
`WithKeyVaultDataProtection` has purge protection, `enablePurgeProtection: true` in its Bicep: a deleted vault, and its
keys, can be recovered for its retention period, 90 days unless set otherwise, and no one can wipe them before. Know
what that means before the first deploy:

- **Azure never turns it off.** Once a vault has it, no later deploy, portal or CLI can take it away.
- **A deleted vault keeps its name** for the retention period, still soft-deleted, so a deployment torn down and made
  again within it cannot make a vault of the same name: recover the deleted one, with `az keyvault recover`, or wait.
- **On a vault already deployed without it**, the next deploy turns it on, and that change cannot be undone.

A vault made and torn down often, such as one for tests, whose keys protect nothing that must last, can opt out:

```csharp
api.WithKeyVaultDataProtection(vault, new KeyVaultDataProtectionOptions { PurgeProtection = false });
```

Purge protection belongs to the vault, so every service given the same vault must ask for the same, or the app host
stops with an `InvalidOperationException` naming both. Turning it off leaves the setting out of the Bicep, as Azure
refuses `false`, so it changes nothing on a vault that already has it. A vault published with `PublishAsExisting` is
left as it is.

On Docker Compose, `Meadowlark.Foundation.AppHost`'s `WithCertificateDataProtection()` does the same with a mounted
certificate.

## Behind the ingress

Aspire sets `ASPNETCORE_FORWARDEDHEADERS_ENABLED` on each published project with an endpoint, unless
`DisableForwardedHeaders()` says not to, and `Meadowlark.Foundation.Web` stops the start when it is set with no proxy
listed and `TrustAnyProxy` not set. On Container Apps, the ingress forwards the visitor's address and scheme in
`X-Forwarded-For` and `X-Forwarded-Proto` and has no fixed address to list; without the headers every visitor would seem
to be the ingress, and the rate limits would count them as one. `PublishBehindContainerAppsIngressTrustingAnyProxy()` sets
`ASPNETCORE_FORWARDEDHEADERS_ENABLED` and `ForwardedHeaders__TrustAnyProxy` when the service is published to a Container
Apps environment: the one `WithComputeEnvironment` binds it to, or the app host's only compute environment. Run, or
published anywhere else, such as to Docker Compose or Kubernetes, where a client could reach the service without a
proxy, it changes nothing, and the service lists its proxy itself.

```csharp
// Aspire.Hosting.Azure.AppContainers
if (builder.ExecutionContext.IsPublishMode)
{
    builder.AddAzureContainerAppEnvironment("orders-env");
}

builder
    .AddDotnetProject("orders-api", "../Web.Api.Host/Web.Api.Host.csproj")
    .PublishBehindContainerAppsIngressTrustingAnyProxy();
```

Trusting any sender is safe only where the ingress is the only thing that can reach the container. In an
environment joined to a virtual network, or with other apps that call the service directly,
`PublishBehindContainerAppsIngress(ContainerAppsBuilderExtensions.IngressNetwork)` trusts only the network the
ingress comes from, as `ForwardedHeaders__KnownNetworks__0`, so a network the service lists itself goes at another
index. `IngressNetwork` is `100.100.0.0/16`: Azure does not document where the ingress's requests come from, but it
reserves ranges within that network for the environment's own infrastructure in the environments Aspire makes, which
have workload profiles, and a deployed service has seen its ingress there. Where the ingress comes from elsewhere, the
service sees every visitor as the ingress, so check the address requests come from after the first deploy.
`PublishBehindContainerAppsIngressTrustingAnyProxy()` is right wherever only the ingress can reach the container,
whatever address the ingress has.

## Allowed hosts

`Meadowlark.Foundation.Web` refuses to start outside Development when `AllowedHosts` is `*` or unset, so a service
published to Azure needs the names it is reached by. `WithAzureAllowedHosts()`, published to Azure Container Apps, sets
`AllowedHosts` to the host name Azure gives the service's container app, the host of its `http` endpoint as Aspire
writes it in the Bicep:

- `<service>.<environment's domain>` when the endpoint is external, as `WithExternalHttpEndpoints()` makes it;
- `<service>.internal.<environment's domain>`, the name other apps in the environment call it by, when it is not.

Other names, such as a custom domain, follow it, separated by `;`, each given as a `ReferenceExpression`:

```csharp
var siteHost = builder.AddParameter("site-host");
api.WithAzureAllowedHosts(ReferenceExpression.Create($"{siteHost}"));
```

Run here, or published anywhere else, such as to Docker Compose, it changes nothing, so the app host sets `AllowedHosts`
itself there. A service with no `http` endpoint stops the publish with an `InvalidOperationException` naming the
endpoints it has. A setting of `AllowedHosts` made after this call replaces it.
