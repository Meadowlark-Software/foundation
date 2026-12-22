# @meadowlark-software/angular-config

Shared compiler, lint and format settings for Meadowlark Angular clients: those of
`@meadowlark-software/typescript-config`, which it depends on, with Angular's.

```bash
npm install --save-dev --save-exact @meadowlark-software/angular-config
```

Its peer dependencies, ESLint, angular-eslint, Prettier and Paraglide among them, are the client's own.

## TypeScript

The preset adds strict Angular templates and injection to the TypeScript preset. In `tsconfig.json`:

```json
{ "extends": "@meadowlark-software/angular-config/tsconfig.json", "compilerOptions": { "outDir": "./dist/out-tsc" } }
```

## ESLint

The preset adds Angular's recommended and accessibility rules, and bans browser APIs newer than Angular's target
browsers, reading the time anywhere but `Clock` from `@meadowlark-software/angular`, and a message looked up by a
computed key. In `eslint.config.js`:

```js
module.exports = require('@meadowlark-software/angular-config')({ tsconfigRootDir: __dirname });
```

The options, such as `prefix` and `ignores`, are documented in `eslint.js`. Add a ban through `restrictedProperties` or
`restrictedSyntax`, never in an extension, or the shared bans are lost.

## Messages

`meadowlark-messages` checks and changes the client's Paraglide messages, from the client's folder. In
`package.json`:

```json
"messages:check": "meadowlark-messages check --allow \"^Wren$\""
```

`check` fails on text a template shows that is not a message, on a component whose
`protected readonly m = { ... }` lists other messages than its template calls, and, when the project has a message
file per feature, on a key that does not start with its file's name. `templates` rewrites those `m` objects; format
afterwards. `set` adds or changes messages in every language at once, refusing one that lacks a language; `remove`
and `unused` remove and list them.

```bash
npx meadowlark-messages set - <<'JSON'
{ "orders_title": { "en": "Orders", "de": "Aufträge" } }
JSON
```

Each `--allow` is a regular expression for text every language shows as it is, such as the product's name.
`--components` takes a glob of the components, `src/app/**/*.ts` by default, and `--project` the inlang project,
`./project.inlang` by default; `meadowlark-messages help` lists the rest.

## Prettier

The preset is the TypeScript preset's, with Angular's parser for templates. In `.prettierrc.json`:

```json
"@meadowlark-software/angular-config/prettier"
```
