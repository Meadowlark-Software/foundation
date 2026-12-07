# Meadowlark.Foundation.Web.Testing changelog

Each entry starts with **Added**, **Changed**, **Fixed**, **Removed** or **Upgrading**; an **Upgrading** entry says
what a consumer changes to take the version. Changes waiting for a release are under **Unreleased**.

## Unreleased

## 0.2.0 (2026-12-07)

- **Changed** A site checks every registration when it is built, and refuses a scoped service resolved from the root,
  in every environment, not only in `Development`. A service that cannot be built now fails the site's constructor
  with an `AggregateException` naming it, on every machine.
- **Upgrading** Fix each registration the check reports, such as a service whose dependency the test never
  registered. Drop your own `UseDefaultServiceProvider` call that turns on `ValidateOnBuild` and `ValidateScopes` in
  `Register`, if you had one; a call there still replaces the site's options, for a test that must turn them off.

## 0.1.0

The changes up to this version are in the repository's commit history.
