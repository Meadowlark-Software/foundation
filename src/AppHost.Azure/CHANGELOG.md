# Meadowlark.Foundation.AppHost.Azure changelog

Each entry starts with **Added**, **Changed**, **Fixed**, **Removed** or **Upgrading**; an **Upgrading** entry says
what a consumer changes to take the version. Changes waiting for a release are under **Unreleased**.

## Unreleased

- **Changed** Takes the service database's conventions and the publish target from `Meadowlark.Foundation.AppHost`
  0.7.0, which it now needs, instead of its own copies of them; what it adds and publishes is unchanged.

## 0.4.0 (2026-12-10)

- **Added** `WithLogAnalyticsLimits(retentionInDays, dailyCapInGb)` on a Container Apps environment, which, published,
  sets the retention and the daily cap of the Log Analytics workspace Aspire makes for it. The figures are the app's.
  An environment given its own workspace with `WithAzureLogAnalyticsWorkspace` stops the publish.
- **Added** `WithLowestCost(backupRetentionInDays = 7)` on a flexible server, such as `database.Server?.WithLowestCost()`,
  which, published, makes it Burstable `Standard_B1ms` with 32 GB of storage, backups kept for the days given in its
  region only, and no high availability, leaving its other settings as they are.

## 0.3.1 (2026-12-10)

- **Fixed** `WithKeyVaultDataProtection(vault)` on a service that references `vault`, such as through one of its secrets,
  took away the Key Vault Secrets User role Aspire gives such a service, as Aspire gives a vault's default roles only to
  a service with no role of its own on it. Given the vault `AddAzureServiceDatabase` makes, the migration job could no
  longer read the administrator's connection string, and the deploy failed. The service now keeps the roles it had on
  the vault, beside Key Vault Crypto User; one given the database with `WithServiceDatabase` still has none but Crypto
  User.

## 0.3.0 (2026-12-09)

- **Added** `WithAzureAllowedHosts(otherHosts)`, which, published to Azure Container Apps, sets `AllowedHosts` to the
  host name Azure gives the service's container app, `<service>.<environment's domain>`, or
  `<service>.internal.<environment's domain>` when its `http` endpoint is not external, followed by any other names,
  such as a custom domain, separated by `;`. Run here, or published anywhere else, it changes nothing.
- **Changed** `WithKeyVaultDataProtection(vault)` publishes the vault with purge protection, so a deleted vault and its
  data protection key can be recovered for the vault's retention period, 90 days unless set otherwise, and no one can
  wipe them before. Azure never turns purge protection off once it is on, and a deleted vault keeps its name for the
  retention period, so a deployment torn down cannot make a vault of the same name until then.
  `new KeyVaultDataProtectionOptions { PurgeProtection = false }`, passed as a new third parameter, opts out; every
  service given the same vault must ask for the same.
- **Upgrading** The next deploy of a vault given to `WithKeyVaultDataProtection` turns its purge protection on, and that
  cannot be undone. If the vault is one made and torn down often, such as for tests, pass
  `new KeyVaultDataProtectionOptions { PurgeProtection = false }` to every `WithKeyVaultDataProtection` call that names
  it before deploying. Remove any `ConfigureInfrastructure` of the vault that only turned purge protection on. An app
  host built against 0.2.0 is rebuilt, as the method has a new optional parameter; its source needs no change.

## 0.2.0 (2026-12-09)

- **Added** `AzureServiceDatabaseNames`, passed to `AddAzureServiceDatabase(..., names: ...)`, which names the
  published flexible server, its Key Vault and the migration job where they depart from `<name>-postgres`,
  `<name>-postgres-kv` and `<name>-migrations`, so an app host takes over a service database already deployed under
  other names instead of adding an empty one beside it. The administrator's login and password parameters follow the
  server's name, `<server>-username` and `<server>-password`. Run here, the names change nothing. The README says what
  else such a takeover needs: the server's settings kept, the services' connection string name, the application role
  and the migration history.
- **Upgrading** `AddAzureServiceDatabase` has a fifth optional parameter, `names`, so an app host built against 0.1.0
  is rebuilt; its source needs no change.
- **Fixed** `WithKeyVaultDataProtection(vault)` on a resource published as a Container Apps job, such as the migration
  job `AddAzureServiceDatabase` adds, which Aspire refused, as it may not have a container app's customization beside
  its own. A job is now given the same Key Vault Crypto User role and `DataProtection__*` settings as a container app,
  and has no `autoConfigureDataProtection` to turn off.

## 0.1.0 (2026-12-09)

- **Added** `builder.AddAzureServiceDatabase(name, migrations)`, for an Aspire app host that publishes to Azure
  Container Apps. Run here, it makes exactly what `AddServiceDatabase` from `Meadowlark.Foundation.AppHost` makes.
  Published, it adds an Azure Database for PostgreSQL flexible server, `<name>-postgres`, that signs in with a password
  kept in a Key Vault of its own, `<name>-postgres-kv`; its database, `<name>-db`; the same application role and
  generated password; and the migration job, `<name>-migrations`, as a manually started Container Apps job, which
  `aspire deploy` runs in the step `migrate-<name>` and waits for before it provisions the services. It returns
  an `AzureServiceDatabase`, whose `Local` is the `ServiceDatabase` run here and whose `Server` and `Vault` are the
  Azure resources when published.
- **Added** `WithServiceDatabase(AzureServiceDatabase)`, which gives a service the application role's connection string,
  over TLS when published, starts it once the database is up and the migration job has finished, and, published, gives
  it no role on the administrator's vault and provisions it only after the migration job has succeeded.
- **Added** `WithKeyVaultDataProtection(vault)`, which, published to Azure Container Apps, provisions an RSA key, `data-protection`, that may
  only wrap and unwrap, once per vault; gives the service's identity Key Vault Crypto User on the vault; and sets
  `DataProtection__Protection=AzureKeyVault`, `DataProtection__KeyVaultKeyId` and
  `DataProtection__ManagedIdentityClientId`; and turns off the container app's own `autoConfigureDataProtection`. Run
  here, or published anywhere else, it changes nothing but the key.
