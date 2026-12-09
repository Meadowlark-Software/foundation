using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Azure;
using Azure.Provisioning.KeyVault;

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
    /// Published, has the service encrypt its data protection keys with an RSA key, <c>data-protection</c>, in
    /// <paramref name="vault"/>: provisions the key, which may only wrap and unwrap, once per vault, so every service given
    /// the same vault shares it; gives the service's managed identity the Key Vault Crypto User role on the vault; and
    /// sets <c>DataProtection__Protection</c> to <c>AzureKeyVault</c>, <c>DataProtection__KeyVaultKeyId</c> to the key's
    /// URI, without a version, and <c>DataProtection__ManagedIdentityClientId</c> to the client ID of the user-assigned
    /// identity Aspire gives the service. Run here, it changes nothing, as development needs no encryption.
    /// </summary>
    /// <remarks>
    /// <para>
    /// These are the settings <c>Meadowlark.Foundation.DataProtection.Azure</c>'s <c>AzureKeyVault</c> way reads through
    /// <c>SharedDataProtection.FromConfiguration</c>. The key is provisioned as a template resource named
    /// <c>&lt;vault&gt;-dp-key</c>.
    /// </para>
    /// <para>
    /// Losing the key signs everyone out and leaves whatever the keys protected unreadable. Turn on the vault's purge
    /// protection, with <c>ConfigureInfrastructure</c>, so a deleted vault can be recovered for its retention days and not
    /// wiped before; it cannot be turned off again.
    /// </para>
    /// </remarks>
    /// <typeparam name="T">The service's resource type, such as a .NET project.</typeparam>
    /// <param name="service">The service, which reads its keys' protection with <c>SharedDataProtection.FromConfiguration</c>.</param>
    /// <param name="vault">The vault that holds the key.</param>
    /// <returns><paramref name="service"/>, for chaining.</returns>
    public static IResourceBuilder<T> WithKeyVaultDataProtection<T>(this IResourceBuilder<T> service, IResourceBuilder<AzureKeyVaultResource> vault)
        where T : IResourceWithEnvironment
    {
        var builder = service.ApplicationBuilder;
        if (!builder.ExecutionContext.IsPublishMode)
        {
            return service;
        }

        var key = KeyOf(builder, vault);

        // Aspire gives the service its identity as the app starts, once it sees the role assignment, so the identity is
        // read as the environment is.
        return service
            .WithRoleAssignments(vault, KeyVaultBuiltInRole.KeyVaultCryptoUser)
            .WithEnvironment(ProtectionVariable, ProtectionWay)
            .WithEnvironment(KeyIdVariable, key.GetOutput(KeyUriOutput))
            .WithEnvironment(context =>
            {
                if (service.Resource.TryGetLastAnnotation<AppIdentityAnnotation>(out var identity))
                {
                    context.EnvironmentVariables[ClientIdVariable] = identity.IdentityResource.ClientId;
                }
            });
    }

    private static IResourceBuilder<AzureBicepResource> KeyOf(IDistributedApplicationBuilder builder, IResourceBuilder<AzureKeyVaultResource> vault)
    {
        var name = $"{vault.Resource.Name}-dp-key";
        if (builder.Resources.OfType<AzureBicepResource>().SingleOrDefault(resource => resource.Name == name) is { } existing)
        {
            return builder.CreateResourceBuilder(existing);
        }

        return builder.AddBicepTemplateString(name, KeyBicep).WithParameter("vaultName", vault.Resource.NameOutputReference);
    }
}
