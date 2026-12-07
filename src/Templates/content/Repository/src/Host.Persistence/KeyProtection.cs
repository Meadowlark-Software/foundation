using Azure.Identity;
using Meadowlark.Foundation.DataProtection;
using Microsoft.AspNetCore.DataProtection;

namespace Meadowlark.Starling.Host.Persistence;

// The ways of encrypting the data protection keys that DataProtection:Protection may name besides Certificate, which
// Meadowlark.Foundation.DataProtection builds in, with the rule that outside development the keys are encrypted. To
// protect them another way, add an entry that says which settings of the DataProtection section it needs.
internal static class KeyProtection
{
    private const string KeyId = "KeyId";

    public static readonly IReadOnlyDictionary<string, KeyProtectionWay> Ways = new Dictionary<string, KeyProtectionWay>
    {
        // DataProtection:KeyId names an RSA key in Azure Key Vault, such as https://<vault>.vault.azure.net/keys/<name>,
        // which the API's identity may unwrap with, and the migration job's wrap with.
        ["AzureKeyVault"] = new()
        {
            RequiredSettings = [KeyId],
            Protect = (protection, section) => protection.ProtectKeysWithAzureKeyVault(
                // Set: FromConfiguration checks every required setting before it calls Protect.
                new Uri(section[KeyId]!), new DefaultAzureCredential()),
        },
    };
}
