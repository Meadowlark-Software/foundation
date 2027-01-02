# Meadowlark.Foundation.DataProtection

ASP.NET data protection keys that one process stores and every other process only reads, so a process that serves
requests cannot add a key it knows and forge sessions.

```csharp
var protection = SharedDataProtection.FromConfiguration(builder);

// In each process that protects or reads values:
builder.AddSharedDataProtection(protection, keys);

// In the one process that stores the keys, such as a migration job:
builder.AddDataProtectionKeyStock(protection, keys);
```

`keys` is a factory for the `IXmlRepository` the keys are kept in. In `Meadowlark.Foundation.Persistence.Postgres`,
`AddPostgresDataProtection` and `AddPostgresDataProtectionKeys` call these methods with a Postgres table.

## Storing the keys

`AddDataProtectionKeyStock` registers `IDataProtectionKeyStock`, whose `Fill` stores a year of keys ahead. Call it at
least once a year, and again after revoking a key; the Postgres migration job calls it on each run.

```csharp
app.Services.GetRequiredService<IDataProtectionKeyStock>().Fill();
```

`AddDataProtectionKeyStock` with an `importFrom` store first copies the keys from where they were kept before, such as
ASP.NET's Redis store, so values they protected stay readable.

## Configuration

`SharedDataProtection.FromConfiguration` reads the `DataProtection` section: `Protection` names how the keys are
encrypted, and `ApplicationName` the name values are protected under. Every process that shares the keys needs the same
settings. `Certificate` is built in; `SharedDataProtection.FromConfiguration` documents its settings and how to rotate a
certificate.

```shell
DataProtection__Protection=Certificate
DataProtection__CertificatePath=/run/secrets/data-protection.pfx
DataProtection__CertificatePassword=...
```

The encryption settings are read when the host starts or the keys are first used, so a test can build the host without
them. To set the application name or the encryption in code, use `with` on the result, or create a
`SharedDataProtection`.

```csharp
var protection = SharedDataProtection.FromConfiguration(builder) with { ApplicationName = "Meadowlark.Orders" };
```

## Other ways of encrypting

To add a way that `Protection` can name, pass a `KeyProtectionWay` to `FromConfiguration` under that name.
`Register` sets the `IXmlEncryptor` that encrypts new keys. Name every setting the way reads in `RequiredSettings` or
`OptionalSettings`: the host does not start if the section holds a key that nothing reads.

```csharp
var ways = new Dictionary<string, KeyProtectionWay>
{
    ["Vault"] = new()
    {
        RequiredSettings = ["KeyId"],
        Register = (protection, section) => protection.Services.AddSingleton<IConfigureOptions<KeyManagementOptions>>(
            _ => new ConfigureOptions<KeyManagementOptions>(
                options => options.XmlEncryptor = new VaultEncryptor(section["KeyId"]!))),
    },
};
var protection = SharedDataProtection.FromConfiguration(builder, ways);
```
