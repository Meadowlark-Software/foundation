# Data protection reads its key material when the keys are first used, and Azure Key Vault is a package of its own

**Question.** `SharedDataProtection.FromConfiguration` checked the `DataProtection` settings and loaded the certificate
as data protection was registered, so no host of a service could be built without its key material, not even in a test
of its composition, such as with `ProjectHost`. And a service that kept its keys in Azure Key Vault wrote that way
itself: Factor hand-wrote about 180 lines of it. When should the key material be read, and where should Key Vault live?

**Choice.** Nothing is read, checked or loaded until the host starts or the key ring is first read or written. Every
known way registers its services as data protection is registered, reading the section only in factories. The key store is wrapped to check
the settings before each read and write, and the encryptor of new keys is one that, the first time it encrypts, runs
what the chosen way registered to configure `KeyManagementOptions` on options of its own; those registrations are kept
out of the container. A hosted service checks the settings, makes the chosen way's encryptor and loads the
certificates when the host starts, since ASP.NET's own read of the key ring then only logs a failure; a host that is
only built never runs it. The certificate the `Certificate` way decrypts with is given to ASP.NET's internal decryption
options through `UnprotectKeysWithAnyCertificate`, called when first resolved. Key Vault is
`Meadowlark.Foundation.DataProtection.Azure`, whose `AzureKeyVaultProtection.Way` reads `KeyVaultKeyId` and
`ManagedIdentityClientId`.

The alternatives: checking the settings as `KeyManagementOptions` are made, which still runs while a test builds a host,
since making `IDataProtectionProvider`, as the cookie handler's options do when they are checked on start, makes those
options; choosing the way from `Protection` at registration and deferring only the rest, which misses settings a test
host adds after registration; and Key Vault inside the base package, which would make every service take the Azure SDK.

Factor's 106-line key ring backup is a Recovery Services vault that backs up the Azure Files share its Redis keeps the
keys on. No general version belongs here: the keys Foundation shares live in a Postgres table, which the database's own
backups cover, and a service that moves its keys there with `importFrom` no longer needs a backup of its own.

**Reason.** A host builds and passes its options checks without key material, while a deployment with unusable
settings still fails to start, naming the setting. Failing readiness instead was rejected: the service would run,
answering its liveness probe, while every request that touches the keys failed. Keys one way encrypted stay readable
after a deployment moves to another, since every way's decryption stays registered. The Azure way is shared once, under the setting names
the app host side sets.

**Revisit** when ASP.NET makes its decryption options public, which would remove the second call to
`UnprotectKeysWithAnyCertificate`; when a way needs more than an encryptor from `KeyManagementOptions`; or when a key
store other than Postgres is added, which may need a backup of its own.
