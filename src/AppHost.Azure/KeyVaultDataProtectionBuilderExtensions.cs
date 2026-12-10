using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Azure;
using Aspire.Hosting.Azure.AppContainers;
using Azure.Provisioning;
using Azure.Provisioning.AppContainers;
using Azure.Provisioning.Expressions;
using Azure.Provisioning.KeyVault;
using Azure.Provisioning.Primitives;

namespace Meadowlark.Foundation.AppHost.Azure;

/// <summary>Data protection keys encrypted with a Key Vault key, for a service published to Azure.</summary>
/// <remarks>Static because extension methods must be.</remarks>
public static class KeyVaultDataProtectionBuilderExtensions
{
    // The names Meadowlark.Foundation.DataProtection reads from its section, and its Azure package's way.
    internal const string ProtectionVariable = "DataProtection__Protection";
    internal const string ProtectionWay = "AzureKeyVault";
    internal const string KeyIdVariable = "DataProtection__KeyVaultKeyId";
    internal const string ClientIdVariable = "DataProtection__ManagedIdentityClientId";

    /// <summary>The key's name in the vault.</summary>
    internal const string KeyName = "data-protection";

    internal const string KeyUriOutput = "keyUri";

    internal const string AutoConfigureProperty = "AutoConfigureDataProtection";

    /// <summary>
    /// Azure.Provisioning has no type for a key, so it is a template of its own in the caller's vault. Deploying it again
    /// leaves the key as it is; the services name it without a version, and each entry of the key ring records the
    /// version that wrapped it.
    /// </summary>
    private const string KeyBicep = $$"""
        // Aspire gives every template its location; the key lives in the vault's, so it is not used.
        #disable-next-line no-unused-params
        param location string = resourceGroup().location

        param vaultName string

        resource vault 'Microsoft.KeyVault/vaults@2023-07-01' existing = {
          name: vaultName
        }

        resource key 'Microsoft.KeyVault/vaults/keys@2023-07-01' = {
          parent: vault
          name: '{{KeyName}}'
          properties: {
            kty: 'RSA'
            keySize: 3072
            keyOps: [ 'wrapKey', 'unwrapKey' ]
          }
        }

        output {{KeyUriOutput}} string = key.properties.keyUri
        """;

