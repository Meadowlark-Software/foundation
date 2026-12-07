# Meadowlark.Foundation.Templates changelog

Each entry starts with **Added**, **Changed**, **Fixed**, **Removed** or **Upgrading**; an **Upgrading** entry says
what a consumer changes to take the version. Changes waiting for a release are under **Unreleased**.

## Unreleased

- **Changed** A new repository references `Meadowlark.Foundation.Web` 0.2.0.
- **Changed** A new repository references `Meadowlark.Foundation.Web.Testing` 0.2.0.
- **Changed** A new repository references `Meadowlark.Foundation.Persistence.Postgres` 0.2.0.
- **Changed** A new repository references `Meadowlark.Foundation.Persistence.Postgres.Testing` 0.2.0.
- **Changed** A slice's tests take their Postgres server from `PostgresServerFixture` in
  `Meadowlark.Foundation.Persistence.Postgres.Testing`, in a one-line `PostgresServer` subclass, instead of a wrapper of
  their own.
- **Fixed** A new repository's API keeps ASP.NET's data protection keys in Postgres, in `HostContext` of the new
  `src/Host.Persistence`, which the migration job migrates. Before, each process made its own keys, which a new
  container loses, so every deploy or restart signed everyone out, and two replicas refused each other's cookies.

## 0.2.2 (2026-12-06)

- **Changed** A new repository references `Meadowlark.Foundation.Build` 0.5.0 and
  `Meadowlark.Foundation.Architecture.Xunit` 0.2.1.
- **Changed** A new repository's copies of the shared rules in `docs/agents/` are those of `documents` c529556: a
  project's map and tables move to `docs/` when `AGENTS.md` passes its budget, a test's `!` needs no comment, and
  `MF0010` enforces `AGENTS 9` beside `MF0005`.

## 0.2.1 (2026-12-06)

- **Changed** A new repository references `Meadowlark.Foundation.Build` 0.4.1.
- **Changed** A new repository's copies of the shared rules in `docs/agents/` are those of `documents` 44d79a7: work
  started by a message, retry or schedule is safe to run twice (`AGENTS 5a`), decision records go in
  `docs/decisions/`, templates use the built-in control flow with lazy routes (`angular 6a`), conditions are booleans
  (`angular 8a`), tests are exempt from the method limit and the file seam, and only packages have XML docs.

## 0.2.0

The changes up to this version are in the repository's commit history.
