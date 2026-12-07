# Meadowlark.Foundation.Persistence.Postgres.Testing changelog

Each entry starts with **Added**, **Changed**, **Fixed**, **Removed** or **Upgrading**; an **Upgrading** entry says
what a consumer changes to take the version. Changes waiting for a release are under **Unreleased**.

## Unreleased

## 0.2.0 (2026-12-07)

- **Added** `PostgresServerFixture`, an xUnit v3 assembly fixture that starts one `PostgresTestServer` for a test
  assembly, removes it after the last test, and creates a database for each test that asks. A test assembly derives a
  sealed class that names its image and declares it with `[assembly: AssemblyFixture(...)]`. The package now depends
  on `xunit.v3.extensibility.core`.
- **Upgrading** A test assembly that copied the README's wrapper around `PostgresTestServer` can replace it with
  `public sealed class PostgresServer() : PostgresServerFixture("<image>");`, keeping its `AssemblyFixture`
  declaration and the tests that take it through their constructors. Nothing changes for one that keeps its own.
- **Changed** `PostgresTestServer.CreateDatabaseAsync` returns a connection string with pooling off
  (`Pooling=false`), so a run that creates a database per test no longer keeps a pool of idle connections for each
  and cannot pass the server's connection limit.
- **Upgrading** A consumer that appended `;Pooling=false` to the connection string can drop it; keeping it changes
  nothing. One that relied on pooling across a test's connections now opens a new connection each time.

## 0.1.0

The changes up to this version are in the repository's commit history.
