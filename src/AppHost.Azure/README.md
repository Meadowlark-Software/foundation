# Meadowlark.Foundation.AppHost.Azure

Publishes an Aspire app host to Azure Container Apps: the service database on Azure Database for PostgreSQL, Key Vault
data protection, the ingress's forwarded headers, allowed hosts, deploy checks, low-cost settings, and a shut-off for
floods of traffic.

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

When the app host publishes to Azure Container Apps, `AddAzureServiceDatabase` adds a flexible server, its Key Vault,
the database, and a migration job. Otherwise, it calls `AddServiceDatabase` from `Meadowlark.Foundation.AppHost`. Add
the compute environments before calling it. The returned `AzureServiceDatabase` has `Server` and `Vault` on Azure, and
`Local` otherwise.

`aspire deploy` runs the migration job and waits for it to succeed before it deploys the services that
`WithServiceDatabase` connects.

To take over a database already deployed under other names, give those names in `AzureServiceDatabaseNames`. Its remarks
list what to do before the first deployment.

```csharp
var database = builder.AddAzureServiceDatabase(
    "quartermaster",
    "../MigrationService/MigrationService.csproj",
    names: new AzureServiceDatabaseNames { Server = "postgres", Vault = "postgres-vault", Migrations = "migrations" });
```

## Deploy steps

A deployment succeeds once Azure has accepted the new revisions, even if one then refuses to start and the old one keeps
serving. `WithRevisionCheck` makes `aspire deploy` wait for each app's new revision to start, and fail if one does not.

`RunContainerAppJobOnDeploy` runs a job on every deployment and waits for it to succeed. Use it for a job that is safe to
run again, such as an import that adds only what is missing.

```csharp
builder.AddAzureContainerAppEnvironment("orders-env").WithRevisionCheck();

builder.AddDotnetProject("orders-import", "../Import.Host/Import.Host.csproj")
    .WithServiceDatabase(database)
    .PublishAsAzureContainerAppJob()
    .RunContainerAppJobOnDeploy();
```

## Lower cost

`PublishAsOneContainerAppReplica` runs a service as one replica, or none while idle. `WithLogAnalyticsLimits` sets the
retention and daily cap of the environment's Log Analytics workspace, and `WithLowestCost` sets a flexible server to
the lowest-cost configuration Azure offers.

```csharp
builder.AddAzureContainerAppEnvironment("orders-env").WithLogAnalyticsLimits(retentionInDays: 30, dailyCapInGb: 0.15);

api.PublishAsOneContainerAppReplica(stopWhenIdle: true);
database.Server?.WithLowestCost(backupRetentionInDays: 7);
```

## Flood shut-off

Azure bills the data an app sends and the requests it takes, and a pay-as-you-go subscription has no spending limit.
`WithFloodShutOff` makes `aspire publish` write a Bicep template that stops a service's container app when its traffic
passes a limit, until someone starts it again. `aspire deploy` does not apply the template;
[the guide](https://github.com/Meadowlark-Software/foundation/blob/main/docs/flood-shut-off.md) says how to choose the
limits, apply it, and start the app again.

```csharp
api.WithFloodShutOff(new FloodShutOffOptions { MaxSentInGb = 5, MaxRequests = 500_000, ActionGroupName = "orders-maintainer" });
```

## Data protection

`WithKeyVaultDataProtection` configures a service or Container Apps job that uses
`Meadowlark.Foundation.DataProtection.Azure` to encrypt its data protection keys with a key in the given vault. Every
service given the same vault shares the key. The vault gets purge protection, which Azure never turns off. Opt out with
`KeyVaultDataProtectionOptions` for a vault that is created and deleted often, such as one for tests:

```csharp
api.WithKeyVaultDataProtection(vault, new KeyVaultDataProtectionOptions { PurgeProtection = false });
```

On Docker Compose, `WithCertificateDataProtection` in `Meadowlark.Foundation.AppHost` does the same with a certificate.

## Forwarded headers

`PublishBehindContainerAppsIngressTrustingAnyProxy` configures a service to take the visitor's address and scheme from
forwarded headers. It is safe only when nothing but the ingress can reach the container. In an environment joined to a
virtual network, or with other apps that call the service directly, trust only the ingress's network instead:

```csharp
api.PublishBehindContainerAppsIngress(ContainerAppsBuilderExtensions.IngressNetwork);
```

## Allowed hosts

`WithAzureAllowedHosts` sets `AllowedHosts` to the host name Azure gives the service's container app, which
`Meadowlark.Foundation.Web` requires outside Development, followed by each name given to `WithCustomDomain`. Pass any
other name, such as one that another proxy serves:

```csharp
api.WithAzureAllowedHosts(ReferenceExpression.Create($"orders.example.com"));
```

## Custom domain

`WithCustomDomain` binds a custom host name to a service's container app. It takes two deployments: the first binds the
name without a certificate, and the second serves it over HTTPS with the managed certificate you create in between. The
method's remarks list the steps. Read the certificate's name from a setting, and pass a parameter only once it is set:

```csharp
var siteHost = builder.AddParameter("site-host");
var certificate = builder.Configuration["Deploy:SiteCertificateName"] is { Length: > 0 } name
    ? builder.AddParameter("site-certificate-name", name)
    : null;

api
    .WithCustomDomain(siteHost, certificate)
    .WithAzureAllowedHosts();
```

Except `AddAzureServiceDatabase` and `WithServiceDatabase`, these methods do nothing when the app host runs.
