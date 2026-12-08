# @meadowlark-software/angular changelog

Each entry starts with **Added**, **Changed**, **Fixed**, **Removed** or **Upgrading**; an **Upgrading** entry says
what a consumer changes to take the version. Changes waiting for a release are under **Unreleased**.

## Unreleased

## 0.3.1 (2026-12-08)

- **Changed** `@meadowlark-software/angular/testing` exports its types in `export type` statements of their own;
  the types and values it exports are the same.

## 0.3.0 (2026-12-07)

- **Added** `JobOnBoard`, the type of one job as the API's `MapJobBoard` answers it.
- **Added** Roles. `Session`'s signed-in state holds the roles the API's session endpoint answers, `session.hasRole(role)`
  says whether the person has one, and `canActivate: [roleGuard('admin')]` opens a route only to a person with one of its
  roles, sending anyone else signed in to `noAccessPath` in `provideSession`, or home. `Session.signedIn(name, roles)`
  takes the roles too.
- **Upgrading** The `signedIn` state of `SessionState` has `roles`; code that builds one, such as a test's expected
  state, adds `roles: []`.

## 0.2.0 (2026-12-07)

- **Added** `Session.signInThroughProvider(next)`, which sends the browser to the API's sign-in through its OpenID
  Connect provider (`AddOpenIdSignIn` in `Meadowlark.Foundation.Web`), to come back signed in to `next` or home; and
  `Session.signsInByName()` and `Session.signInByName(name)`, for the sign-in by name the API offers in development
  with no provider. A client had no way to sign anyone in.

## 0.1.1 (2026-12-06)

- **Changed** Formatted with the stricter `@meadowlark-software/angular-config` 0.2.0; no behavior changed.

## 0.1.0

The changes up to this version are in the repository's commit history.
