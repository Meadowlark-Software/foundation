# @meadowlark-software/angular changelog

Each entry starts with **Added**, **Changed**, **Fixed**, **Removed** or **Upgrading**; an **Upgrading** entry says
what a consumer changes to take the version. Changes waiting for a release are under **Unreleased**.

## Unreleased

- **Added** For an app's own sign-in, an `ISessionSignIn` or `[SessionSignIn]` controller under the API's session that
  sends the browser to another site and back, such as an OAuth provider's: `session.leaveToSignIn(start, next)` asks
  the app's sign-in, through `start`, a `SignInCall`, where to send the browser, keeps `next` for the tab, and goes there, once however
  often it is asked; `session.takePlaceAfterSignIn()` gives that place back once the browser has returned; and
  `session.finishSignIn(finish)` runs the app's call that finishes it, gives back its answer, and then asks the API for
  the name and roles, even when the call fails. `session.signingIn` is true meanwhile, and the guards wait for it.
- **Added** `session.known()`, the state once known: it waits for a sign-in that is finishing, and asks the API if no
  one has yet. The guards use it.
- **Changed** `provideSession` asks the API who is signed in as the app starts in the browser, so a header can show
  the person before any guard asks; a failure leaves the state unknown, for the next guard to ask again.
  `provideSession({ ..., loadOnStart: false })` turns it off.
- **Changed** `session.refresh()` shares one request among calls made together, and drops an answer to a request made
  before a sign-in or sign-out here, which would otherwise undo it.
- **Changed** `sessionInterceptor` leaves a 401 from a sign-in under the session endpoint, such as `/api/session/callback`,
  to whoever asked, as it did the session endpoint's own.
- **Upgrading** A test that provides the session now sees a request to the session endpoint as the app starts in the
  browser: answer it, or pass `loadOnStart: false` to `provideSession`. Code that keeps `provideSession`'s answer as a
  `Provider[]` types it `(Provider | EnvironmentProviders)[]`, since it now holds an environment initializer.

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
