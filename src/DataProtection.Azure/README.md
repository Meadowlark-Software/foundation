# Meadowlark.Foundation.DataProtection.Azure

The `AzureKeyVault` way of encrypting the data protection keys that `Meadowlark.Foundation.DataProtection` shares, which
wraps each key with an RSA key in Azure Key Vault using the process's Azure identity.

```csharp
var protection = AzureKeyVaultProtection.FromConfiguration(builder, applicationName: "Meadowlark.Orders");
builder.AddPostgresDataProtection<OrdersContext>(protection);
```

Call `AzureKeyVaultProtection.FromConfiguration` with the same arguments in every process that shares the keys, such as
the API and the migration job that stores them. A process that knows other ways too passes `AzureKeyVaultProtection.Way`
to `SharedDataProtection.FromConfiguration` under `AzureKeyVaultProtection.Name`.

## Settings

`AzureKeyVaultProtection.Way` documents the settings it reads from the `DataProtection` section, and the rights each
process's identity needs on the key.

```shell
az keyvault key create --vault-name <vault> --name data-protection --kty RSA --size 3072

DataProtection__Protection=AzureKeyVault
DataProtection__KeyVaultKeyId=https://<vault>.vault.azure.net/keys/data-protection
```
