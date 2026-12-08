# @meadowlark-software/typescript-config changelog

Each entry starts with **Added**, **Changed**, **Fixed**, **Removed** or **Upgrading**; an **Upgrading** entry says
what a consumer changes to take the version. Changes waiting for a release are under **Unreleased**.

## Unreleased

## 0.1.1 (2026-12-08)

- **Fixed** A spec or test written as `.tsx`, `.mts` or `.cts`, such as a React component's `Button.test.tsx`, is
  linted as a `.ts` one is, without the 300-line limit and with the looser rules for mocks and fixtures.

## 0.1.0 (2026-12-08)

- **Added** The strict compiler, lint and format settings of `@meadowlark-software/angular-config` 0.2.1 that hold for
  any TypeScript project, for one that is not an Angular client: `tsconfig.json`, `eslint.js` and `prettier.json`.
  Reading the time says to take it from a clock the code is given, and a `*.test.ts` file is linted as a spec is.
