# @meadowlark-software/angular changelog

Each entry starts with **Added**, **Changed**, **Fixed**, **Removed** or **Upgrading**; an **Upgrading** entry says
what a consumer changes to take the version. Changes waiting for a release are under **Unreleased**.

## Unreleased

## 0.2.0 (2026-12-07)

- **Added** `Session.signInThroughProvider(next)`, which sends the browser to the API's sign-in through its OpenID
  Connect provider (`AddOpenIdSignIn` in `Meadowlark.Foundation.Web`), to come back signed in to `next` or home; and
  `Session.signsInByName()` and `Session.signInByName(name)`, for the sign-in by name the API offers in development
  with no provider. A client had no way to sign anyone in.

## 0.1.1 (2026-12-06)

- **Changed** Formatted with the stricter `@meadowlark-software/angular-config` 0.2.0; no behavior changed.

## 0.1.0

The changes up to this version are in the repository's commit history.
