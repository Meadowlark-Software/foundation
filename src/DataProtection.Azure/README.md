# Meadowlark.Foundation.DataProtection.Azure

The `AzureKeyVault` way of encrypting the data protection keys that `Meadowlark.Foundation.DataProtection` shares: each
key is wrapped with an RSA key in Azure Key Vault, which never leaves the vault, using the process's Azure identity. It
is a separate package so a service that encrypts its keys another way does not depend on the Azure SDK.

Read the settings with `AzureKeyVaultProtection.FromConfiguration` in every process that shares the keys, such as the
API and the migration job that stores them. It reads them as `SharedDataProtection.FromConfiguration` does, with this
way known besides the built-in `Certificate`. An application name given in code takes precedence over
`DataProtection:ApplicationName`:

```csharp
var protection = AzureKeyVaultProtection.FromConfiguration(builder, applicationName: "Meadowlark.Orders");
```

A process that knows other ways too passes `AzureKeyVaultProtection.Way` to `SharedDataProtection.FromConfiguration`
under `AzureKeyVaultProtection.Name`, with the others.

## Settings

Set these in each process that shares the keys:

- `DataProtection__Protection=AzureKeyVault`.
- `DataProtection__KeyVaultKeyId`, required: the https URI of the key, such as
  `https://<vault>.vault.azure.net/keys/data-protection`. Create it once:
  `az keyvault key create --vault-name <vault> --name data-protection --kty RSA --size 3072`.
- `DataProtection__ManagedIdentityClientId`, optional: the client ID of a user-assigned managed identity to access the
  vault with. If it is not set, the process signs in as `DefaultAzureCredential` does by default: with `AZURE_CLIENT_ID`
  if set, as Aspire sets it for each container in Azure Container Apps, and otherwise with Azure's other sources in
  turn, such as the Azure CLI sign-in on a developer's machine.

The identity of the process that stores the keys must be allowed to wrap with the key, and the identities of the
processes that read them to unwrap with it, such as through the Key Vault Crypto Service Encryption User role.

As with every way, the settings are read and validated only when the keys are first used, not while the host is built,
so a test that builds the host, or the build that writes an API's OpenAPI document, needs neither the settings nor a
vault. A `KeyVaultKeyId` that is unset or not an https URI fails that first use, naming the setting. Keys encrypted
another way before, such as with a certificate, stay readable while the settings that decrypt them stay set.
