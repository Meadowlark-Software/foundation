# Meadowlark.Foundation.AppHost.Azure

Publishes an Aspire app host to Azure Container Apps: the service database on Azure Database for PostgreSQL, Key Vault
data protection, the ingress's forwarded headers, allowed hosts and low-cost settings.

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

var database = builder.AddAzureServiceDatabase(
    "orders", "../Persistence.Migrations.Host/Persistence.Migrations.Host.csproj");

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

`AddAzureServiceDatabase` adds a flexible server, its Key Vault, the database and the migration job as a Container Apps
job when the app host publishes to Azure Container Apps; otherwise, it calls `AddServiceDatabase` from
`Meadowlark.Foundation.AppHost`. Add the compute environments before calling it. `AzureServiceDatabase` holds whichever
resources it added: `Server` and `Vault` on Azure, and `Local` otherwise.

`aspire deploy` runs the migration job and waits for it to succeed before it deploys the services that
`WithServiceDatabase` connects, so they never run against an older schema.

To take over a database already deployed under other names, give them in `AzureServiceDatabaseNames`, so the deployment
changes the existing resources instead of adding empty ones beside them:

```csharp
var database = builder.AddAzureServiceDatabase(
    "quartermaster",
    "../MigrationService/MigrationService.csproj",
    names: new AzureServiceDatabaseNames { Server = "postgres", Vault = "postgres-vault", Migrations = "migrations" });
```

## Lower cost

`PublishAsOneContainerAppReplica` runs a service as one replica, or none while idle. `WithLogAnalyticsLimits` sets the
retention and daily cap of the environment's Log Analytics workspace, and `WithLowestCost` sets a flexible server to
Azure's cheapest configuration. Together they run an app with few users for a few dollars a month.

```csharp
builder.AddAzureContainerAppEnvironment("orders-env").WithLogAnalyticsLimits(retentionInDays: 30, dailyCapInGb: 0.15);

api.PublishAsOneContainerAppReplica(stopWhenIdle: true);
database.Server?.WithLowestCost(backupRetentionInDays: 7);
```

## Data protection

`WithKeyVaultDataProtection` has a service or Container Apps job encrypt its data protection keys with an RSA key in the
given vault, as `Meadowlark.Foundation.DataProtection.Azure` reads it. Every service given the same vault shares the
key. The vault gets purge protection, which Azure never turns off; `KeyVaultDataProtectionOptions` opts out, for a vault
that is created and torn down often, such as one for tests.

```csharp
api.WithKeyVaultDataProtection(vault, new KeyVaultDataProtectionOptions { PurgeProtection = false });
```

On Docker Compose, `WithCertificateDataProtection` in `Meadowlark.Foundation.AppHost` does the same with a certificate.

## Forwarded headers

`PublishBehindContainerAppsIngressTrustingAnyProxy` has a service take the visitor's address and scheme from the
ingress's forwarded headers, which is safe only when the ingress is the only thing that can reach the container. In an
environment joined to a virtual network, or with other apps that call the service directly, trust only the ingress's
network instead:

```csharp
api.PublishBehindContainerAppsIngress(ContainerAppsBuilderExtensions.IngressNetwork);
```

## Allowed hosts

`WithAzureAllowedHosts` sets `AllowedHosts` to the host name Azure gives the service's container app, which
`Meadowlark.Foundation.Web` requires outside Development, followed by any other names, such as a custom domain:

```csharp
var siteHost = builder.AddParameter("site-host");
api.WithAzureAllowedHosts(ReferenceExpression.Create($"{siteHost}"));
```

## Custom domain

`WithCustomDomain` binds a host name of the service's own to its container app. It takes two deployments, because Azure
checks the name's DNS records when it is bound and issues a managed certificate only for a name already bound:

1. Add the name's `CNAME` and `asuid` `TXT` records and deploy without a certificate: the name is bound with HTTPS off.
2. Create the environment's managed certificate for the name, with `az containerapp env certificate create`, and deploy
   again naming it: the name is then served over HTTPS.

`aspire deploy` refuses an empty parameter, so read the certificate's name from a setting and pass a parameter only once
it is set:

```csharp
var certificate = builder.Configuration["Deploy:SiteCertificateName"] is { Length: > 0 } name
    ? builder.AddParameter("site-certificate-name", name)
    : null;

api
    .WithCustomDomain(siteHost, certificate)
    .WithAzureAllowedHosts(ReferenceExpression.Create($"{siteHost}"));
```

Except `AddAzureServiceDatabase`, each method here does nothing when the app host runs.
