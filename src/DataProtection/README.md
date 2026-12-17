# Meadowlark.Foundation.DataProtection

ASP.NET data protection keys that one process stores and every other process only reads.

Anyone who can add a key to the store can add one they know, which ASP.NET accepts even when it encrypts its own, and
then forge sessions or read protected values; encrypting the keys does not prevent this. So the processes that protect
and read values create no keys, and only one process, such as a migration job, stores them. The store comes from another
package: `Meadowlark.Foundation.Persistence.Postgres` keeps the keys in a table that only its migration job may write.

```csharp
var protection = SharedDataProtection.FromConfiguration(builder);

// In each process that protects or reads values:
builder.AddSharedDataProtection(protection, keys);

// In the one process that stores the keys:
builder.AddDataProtectionKeyStock(protection, keys);
```

## Reading the keys

`AddSharedDataProtection` reads the keys from the `IXmlRepository` that `keys` returns and creates none. Give these
processes read-only access to the store. A process with no unexpired key cannot protect anything new, though it can
still read what older keys protected.

## Storing the keys

`AddDataProtectionKeyStock` registers `IDataProtectionKeyStock`. Each call to `Fill`, such as from the Postgres
migration job, stores enough keys for a year ahead, each activated two days before the previous one expires. Run it at
least once a year. If every key is revoked or expired, it creates a key that is active immediately. This process does
not read the keys on start, as ASP.NET would, because the store may not be ready yet.

## Application name

`SharedDataProtection.ApplicationName` is the name values are protected under. Processes that read each other's values,
such as an API and a worker that both read stored tokens, must use the same name. By default it is the host's
application name, which differs between host projects.

## Encryption

`SharedDataProtection.Protect` configures how each key is encrypted when stored and decrypted when read, such as
`protection => protection.ProtectKeysWithAzureKeyVault(keyId, credential)` or `ProtectKeysWithCertificate(...)`. Give
the reading processes and the storing process the same one. If it is not set, the keys are stored unencrypted, so anyone
who can read the store can forge or read what they protect. Most services read it from configuration instead.

## Configuration

`SharedDataProtection.FromConfiguration(builder, ways)` reads the `DataProtection` section, so every process with the
same settings shares the keys.

- `Protection` names how the keys are encrypted. `Certificate` is built in and reads the PFX file `CertificatePath` with
  the optional password `CertificatePassword`. `ways` adds others by name, such as `AzureKeyVault` from
  `Meadowlark.Foundation.DataProtection.Azure`.
- `ApplicationName`, if set, is the application name. One set in code with `with { ApplicationName = ... }` takes
  precedence.

Outside development, an unset `Protection` fails, listing the known ways, so a deployment cannot store or read the keys
unencrypted; in development, unset leaves them unencrypted. An unknown way, a missing required setting, or a certificate
that cannot be loaded fails, naming the setting.

These settings are read and validated only when the host starts or the key ring is first read or written. Building the
host, resolving `IDataProtectionProvider` and validating options on start need none of them, so a test that builds a
service's host, such as with `ProjectHost`, runs without key material, while a deployment with unusable settings fails
to start. A process that starts its host without key material, such as the build that writes an API's OpenAPI document,
must not register data protection from configuration. A certificate or key that fails to load is loaded again on the
next use.

## Rotating a certificate

Set the new certificate in `CertificatePath`, and keep the old one in `PreviousCertificates:0:Path` and
`PreviousCertificates:0:Password`, such as `DataProtection__PreviousCertificates__0__Path`, until every key it encrypted
has expired, a year at most. Previous certificates only decrypt. Without the old one, the keys it encrypted, and the
values they protected, are unreadable.

## Custom ways

A `KeyProtectionWay` lists the settings it requires in `RequiredSettings`, and in `Register` registers how it encrypts
and decrypts, reading the section only in the factories it registers:

```csharp
var ways = new Dictionary<string, KeyProtectionWay>
{
    ["Vault"] = new()
    {
        RequiredSettings = ["KeyId"],
        Register = (protection, section) => protection.ProtectKeysWithAzureKeyVault(
            _ => new Uri(section["KeyId"]!), _ => new DefaultAzureCredential()),
    },
};
```

Every way is registered, so keys one way encrypted stay readable after `Protection` names another, as long as the
settings that way decrypts with stay set. What a way registers to set the encryptor of new keys runs only when
`Protection` names it.

## Moving the keys

`AddDataProtectionKeyStock(protection, keys, importFrom)` first copies into `keys` every key and revocation from
`importFrom`, the previous store, such as ASP.NET's Redis store, that `keys` does not hold yet. They are copied
unchanged, encrypted or not, so values the old keys protected, such as tokens stored in a database, stay readable.
Running it again copies nothing new. Remove the import once every process reads the new store.

## Revoking keys

A revoked key no longer reads what it protected. That is acceptable for cookies after a leak, since users sign in again,
but values stored for later, such as tokens, become unreadable. Revoke from the process that stores the keys, then run
the stock, which creates a key that is active immediately; until it runs, no process can protect anything.
