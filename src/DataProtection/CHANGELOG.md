# Meadowlark.Foundation.DataProtection changelog

Each entry starts with **Added**, **Changed**, **Fixed**, **Removed** or **Upgrading**; an **Upgrading** entry says
what a consumer changes to take the version. Changes waiting for a release are under **Unreleased**.

## Unreleased

- **Changed** `SharedDataProtection.FromConfiguration` reads, checks and acts on the `Protection` settings only when the
  key ring is first read or written, such as when ASP.NET reads it as the host starts, when a value is first protected,
  or when the migration job stores keys, and loads the certificate or key then; never while the host is built, as
  data protection is registered, nor when `IDataProtectionProvider` is made or options are checked on start. So any
  host builds and passes its start checks without them, such as `ProjectHost` in a test or the build that writes an
  API's OpenAPI document, and settings added to the configuration after the call are the ones used. A deployment whose
  settings are unusable still fails, naming the setting, when it first uses the keys.
- **Changed** Every known way is registered, whichever `Protection` names, so keys one way encrypted stay readable after
  a deployment moves to another, while the settings that way decrypts with, such as `CertificatePath`, stay set.
- **Changed** The `Certificate` way names `CertificatePath` when its file cannot be read as a PFX file with
  `CertificatePassword`, or its certificate has no private key.
- **Removed** `KeyProtectionWay.Protect`, which ran as data protection was registered, once the settings were checked.
- **Added** `KeyProtectionWay.Register`, which runs as data protection is registered, for every way given, before any
  setting is checked, given the live `DataProtection` section. It registers factories that read the section when first
  resolved; what it registers to configure `KeyManagementOptions`, which sets the encryptor of new keys, runs only when
  `Protection` names the way, after its `RequiredSettings` are checked.
- **Upgrading** A `KeyProtectionWay` sets `Register` instead of `Protect`, and reads its settings only inside the
  factories it registers, such as `ProtectKeysWithAzureKeyVault(services => keyId(section), services =>
  credential(section))` instead of `ProtectKeysWithAzureKeyVault(keyId(section), credential(section))`. For Azure Key
  Vault, take `AzureKeyVaultProtection.Way` from `Meadowlark.Foundation.DataProtection.Azure` instead, whose key setting
  is `KeyVaultKeyId`. A test that expected the host's build to throw for unusable settings now expects the first use of
  the keys to.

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
