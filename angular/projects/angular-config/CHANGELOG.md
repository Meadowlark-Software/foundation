# @meadowlark-software/angular-config changelog

Each entry starts with **Added**, **Changed**, **Fixed**, **Removed** or **Upgrading**; an **Upgrading** entry says
what a consumer changes to take the version. Changes waiting for a release are under **Unreleased**.

## Unreleased

## 0.3.0 (2026-12-08)

- **Changed** Takes its settings from `@meadowlark-software/typescript-config` 0.2.0, so an inline type specifier,
  `import { a, type B }` or `export { a, type B }`, is an error: a type-only import or export is a statement of its
  own.
- **Added** `restrictedProperties` and `restrictedSyntax` options, which add properties and AST selectors to ban to the
  shared ones.
- **Upgrading** Split each inline type specifier into a statement of its own, `import { a } from 'x'` and
  `import type { B } from 'x'`; `eslint --fix` does not do it.

## 0.2.2 (2026-12-08)

- **Changed** Takes its framework-free settings from `@meadowlark-software/typescript-config` 0.1.0, which it depends
  on, and adds Angular's own; a `*.test.ts` file is now linted as a spec is. Nothing else a client sees changes.

## 0.2.1 (2026-12-06)

- **Changed** `max-lines` no longer applies to `*.spec.ts` files, so a spec may run as long as its cases.
- **Upgrading** Delete each `eslint-disable max-lines` comment from a spec: it no longer disables anything, and ESLint
  reports an unused disable comment.

## 0.2.0 (2026-12-06)

- **Changed** `@typescript-eslint/strict-boolean-expressions` rejects strings and numbers as conditions, since `''` and
  `0` would pass for missing.
- **Changed** Prettier wraps at 160 columns instead of 120.
- **Upgrading** Compare strings and numbers explicitly in conditions, such as `name !== ''` or `count > 0`, and run
  Prettier to rewrap.

## 0.1.0

The changes up to this version are in the repository's commit history.