    /// <summary>
    /// Published to Azure Container Apps, has the service encrypt its data protection keys with an RSA key,
    /// <c>data-protection</c>, in <paramref name="vault"/>: provisions the key, which may only wrap and unwrap, once per
    /// vault, so every service given the same vault shares it; gives the service's managed identity the Key Vault Crypto
    /// User role on the vault, beside any role it already has there; sets <c>DataProtection__Protection</c> to <c>AzureKeyVault</c>,
    /// <c>DataProtection__KeyVaultKeyId</c> to the key's URI, without a version, and
    /// <c>DataProtection__ManagedIdentityClientId</c> to the client ID of the user-assigned identity Aspire gives the
    /// service; and turns off the platform's own data protection for .NET, <c>autoConfigureDataProtection</c>, which Aspire
    /// turns on. Run here, as development needs no encryption, or published anywhere else, it changes nothing but adding
    /// the key to the published model.
    /// </summary>
    /// <remarks>
    /// <para>
    /// These are the settings <c>Meadowlark.Foundation.DataProtection.Azure</c>'s <c>AzureKeyVault</c> way reads through
    /// <c>SharedDataProtection.FromConfiguration</c>. The key is provisioned as a template resource named
    /// <c>&lt;vault&gt;-dp-key</c>. The service is published to Container Apps when it is bound to a Container Apps
    /// environment with <c>WithComputeEnvironment</c>, or when that environment is the app host's only compute environment.
    /// Published as a Container Apps job with <c>PublishAsAzureContainerAppJob</c>, such as the migration job
    /// <c>AddAzureServiceDatabase</c> adds, which stores the keys ahead of the services, it is given the same role and
    /// settings, and nothing is turned off, as a job has no <c>autoConfigureDataProtection</c>.
    /// </para>
    /// <para>
    /// Aspire gives a service that references a vault, such as through one of its secrets, the vault's default roles only
    /// while the service has no role assignment of its own on it, so the Crypto User assignment would take them away; the
    /// service keeps them. The migration job, given the vault <c>AddAzureServiceDatabase</c> makes, can still read the
    /// administrator's connection string; a service given the database with <c>WithServiceDatabase</c>, which has an empty
    /// assignment on that vault, gets Crypto User alone.
    /// </para>
    /// <para>
    /// Container Apps documents <c>autoConfigureDataProtection</c> only as configuring ASP.NET Core data protection for the
    /// app, not where it keeps the keys or whether it gives way to the app's own; the service configures its own, so the
    /// platform is told not to.
    /// </para>
    /// <para>
    /// Losing the key signs everyone out and leaves whatever the keys protected unreadable, so, published, the vault is
    /// given purge protection unless <paramref name="options"/> turns it off: a deleted vault and its keys can then be
    /// recovered for the vault's retention period, 90 days unless set otherwise, and no one can wipe them before. Azure
    /// never turns purge protection off once it is on, and a deleted vault keeps its name for the retention period, so a
    /// deployment torn down cannot reuse the name until then. A vault that already exists in Azure, rather than made by
    /// the deploy, is left as it is.
    /// </para>
    /// </remarks>
    /// <typeparam name="T">The service's resource type, such as a .NET project.</typeparam>
    /// <param name="service">The service, which reads its keys' protection with <c>SharedDataProtection.FromConfiguration</c>.</param>
    /// <param name="vault">The vault that holds the key.</param>
    /// <param name="options">Where the vault departs from the defaults; null keeps them all.</param>
    /// <returns><paramref name="service"/>, for chaining.</returns>
    /// <exception cref="InvalidOperationException">
    /// Published, <paramref name="vault"/> was given to this method before with purge protection the other way.
    /// </exception>
    public static IResourceBuilder<T> WithKeyVaultDataProtection<T>(
        this IResourceBuilder<T> service, IResourceBuilder<AzureKeyVaultResource> vault, KeyVaultDataProtectionOptions? options = null)
        where T : IResourceWithEnvironment
    {
        var builder = service.ApplicationBuilder;
        if (!builder.ExecutionContext.IsPublishMode)
        {
            return service;
        }

        options ??= new KeyVaultDataProtectionOptions();
        ProtectFromPurge(service.Resource, vault, options.PurgeProtection);
        var key = KeyOf(builder, vault);
        var resources = builder.Resources;

        // Decided as the app starts, once the service's environment is known, and before Aspire gives the service its
        // identity from the role assignments it finds then. A Container Apps customization on a service published
        // elsewhere would be misread, so it is added only for one that is.
        builder.Eventing.Subscribe<BeforeStartEvent>(async (started, cancellationToken) =>
        {
            if (PublishTarget.EnvironmentOf(service.Resource, started.Model.Resources) is not AzureContainerAppEnvironmentResource)
            {
                return;
            }

            await KeepDefaultRolesAsync(service.Resource, vault.Resource, builder.ExecutionContext, cancellationToken).ConfigureAwait(false);
            service.WithRoleAssignments(vault, KeyVaultBuiltInRole.KeyVaultCryptoUser);

            // A job has no platform data protection to turn off, and Aspire refuses a job that has a container app's
            // customization as well as its own.
            if (!IsJob(service.Resource))
            {
                service.WithAnnotation(new AzureContainerAppCustomizationAnnotation((_, app) => TurnOffPlatformDataProtection(app)));
            }
        });

        return service.WithEnvironment(context =>
        {
            if (PublishTarget.EnvironmentOf(service.Resource, resources) is not AzureContainerAppEnvironmentResource)
            {
                return;
            }

            context.EnvironmentVariables[ProtectionVariable] = ProtectionWay;
            context.EnvironmentVariables[KeyIdVariable] = key.GetOutput(KeyUriOutput);
            if (service.Resource.TryGetLastAnnotation<AppIdentityAnnotation>(out var identity))
            {
                context.EnvironmentVariables[ClientIdVariable] = identity.IdentityResource.ClientId;
            }
        });
    }

