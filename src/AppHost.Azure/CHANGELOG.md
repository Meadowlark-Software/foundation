# Meadowlark.Foundation.AppHost.Azure changelog

Each entry starts with **Added**, **Changed**, **Fixed**, **Removed** or **Upgrading**; an **Upgrading** entry says
what a consumer changes to take the version. Changes waiting for a release are under **Unreleased**.

## Unreleased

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
