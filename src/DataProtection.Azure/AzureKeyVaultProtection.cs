using Azure.Identity;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;

namespace Meadowlark.Foundation.DataProtection.Azure;

/// <summary>
/// The <c>AzureKeyVault</c> way of encrypting the data protection keys: each key is wrapped with an RSA key in Azure Key
/// Vault, which never leaves the vault, reached with the process's Azure identity. Give it to
/// <see cref="SharedDataProtection.FromConfiguration"/> under <see cref="Name"/>, and set
/// <c>DataProtection__Protection=AzureKeyVault</c> and <c>DataProtection__KeyVaultKeyId</c> in each process that shares
/// the keys.
/// </summary>
/// <remarks>Static because it holds only the way and its name, which are the same for every service.</remarks>
public static class AzureKeyVaultProtection
{
    /// <summary>The name <c>DataProtection:Protection</c> gives this way.</summary>
    public const string Name = "AzureKeyVault";

    internal const string KeyVaultKeyIdKey = "KeyVaultKeyId";
    internal const string ManagedIdentityClientIdKey = "ManagedIdentityClientId";

    /// <summary>
    /// Reads two settings of the <c>DataProtection</c> section, when the keys are first used: <c>KeyVaultKeyId</c>, the
    /// https URI of the Key Vault key, such as <c>https://&lt;vault&gt;.vault.azure.net/keys/data-protection</c>,
    /// required; and <c>ManagedIdentityClientId</c>, the client ID of a user-assigned managed identity to reach the vault
    /// as. Unset, the process signs in as <c>DefaultAzureCredential</c> does by default, which takes
    /// <c>AZURE_CLIENT_ID</c> if it is set, as Aspire sets it to each container's own identity in Azure Container Apps.
    /// </summary>
    /// <remarks>
    /// The process that stores the keys needs to wrap with the key, and every process that reads them to unwrap with it,
    /// such as through the Key Vault Crypto Service Encryption User role. A <c>KeyVaultKeyId</c> that is not an absolute
    /// https URI fails the first use of the keys, naming it.
    /// </remarks>
    public static KeyProtectionWay Way { get; } = new()
    {
        RequiredSettings = [KeyVaultKeyIdKey],
        Register = (protection, section) => protection.ProtectKeysWithAzureKeyVault(_ => KeyId(section), _ => Credential(section)),
    };

    internal static Uri KeyId(IConfigurationSection section)
    {
        var value = section[KeyVaultKeyIdKey];
        return Uri.TryCreate(value, UriKind.Absolute, out var keyId) && keyId.Scheme == Uri.UriSchemeHttps
            ? keyId
            : throw new InvalidOperationException(
                $"{section.Path}:{KeyVaultKeyIdKey} is {value}, which is not the https URI of a Key Vault key, such as https://<vault>.vault.azure.net/keys/<name>.");
    }

    internal static DefaultAzureCredentialOptions CredentialOptions(IConfigurationSection section)
    {
        var options = new DefaultAzureCredentialOptions();

        // Left alone, the option holds AZURE_CLIENT_ID, which setting it to nothing would throw away.
        if (section[ManagedIdentityClientIdKey] is { Length: > 0 } clientId)
        {
            options.ManagedIdentityClientId = clientId;
        }

        return options;
    }

    private static DefaultAzureCredential Credential(IConfigurationSection section) => new DefaultAzureCredential(CredentialOptions(section));
}