    // Aspire gives a service that references the vault, such as through one of its secrets, the vault's default roles,
    // but only while the service has no role assignment of its own on it; the Crypto User assignment would replace them.
    // So they are made the service's own first, found as Aspire finds them, from the service's direct dependencies. A
    // service that already has an assignment on the vault, even an empty one, has no defaults to lose.
    private static async Task KeepDefaultRolesAsync(
        IResource service, AzureKeyVaultResource vault, DistributedApplicationExecutionContext executionContext, CancellationToken cancellationToken)
    {
        if (service.Annotations.OfType<RoleAssignmentAnnotation>().Any(assignment => assignment.Target == vault)
            || !vault.TryGetLastAnnotation<DefaultRoleAssignmentsAnnotation>(out var defaults))
        {
            return;
        }

        var dependencies = await service.GetResourceDependenciesAsync(executionContext, ResourceDependencyDiscoveryMode.DirectOnly, cancellationToken)
            .ConfigureAwait(false);
        if (dependencies.Contains(vault))
        {
            service.Annotations.Add(new RoleAssignmentAnnotation(vault, defaults.Roles));
        }
    }

    // PublishAsAzureContainerAppJob, which AddAzureServiceDatabase calls for the migration job, marks a job with this.
    private static bool IsJob(IResource resource) => resource.Annotations.OfType<AzureContainerAppJobCustomizationAnnotation>().Any();

    // Aspire writes the setting as a property Azure.Provisioning has no member for, under this name.
    private static void TurnOffPlatformDataProtection(ContainerApp app)
    {
        var configuration = app.Configuration;
        var value = new BicepValue<bool>(false);
        ((IBicepValue)value).Self = new BicepValueReference(configuration, AutoConfigureProperty, ["runtime", "dotnet", "autoConfigureDataProtection"]);
        configuration.ProvisionableProperties[AutoConfigureProperty] = value;
    }

    // Purge protection belongs to the vault, which several services share, so each must ask for the same; the first
    // decides, and a later one that differs is refused rather than silently overruled.
    private static void ProtectFromPurge(IResource service, IResourceBuilder<AzureKeyVaultResource> vault, bool purgeProtection)
    {
        if (vault.Resource.Annotations.OfType<PurgeProtectionAnnotation>().SingleOrDefault() is { } decided)
        {
            if (decided.On != purgeProtection)
            {
                throw new InvalidOperationException(
                    $"'{service.Name}' asks for purge protection {OnOrOff(purgeProtection)} on the vault '{vault.Resource.Name}', which '{decided.Service}' "
                    + $"asked for {OnOrOff(decided.On)}; expected every service given the vault to ask for the same.");
            }

            return;
        }

        vault.WithAnnotation(new PurgeProtectionAnnotation(service.Name, purgeProtection));
        if (!purgeProtection)
        {
            return;
        }

        // Azure refuses enablePurgeProtection false, even on a vault that never had it, so turned off it is left unset.
        vault.ConfigureInfrastructure(infrastructure =>
        {
            foreach (var keyVault in infrastructure.GetProvisionableResources().OfType<KeyVaultService>().Where(keyVault => !keyVault.IsExistingResource))
            {
                keyVault.Properties.EnablePurgeProtection = true;
            }
        });
    }

    private static string OnOrOff(bool on) => on ? "on" : "off";

    private static IResourceBuilder<AzureBicepResource> KeyOf(IDistributedApplicationBuilder builder, IResourceBuilder<AzureKeyVaultResource> vault)
    {
        var name = $"{vault.Resource.Name}-dp-key";
        if (builder.Resources.OfType<AzureBicepResource>().SingleOrDefault(resource => resource.Name == name) is { } existing)
        {
            return builder.CreateResourceBuilder(existing);
        }

        return builder.AddBicepTemplateString(name, KeyBicep).WithParameter("vaultName", vault.Resource.NameOutputReference);
    }

    private sealed record PurgeProtectionAnnotation(string Service, bool On) : IResourceAnnotation;
}
