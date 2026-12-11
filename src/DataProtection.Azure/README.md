# Meadowlark.Foundation.DataProtection.Azure

The `AzureKeyVault` way of encrypting the data protection keys that `Meadowlark.Foundation.DataProtection` shares: each
key is wrapped with an RSA key in Azure Key Vault, which never leaves the vault, reached with the process's Azure
identity. It is a package of its own so a service that encrypts its keys another way does not take the Azure SDK.

Read the settings with `AzureKeyVaultProtection.FromConfiguration`, in every process that shares the keys, such as the
API and the migration job that stores them. It reads them as `SharedDataProtection.FromConfiguration` does, with this
way known beside the built-in `Certificate`, and a name given in code wins over `DataProtection:ApplicationName`:

```csharp
var protection = AzureKeyVaultProtection.FromConfiguration(builder, applicationName: "Meadowlark.Orders");
```

A process that knows other ways too gives `AzureKeyVaultProtection.Way` to `SharedDataProtection.FromConfiguration`
under `AzureKeyVaultProtection.Name`, beside them.

Then set, in each of those processes:

- `DataProtection__Protection=AzureKeyVault`;
- `DataProtection__KeyVaultKeyId`: the https URI of the key, such as
  `https://<vault>.vault.azure.net/keys/data-protection`, required. Make it once, with
  `az keyvault key create --vault-name <vault> --name data-protection --kty RSA --size 3072`;
- `DataProtection__ManagedIdentityClientId`, optional: the client ID of a user-assigned managed identity to reach the
  vault as. Unset, the process signs in as `DefaultAzureCredential` does by default, which takes `AZURE_CLIENT_ID` when
  it is set, as Aspire sets it to each container's own identity in Azure Container Apps, and otherwise tries Azure's
  other sources in turn, such as the Azure CLI's sign-in on a developer's machine.

The identity of the process that stores the keys must be allowed to wrap with the key, and those of the processes that
read them to unwrap with it, such as through the Key Vault Crypto Service Encryption User role.

As with every way, the settings are read and checked only when the keys are first used, not while the host is built, so
a test that builds the host, or the build that writes an API's OpenAPI document, needs neither the settings nor a
vault. An unset `KeyVaultKeyId`, or one that is not an https URI, fails that first use, naming it. Keys encrypted
before, such as with a certificate, stay readable while the settings that decrypt them stay set.
