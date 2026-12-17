using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Azure;
using Aspire.Hosting.Azure.AppContainers;
using Azure.Provisioning;
using Azure.Provisioning.AppContainers;
using Azure.Provisioning.KeyVault;
using Azure.Provisioning.Primitives;

namespace Meadowlark.Foundation.AppHost.Azure;

// Static because extension methods must be.

/// <summary>Provides extension methods that encrypt a service's data protection keys with an Azure Key Vault key.</summary>
public static class KeyVaultDataProtectionBuilderExtensions
{
    // The names Meadowlark.Foundation.DataProtection reads from its section, and its Azure package's way.
    internal const string ProtectionVariable = "DataProtection__Protection";
    internal const string ProtectionWay = "AzureKeyVault";
    internal const string KeyIdVariable = "DataProtection__KeyVaultKeyId";
    internal const string ClientIdVariable = "DataProtection__ManagedIdentityClientId";

    /// <summary>The name of the key in the vault.</summary>
    internal const string KeyName = "data-protection";

    internal const string KeyUriOutput = "keyUri";

    internal const string AutoConfigureProperty = "AutoConfigureDataProtection";

    /// <summary>
    /// The Bicep template that provisions the key in the caller's vault, because Azure.Provisioning has no type for a key.
    /// Redeploying it leaves the key unchanged; the services name it without a version.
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
    /// Configures the service, when it is published to Azure Container Apps, to encrypt its data protection keys with the
    /// RSA key <c>data-protection</c> in <paramref name="vault"/>. Otherwise, only adds the key to the published model.
    /// </summary>
    /// <typeparam name="T">The service's resource type, such as a .NET project.</typeparam>
    /// <param name="service">The service, which reads its keys' protection with <c>SharedDataProtection.FromConfiguration</c>.</param>
    /// <param name="vault">The vault that holds the key.</param>
    /// <param name="options">The options that override the defaults, or <see langword="null"/> to use the defaults.</param>
    /// <returns>The resource builder, for chaining.</returns>
    /// <exception cref="InvalidOperationException">
    /// The app host is publishing and <paramref name="vault"/> was passed to this method before with the opposite
    /// <see cref="KeyVaultDataProtectionOptions.PurgeProtection"/>.
    /// </exception>
    /// <remarks>
    /// <para>
    /// Provisions the key, which can only wrap and unwrap, once per vault, so every service given the same vault shares it.
    /// Gives the service's managed identity the Key Vault Crypto User role on the vault, in addition to any role it already
    /// has there. Sets <c>DataProtection__Protection</c> to <c>AzureKeyVault</c>, <c>DataProtection__KeyVaultKeyId</c> to
    /// the key's URI without a version, and <c>DataProtection__ManagedIdentityClientId</c> to the client ID of the
    /// service's user-assigned identity. Turns off the platform's <c>autoConfigureDataProtection</c>, which Aspire turns on,
    /// because the service configures its own data protection.
    /// </para>
    /// <para>
    /// A Container Apps job published with <c>PublishAsAzureContainerAppJob</c>, such as the migration job that
    /// <c>AddAzureServiceDatabase</c> adds, gets the same role and settings. A service given the database with
    /// <c>WithServiceDatabase</c> gets only Crypto User on that database's vault; the migration job can still read the
    /// administrator's connection string. The vault can be one the service already uses, such as the database's; a
    /// separate vault keeps the services' rights on the two apart, and its purge protection apart from the database's.
    /// </para>
    /// <para>
    /// Losing the key signs everyone out and leaves the protected data unreadable, so the vault gets purge protection
    /// unless <paramref name="options"/> turns it off. Azure never turns purge protection off, and a deleted vault keeps its
    /// name for its retention period, 90 days by default. A vault that already exists in Azure is left unchanged.
    /// </para>
    /// <para>
    /// A service is published to Container Apps when it is bound to a Container Apps environment with
    /// <c>WithComputeEnvironment</c>, or when that environment is the app host's only compute environment.
    /// </para>
    /// </remarks>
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
