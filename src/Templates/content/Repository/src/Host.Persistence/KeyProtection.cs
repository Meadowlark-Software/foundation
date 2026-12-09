using Meadowlark.Foundation.DataProtection;
using Meadowlark.Foundation.DataProtection.Azure;

namespace Meadowlark.Starling.Host.Persistence;

// The ways of encrypting the data protection keys that DataProtection:Protection may name besides Certificate, which
// Meadowlark.Foundation.DataProtection builds in, with the rule that outside development the keys are encrypted. To
// protect them another way, add an entry that says which settings of the DataProtection section it needs.
internal static class KeyProtection
{
    // DataProtection:KeyVaultKeyId names an RSA key in Azure Key Vault, such as https://<vault>.vault.azure.net/keys/<name>,
    // which the API's identity may unwrap with, and the migration job's wrap with; DataProtection:ManagedIdentityClientId,
    // if set, the identity to reach it as.
    public static readonly IReadOnlyDictionary<string, KeyProtectionWay> Ways = new Dictionary<string, KeyProtectionWay>
    {
        [AzureKeyVaultProtection.Name] = AzureKeyVaultProtection.Way,
    };
}
