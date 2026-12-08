# Meadowlark.Foundation.Architecture.Xunit changelog

Each entry starts with **Added**, **Changed**, **Fixed**, **Removed** or **Upgrading**; an **Upgrading** entry says
what a consumer changes to take the version. Changes waiting for a release are under **Unreleased**.

## Unreleased

## 0.3.1 (2026-12-08)

- **Changed** Depends on `Meadowlark.Foundation.Architecture` 0.7.1, whose `RegistrationCheck` counts a typed client
  from `AddHttpClient` as registered by type.

## 0.3.0 (2026-12-07)

- **Changed** Depends on `Meadowlark.Foundation.Architecture` 0.7.0, so each violation a failure lists names its
  subject once, before its message, instead of twice for the registration, solution and package-free checks.
- **Upgrading** As for `Meadowlark.Foundation.Architecture` 0.7.0: a test that asserts on a violation's message drops
  the subject from the start of the expected text.

## 0.2.1 (2026-12-06)

- **Changed** Depends on `Meadowlark.Foundation.Architecture` 0.6.0, whose dependency table check reads several
  projects in a row, adds "also" rows to their pattern row, and reports cells that name no project without saying
  "none".
- **Upgrading** As for `Meadowlark.Foundation.Architecture` 0.6.0: write "none" in each references cell that names no
  project, and give an exception inside a pattern row's cell a row of its own.

## 0.2.0

The changes up to this version are in the repository's commit history.
