using Azure.Identity;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace Meadowlark.Foundation.DataProtection.Azure;

// Static because it holds only the way and its name, which are the same for every service.

/// <summary>
/// Provides the <c>AzureKeyVault</c> way of encrypting the data protection keys, which wraps each key with an RSA key in
/// Azure Key Vault using the process's Azure identity.
/// </summary>
/// <remarks>
/// Read the settings with <see cref="FromConfiguration"/>, and set <c>DataProtection__Protection=AzureKeyVault</c> and
/// <c>DataProtection__KeyVaultKeyId</c> in each process that shares the keys.
/// </remarks>
public static class AzureKeyVaultProtection
{
    /// <summary>Represents the name of this way in <c>DataProtection:Protection</c>.</summary>
    public const string Name = "AzureKeyVault";

    internal const string KeyVaultKeyIdKey = "KeyVaultKeyId";
    internal const string ManagedIdentityClientIdKey = "ManagedIdentityClientId";

    /// <summary>
    /// Gets the <c>AzureKeyVault</c> way, which reads <c>KeyVaultKeyId</c> and <c>ManagedIdentityClientId</c> from the
    /// <c>DataProtection</c> section when the keys are first used.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <c>KeyVaultKeyId</c> is required. It is the https URI of an RSA key in Key Vault, such as
    /// <c>https://&lt;vault&gt;.vault.azure.net/keys/data-protection</c>. Create the key once, such as with
    /// <c>az keyvault key create --vault-name &lt;vault&gt; --name data-protection --kty RSA --size 3072</c>. If the
    /// value is unset or is not an absolute https URI, the first use of the data protection keys throws, naming the
    /// setting.
    /// </para>
    /// <para>
    /// <c>ManagedIdentityClientId</c> is the optional client ID of a user-assigned managed identity. If it is not set,
    /// the process signs in as <c>DefaultAzureCredential</c> does by default: with <c>AZURE_CLIENT_ID</c> if it is set,
    /// and otherwise with Azure's other sources in turn, such as the Azure CLI sign-in on a developer's machine. Aspire
    /// sets <c>AZURE_CLIENT_ID</c> for each container in Azure Container Apps.
    /// </para>
    /// <para>
    /// The process that stores the data protection keys needs permission to wrap and unwrap with the Key Vault key, and
    /// every process that reads them needs permission to unwrap with it, such as through the Key Vault Crypto Service
    /// Encryption User role.
    /// </para>
    /// <para>
    /// To support other ways as well, pass this way under <see cref="Name"/>, with the others, to
    /// <see cref="SharedDataProtection.FromConfiguration"/>.
    /// </para>
    /// </remarks>
    public static KeyProtectionWay Way { get; } = new()
    {
        RequiredSettings = [KeyVaultKeyIdKey],
        Register = (protection, section) => protection.ProtectKeysWithAzureKeyVault(_ => KeyId(section), _ => Credential(section)),
    };

    /// <summary>
    /// Creates a <see cref="SharedDataProtection"/> from the <c>DataProtection</c> section, as
    /// <see cref="SharedDataProtection.FromConfiguration"/> does, with this way in addition to the built-in
    /// <c>Certificate</c>.
    /// </summary>
    /// <param name="builder">The host builder whose configuration holds the <c>DataProtection</c> section.</param>
    /// <param name="applicationName">
    /// The application name under which values are protected, which takes precedence over
    /// <c>DataProtection:ApplicationName</c>; or <see langword="null"/> to use the setting or the host's default.
    /// </param>
    /// <returns>The data protection settings to pass to <c>AddSharedDataProtection</c> or a store's registration.</returns>
    /// <remarks>Call this method with the same arguments in every process that shares the keys.</remarks>
    public static SharedDataProtection FromConfiguration(IHostApplicationBuilder builder, string? applicationName = null)
    {
        var protection = SharedDataProtection.FromConfiguration(builder, new Dictionary<string, KeyProtectionWay> { [Name] = Way });
        return applicationName is null ? protection : protection with { ApplicationName = applicationName };
    }

    internal static Uri KeyId(IConfigurationSection section)
    {
        var value = section[KeyVaultKeyIdKey];
        return Uri.TryCreate(value, UriKind.Absolute, out var keyId) && keyId.Scheme == Uri.UriSchemeHttps
            ? keyId
            : throw new InvalidOperationException(
                $"{section.Path}:{KeyVaultKeyIdKey} is '{value}', which is not the https URI of a Key Vault key, such as https://<vault>.vault.azure.net/keys/<name>.");
    }

    internal static DefaultAzureCredentialOptions CredentialOptions(IConfigurationSection section)
    {
        var options = new DefaultAzureCredentialOptions();

        // The option defaults to AZURE_CLIENT_ID, which an empty value would discard.
        if (section[ManagedIdentityClientIdKey] is { Length: > 0 } clientId)
        {
            options.ManagedIdentityClientId = clientId;
        }

        return options;
    }

    private static DefaultAzureCredential Credential(IConfigurationSection section) => new DefaultAzureCredential(CredentialOptions(section));
}
