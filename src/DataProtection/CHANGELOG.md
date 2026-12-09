# Meadowlark.Foundation.DataProtection changelog

Each entry starts with **Added**, **Changed**, **Fixed**, **Removed** or **Upgrading**; an **Upgrading** entry says
what a consumer changes to take the version. Changes waiting for a release are under **Unreleased**.

## Unreleased

## 0.2.0 (2026-12-09)

- **Changed** `SharedDataProtection.FromConfiguration` reads, checks and acts on the `Protection` settings, and loads
  the certificate or key, only when the host is started or the key ring is first read or written; never while the
  host is built, as data protection is registered, nor when `IDataProtectionProvider` is made or options are checked
  on start. So a host that is only built, such as with `ProjectHost` in a test, needs none of them, and settings added
  to the configuration after the call are the ones used. A deployment whose settings are unusable still fails to
  start, naming the setting, through a hosted service, since ASP.NET's own read of the key ring as the host starts
  only logs a failure.
- **Changed** A certificate or key that could not be loaded is loaded again on the next use, so a secret mounted a
  moment late does not fail the process until it restarts.
- **Changed** Every known way is registered, whichever `Protection` names, so keys one way encrypted stay readable after
  a deployment moves to another, while the settings that way decrypts with, such as `CertificatePath`, stay set.
- **Changed** The `Certificate` way names `CertificatePath` when its file cannot be read as a PFX file with
  `CertificatePassword`, or its certificate has no private key.
- **Added** `DataProtection:PreviousCertificates`, each a `Path` and a `Password`, such as
  `DataProtection__PreviousCertificates__0__Path`: certificates kept after `CertificatePath` is rotated, only to decrypt
  the keys they encrypted. Keep one until every key it encrypted has expired, a year at most.
- **Removed** `KeyProtectionWay.Protect`, which ran as data protection was registered, once the settings were checked.
- **Added** `KeyProtectionWay.Register`, which runs as data protection is registered, for every way given, before any
  setting is checked, given the live `DataProtection` section. It registers factories that read the section when first
  resolved; what it registers to configure `KeyManagementOptions`, which sets the encryptor of new keys, runs only when
  `Protection` names the way, after its `RequiredSettings` are checked.
- **Upgrading** A `KeyProtectionWay` sets `Register` instead of `Protect`, and reads its settings only inside the
  factories it registers, such as `ProtectKeysWithAzureKeyVault(services => keyId(section), services =>
  credential(section))` instead of `ProtectKeysWithAzureKeyVault(keyId(section), credential(section))`. For Azure Key
  Vault, take `AzureKeyVaultProtection.Way` from `Meadowlark.Foundation.DataProtection.Azure` instead, whose key setting
  is `KeyVaultKeyId`. A test that expected the host's build to throw for unusable settings now expects its start, or the
  first use of the keys, to. A process that starts its host with no key material, such as a build that writes an API's
  OpenAPI document by starting it, does not register data protection from configuration there, as
  `Meadowlark.Foundation.Persistence.Postgres` does not.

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
