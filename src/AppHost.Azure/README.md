# Meadowlark.Foundation.AppHost.Azure

What a Meadowlark service's Aspire app host adds when it publishes to Azure Container Apps: the service database on
Azure Database for PostgreSQL flexible server, and a Key Vault key for the service's data protection keys. Run here,
nothing changes: the database is the Postgres container `Meadowlark.Foundation.AppHost` makes. It is a package of its own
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
    .PublishBehindContainerAppsIngress();

if (vault is not null)
{
    api.WithKeyVaultDataProtection(vault);
}

await builder.Build().RunAsync();
```

## The service database

- **Run here.** `builder.AddAzureServiceDatabase(name, migrations, options)` calls `AddServiceDatabase` with the same
  arguments, so the container, its volume, the database, the application role's password and the migration job are
  exactly what that makes, and `database.Local` is what it returned, such as for `database.Local?.Server.WithPgWeb()`.
  `Server` and `Vault` are null.
- **Published.** It adds instead an Azure Database for PostgreSQL flexible server, `<name>-postgres`, that signs in with
  a password, as the services connect with a plain connection string; a Key Vault of its own, `<name>-postgres-kv`,
  where Aspire keeps the administrator's connection string; and the database, `<name>-db`, called `<name>` on the server.
  `database.Server` and `database.Vault` are their builders, such as for
  `database.Server?.ConfigureInfrastructure(...)` to change the server's size or backup retention. `Local` is null.
- **The application role.** The same as `AddServiceDatabase`'s: `<name>_app`, with each hyphen an underscore, or
  `ServiceDatabaseOptions.ApplicationRole`, and its password the secret parameter `<name>-db-app-password`.
  `ServiceDatabaseOptions.DataVolume` applies only run here.
- **The migration job.** Published, `<name>-migrations` is a Container Apps job, as a container app is started again
  whenever it exits. It is given the administrator's connection string from the server's vault, which only it may read,
  and the role in `Persistence__ApplicationRole__Name` and `Password`. It is started by hand, not by the deploy: start
  it after each deploy that brings migrations, before the services take traffic, such as with
  `az containerapp job start`.
- **A service.** `WithServiceDatabase(database)` gives a service `ConnectionStrings__<name>-db`, which signs in as the
  application role, and starts it once the database is up and the migration job has finished, where the platform runs
  waits. Published, the connection string names the server's host on port 5432 with `SSL Mode=Require`, and the service
  is given no role on the server's vault: Aspire takes the host as a use of the server, and would otherwise let the
  service read the administrator's login.
- **Reaching the server.** Aspire's flexible server allows connections from any address in Azure. For a server reached
  only from a virtual network, add a private endpoint for `database.Server` with `Aspire.Hosting.Azure.Network`.

## Data protection

`WithKeyVaultDataProtection(vault)` has a service encrypt its data protection keys with a Key Vault key, as
`Meadowlark.Foundation.DataProtection.Azure`'s `AzureKeyVault` way reads it. Published, it:

- provisions an RSA key, `data-protection`, that may only wrap and unwrap, in `vault`, once per vault, so every service
  given the same vault shares it;
- gives the service's managed identity Key Vault Crypto User on the vault, and no other role;
- sets `DataProtection__Protection=AzureKeyVault`, `DataProtection__KeyVaultKeyId` to the key's URI without a version,
  and `DataProtection__ManagedIdentityClientId` to the client ID of the user-assigned identity Aspire gives the service.

Run here, where development needs no encryption, it changes nothing. Losing the key signs everyone out and leaves
whatever the keys protected unreadable, so turn on the vault's purge protection, which cannot be turned off again:

```csharp
vault.ConfigureInfrastructure(infrastructure =>
{
    foreach (var service in infrastructure.GetProvisionableResources().OfType<KeyVaultService>())
    {
        service.Properties.EnablePurgeProtection = true;
    }
});
```

On Docker Compose, `Meadowlark.Foundation.AppHost`'s `WithCertificateDataProtection()` does the same with a mounted
certificate.
