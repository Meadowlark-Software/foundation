# @meadowlark-software/angular-config

Provides shared compiler, lint, and format settings for Meadowlark Angular clients, built on those of
`@meadowlark-software/typescript-config`.

```bash
npm install --save-dev --save-exact @meadowlark-software/angular-config
```

The client installs the peer dependencies, which include ESLint, angular-eslint, Prettier, and Paraglide.

## TypeScript

The preset adds strict checks of Angular templates and injection to the TypeScript preset. In `tsconfig.json`:

```json
{ "extends": "@meadowlark-software/angular-config/tsconfig.json", "compilerOptions": { "outDir": "./dist/out-tsc" } }
```

## ESLint

The preset adds Angular's recommended and accessibility rules. It bans browser APIs newer than Angular's target
browsers, reading the time except from `Clock` in `@meadowlark-software/angular`, and looking up a message by a computed
key. In `eslint.config.js`:

```js
module.exports = require('@meadowlark-software/angular-config')({ tsconfigRootDir: __dirname });
```

The options, such as `prefix` and `ignores`, are documented in `eslint.js`. Add a ban with `restrictedProperties` or
`restrictedSyntax`; adding it in an extension replaces the shared bans.

## Messages

`meadowlark-messages` checks and changes the client's Paraglide messages. Run it from the client's folder, or add it to
`package.json`:

```json
"messages:check": "meadowlark-messages check --allow \"^Wren$\""
```

`check` fails in these cases:

- A template shows text that is not a message.
- A component's `protected readonly m = { ... }` does not list exactly the messages its template calls.
- The project has several message files, and a key does not start with its file's name.

`templates` updates the `m` objects; run Prettier afterward. `set` adds or changes messages, and requires each in every
language. `remove` removes messages, and `unused` lists those that no source file uses.

```bash
npx meadowlark-messages set - <<'JSON'
{ "orders_title": { "en": "Orders", "de": "Aufträge" } }
JSON
```

Each `--allow` is a regular expression for text that is the same in every language, such as the product's name.
`meadowlark-messages help` lists the other options and their defaults.

## Prettier

The preset adds Angular's template parser to the TypeScript preset. In `.prettierrc.json`:

```json
"@meadowlark-software/angular-config/prettier"
```
