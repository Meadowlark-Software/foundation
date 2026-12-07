# Meadowlark.Foundation.DataProtection changelog

Each entry starts with **Added**, **Changed**, **Fixed**, **Removed** or **Upgrading**; an **Upgrading** entry says
what a consumer changes to take the version. Changes waiting for a release are under **Unreleased**.

## Unreleased

- **Added** `AddSharedDataProtection`, for the processes that read the data protection keys and make none, and
  `AddDataProtectionKeyStock` with `IDataProtectionKeyStock`, for the one that stores them a year ahead and copies them
  once from the store they were kept in before. `SharedDataProtection` names the application and how the keys are
  encrypted. The store comes from another package, such as `Meadowlark.Foundation.Persistence.Postgres`.
