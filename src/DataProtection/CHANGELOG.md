# Meadowlark.Foundation.DataProtection changelog

Each entry starts with **Added**, **Changed**, **Fixed**, **Removed** or **Upgrading**; an **Upgrading** entry says
what a consumer changes to take the version. Changes waiting for a release are under **Unreleased**.

## Unreleased

## 0.1.0 (2026-12-07)

- **Added** `AddSharedDataProtection`, for the processes that read the data protection keys and make none, and
  `AddDataProtectionKeyStock` with `IDataProtectionKeyStock`, for the one that stores them a year ahead and copies them
  once from the store they were kept in before. `SharedDataProtection` names the application and how the keys are
  encrypted. The store comes from another package, such as `Meadowlark.Foundation.Persistence.Postgres`.
- **Added** `SharedDataProtection.FromConfiguration(builder, ways)`, which reads the `DataProtection` section:
  `Protection` names how the keys are encrypted, `Certificate`, built in, from the PFX file `CertificatePath` with the
  password `CertificatePassword`, or a `KeyProtectionWay` the caller gives by name, such as `AzureKeyVault`, and
  `ApplicationName`, if set, the application name. Outside development an unset `Protection` refuses to start, as does
  an unknown one or a missing setting the way needs, each naming the setting, so no deployment stores the keys
  unencrypted; they are checked as data protection is registered with the result.
