# Meadowlark.Foundation.DataProtection.Azure changelog

Each entry starts with **Added**, **Changed**, **Fixed**, **Removed** or **Upgrading**; an **Upgrading** entry says
what a consumer changes to take the version. Changes waiting for a release are under **Unreleased**.

## Unreleased

## 0.1.0 (2026-12-09)

- **Added** `AzureKeyVaultProtection.Way`, a `KeyProtectionWay` for `Meadowlark.Foundation.DataProtection` 0.2.0 that
  `DataProtection:Protection` names as `AzureKeyVault`, `AzureKeyVaultProtection.Name`: it wraps each data protection
  key with the Azure Key Vault key `DataProtection:KeyVaultKeyId` names, reached as the managed identity
  `DataProtection:ManagedIdentityClientId` names, or, unset, as `DefaultAzureCredential` does by default. Both are read
  when the keys are first used.
