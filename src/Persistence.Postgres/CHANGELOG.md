# Meadowlark.Foundation.Persistence.Postgres changelog

Each entry starts with **Added**, **Changed**, **Fixed**, **Removed** or **Upgrading**; an **Upgrading** entry says
what a consumer changes to take the version. Changes waiting for a release are under **Unreleased**.

## Unreleased

- **Changed** Depends on `Meadowlark.Foundation.Hosting` 0.2.0.
- **Added** `services.MigratedContexts()` lists the contexts added with `AddPostgresMigration`, in the order the
  migration job migrates them, read from the registrations without building a container.

## 0.1.0

The changes up to this version are in the repository's commit history.
