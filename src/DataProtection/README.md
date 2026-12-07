# Meadowlark.Foundation.DataProtection

ASP.NET data protection keys that one process stores and every other process only reads. Whoever can add a key to the
store can add one they know, which ASP.NET accepts even when it encrypts its own, and forge sessions or read what it
protects; encrypting the keys does not stop it, as a key encrypted with a certificate carries the certificate. So the
processes that protect and read values make no keys, and only one process, such as a migration job, stores them. The
store itself comes from another package: `Meadowlark.Foundation.Persistence.Postgres` keeps them in a table, which only
its migration job may write.

- **Reading the keys.** `builder.AddSharedDataProtection(protection, keys)` reads the keys from the `IXmlRepository`
  `keys` gives, and makes none. Give the store only read access to these processes. A process with no key that has
  not expired cannot protect anything new, though it still reads what older keys protected.
- **Storing the keys.** `builder.AddDataProtectionKeyStock(protection, keys)` registers `IDataProtectionKeyStock`;
  whatever runs it, such as the Postgres migration job, stores enough keys for a year ahead, each taking over two days
  before the one before it expires, so the keys go on rotating between runs. Run it at least once a year. A revoked or
  expired ring gets a new key that starts at once. The process does not read the keys as it starts, as ASP.NET would,
  since the store may not be ready yet.
- **One application name.** `SharedDataProtection.ApplicationName` is the name values are protected under. Processes
  that read each other's values, such as an API and a worker that both read stored tokens, set the same one; unset, it
  is the host's application name, which differs between host projects.
- **Encryption.** `SharedDataProtection.Protect` encrypts each key before it is stored and decrypts it when read, such
  as `protection => protection.ProtectKeysWithAzureKeyVault(keyId, credential)` or `ProtectKeysWithCertificate(...)`.
  Give the reading processes and the storing one the same. Unset, the keys are stored unencrypted, so whoever can read
  the store can forge what they protect or read it.
- **From configuration.** `SharedDataProtection.FromConfiguration(builder, ways)` reads both from the `DataProtection`
  section, so every process given the same settings shares the keys. `Protection` names how the keys are encrypted:
  `Certificate` is built in, reading the PFX file `CertificatePath` with the password `CertificatePassword`, if it has
  one; `ways` adds others by name, each a `KeyProtectionWay` listing the settings it needs, such as
  `["AzureKeyVault"] = new() { RequiredSettings = ["KeyId"], Protect = (protection, section) => ... }`, so this package
  takes no Azure dependency. Outside development, an unset `Protection` throws, listing the known ways, so a
  deployment refuses to start rather than store the keys unencrypted; in development, unset leaves them unencrypted.
  An unknown way, or a setting the way needs left unset, throws naming it. These are checked when data protection is
  registered with the result, as the host is built, not by `FromConfiguration` itself, so a host that keeps its keys
  in memory and registers none, such as the build that writes an API's OpenAPI document, needs no settings.
  `ApplicationName`, if set, is the
  application name; one set in code, with `with { ApplicationName = ... }`, wins.
- **Moving the keys.** `builder.AddDataProtectionKeyStock(protection, keys, importFrom)` first copies into `keys` every
  key and revocation of `importFrom`, the store the keys were kept in before, such as ASP.NET's Redis store, that it
  does not hold yet. They are copied as they are, encrypted or not, so values the old keys protected, such as tokens
  kept in a database, stay readable. Running it again copies nothing new; drop it once every process reads the new
  store.
- **Revoking.** A revoked key no longer reads what it protected. That is what a leak calls for with cookies, which a
  person gets again by signing in; values kept for later, such as stored tokens, become unreadable. Revoke from the
  process that stores the keys, then run the stock, which starts a new key at once; until it runs, no process can
  protect anything.
