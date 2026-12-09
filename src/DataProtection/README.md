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
  the store can forge what they protect or read it. Set in code, it runs as the host is built; most services read it
  from configuration instead.
- **From configuration.** `SharedDataProtection.FromConfiguration(builder, ways)` reads both from the `DataProtection`
  section, so every process given the same settings shares the keys. `Protection` names how the keys are encrypted:
  `Certificate` is built in, reading the PFX file `CertificatePath` with the password `CertificatePassword`, if it has
  one; `ways` adds others by name, such as `AzureKeyVault` from `Meadowlark.Foundation.DataProtection.Azure`, so this
  package takes no Azure dependency. Outside development, an unset `Protection` fails, listing the known ways, so a
  deployment cannot store or read the keys unencrypted; in development, unset leaves them unencrypted. An unknown way,
  a setting the way needs left unset, or a certificate that cannot be loaded fails naming it. `ApplicationName`, if
  set, is the application name; one set in code, with `with { ApplicationName = ... }`, wins.
- **Only when the keys are used.** The `Protection` settings are read and checked, and the certificate or key loaded,
  only when the key ring is first read or written: when ASP.NET reads it as the host starts, when a value is first
  protected, or when the stock stores keys. Building the host, making `IDataProtectionProvider` and checking options on
  start need none of them, so a test that builds a service's host, such as with `ProjectHost`, or the build that writes
  an API's OpenAPI document, runs without key material, and a deployment with unusable settings fails when it first
  uses the keys.
- **Another way.** A `KeyProtectionWay` lists the settings it needs in `RequiredSettings`, and in `Register` registers
  how it encrypts and decrypts, reading the section only in the factories it registers:
  `["Vault"] = new() { RequiredSettings = ["KeyId"], Register = (protection, section) =>
  protection.ProtectKeysWithAzureKeyVault(_ => new Uri(section["KeyId"]!), _ => new DefaultAzureCredential()) }`.
  Every way given is registered, so keys one way encrypted stay readable after `Protection` names another, while the
  settings that way decrypts with stay set; what a way registers to set the encryptor of new keys runs only when
  `Protection` names it.
- **Moving the keys.** `builder.AddDataProtectionKeyStock(protection, keys, importFrom)` first copies into `keys` every
  key and revocation of `importFrom`, the store the keys were kept in before, such as ASP.NET's Redis store, that it
  does not hold yet. They are copied as they are, encrypted or not, so values the old keys protected, such as tokens
  kept in a database, stay readable. Running it again copies nothing new; drop it once every process reads the new
  store.
- **Revoking.** A revoked key no longer reads what it protected. That is what a leak calls for with cookies, which a
  person gets again by signing in; values kept for later, such as stored tokens, become unreadable. Revoke from the
  process that stores the keys, then run the stock, which starts a new key at once; until it runs, no process can
  protect anything.
