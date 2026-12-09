# @meadowlark-software/schematics changelog

Each entry starts with **Added**, **Changed**, **Fixed**, **Removed** or **Upgrading**; an **Upgrading** entry says
what a consumer changes to take the version. Changes waiting for a release are under **Unreleased**.

## Unreleased

## 0.5.0 (2026-12-09)

- **Changed** A new client takes `@meadowlark-software/angular` 0.4.0, so it asks the API who is signed in as it
  starts. Its sign-in page's test turns that off, as it asks only whether the API signs in by name.
- **Added** A new client has a `.dockerignore` that leaves out `node_modules/`, `dist/`, `.angular/`, `coverage/` and
  `src/paraglide/`, so the image the app host's `WithClient` builds it in installs its own packages, for its own
  system, and is not given this machine's.

## 0.4.2 (2026-12-08)

- **Changed** A new client takes `@meadowlark-software/angular-config` 0.3.0, built on
  `@meadowlark-software/typescript-config` 0.2.0, and `@meadowlark-software/angular` 0.3.1.

## 0.4.1 (2026-12-08)

- **Changed** A new client takes `@meadowlark-software/angular-config` 0.2.2, built on
  `@meadowlark-software/typescript-config` 0.1.0.

## 0.4.0 (2026-12-07)

- **Changed** A new client takes `@meadowlark-software/angular` 0.3.0, with roles.

## 0.3.0 (2026-12-07)

- **Added** The client `ng-new` makes signs people in: its sign-in page has a button that goes to the API's sign-in
  through its OpenID Connect provider and comes back to where the person was going, or, when the API signs in by name,
  as `AddOpenIdSignIn` does in development with no provider, a form for the name. Its development server sends
  `/signin-oidc`, where the provider answers, on to the API with `/api`. It said signing in was not set up yet. It uses
  `@meadowlark-software/angular` 0.2.0.

## 0.2.0 (2026-12-07)

- **Added** `ng generate slice --slice Invoices --item Invoice`, run in a client, adds a slice's page: the page, its
  API client and tests, its messages, and its entry in `src/app/slices.ts`, from which the shell makes its routes and
  links. The client lists `@meadowlark-software/schematics` in its devDependencies and in `angular.json`'s
  `schematicCollections`, so `ng generate` finds it.
- **Changed** `ng-new` makes the first slice's page with `slice`, and the shell's routes and links come from
  `src/app/slices.ts` instead of naming the first slice.

## 0.1.2 (2026-12-06)

- **Changed** The client it makes uses `@meadowlark-software/angular-config` 0.2.1.

## 0.1.1 (2026-12-06)

- **Changed** The client it makes is formatted for, and passes, `@meadowlark-software/angular-config` 0.2.0.

## 0.1.0

The changes up to this version are in the repository's commit history.
