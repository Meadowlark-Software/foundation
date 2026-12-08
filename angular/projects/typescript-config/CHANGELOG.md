# @meadowlark-software/typescript-config changelog

Each entry starts with **Added**, **Changed**, **Fixed**, **Removed** or **Upgrading**; an **Upgrading** entry says
what a consumer changes to take the version. Changes waiting for a release are under **Unreleased**.

## Unreleased

## 0.2.0 (2026-12-08)

- **Changed** An inline type specifier, `import { a, type B }` or `export { a, type B }`, is an error: a type-only
  import or export is a statement of its own, `import type { B }`, as the fixes of `consistent-type-imports` already
  wrote it.
- **Added** A `restrictedSyntax` option, which adds AST selectors to ban to those on reading the time, as
  `restrictedProperties` adds properties.
- **Added** A `javascriptFiles` option, which lints the project's own JavaScript, such as its `.mjs` scripts, with
  ESLint's recommended rules and Node's globals, as CommonJS for a `.cjs` file and for a `.js` one unless the project's
  `package.json` says `"type": "module"`. The bans on reading the time do not apply to these files.
- **Added** `@meadowlark-software/typescript-config/prettier-config`, a function that returns the format settings with
  the project's Prettier plugins, for a `.prettierrc.mjs` such as an Astro site's.
- **Upgrading** Split each inline type specifier into a statement of its own, `import { a } from 'x'` and
  `import type { B } from 'x'`; `eslint --fix` does not do it.
- **Upgrading** Optionally, drop the workarounds these options replace: move the selectors and properties of a block of
  your own that sets `no-restricted-syntax` or `no-restricted-properties` to `restrictedSyntax` and
  `restrictedProperties`, deleting any copy of the shared `Date` selectors; replace a `.prettierrc.mjs` that spreads
  `prettier.json` with `prettierConfig({ plugins })`; and replace an extension that lints `.js` or `.mjs` files with
  `@eslint/js` with `javascriptFiles`.

## 0.1.1 (2026-12-08)

- **Fixed** A spec or test written as `.tsx`, `.mts` or `.cts`, such as a React component's `Button.test.tsx`, is
  linted as a `.ts` one is, without the 300-line limit and with the looser rules for mocks and fixtures.

## 0.1.0 (2026-12-08)

- **Added** The strict compiler, lint and format settings of `@meadowlark-software/angular-config` 0.2.1 that hold for
  any TypeScript project, for one that is not an Angular client: `tsconfig.json`, `eslint.js` and `prettier.json`.
  Reading the time says to take it from a clock the code is given, and a `*.test.ts` file is linted as a spec is.
