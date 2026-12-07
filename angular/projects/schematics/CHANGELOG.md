# @meadowlark-software/schematics changelog

Each entry starts with **Added**, **Changed**, **Fixed**, **Removed** or **Upgrading**; an **Upgrading** entry says
what a consumer changes to take the version. Changes waiting for a release are under **Unreleased**.

## Unreleased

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
