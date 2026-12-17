# @meadowlark-software/angular-config

Shared compiler, lint and format settings for Meadowlark Angular clients: those of
`@meadowlark-software/typescript-config`, which it depends on, with Angular's.

```bash
npm install --save-dev --save-exact @meadowlark-software/angular-config
```

Its peer dependencies (`eslint`, `@eslint/js`, `typescript-eslint`, `angular-eslint`, `eslint-config-prettier`,
`prettier` and `@inlang/paraglide-js`) are the client's own, at the versions it pins.

## TypeScript

Strict TypeScript and strict Angular templates:

```json
{ "extends": "@meadowlark-software/angular-config/tsconfig.json", "compilerOptions": { "outDir": "./dist/out-tsc" } }
```

## ESLint

```js
module.exports = require('@meadowlark-software/angular-config')({ tsconfigRootDir: __dirname });
```

Options:

- `prefix`: the selector prefix. The default is `app`.
- `ignores`: additional files to ignore. Generated code in `src/paraglide/` and `src/app/api/` is already ignored.
- `restrictedProperties` and `restrictedSyntax`: additional properties and AST selectors to ban.
- `javascriptFiles`: the client's own JavaScript files, linted as `@meadowlark-software/typescript-config` lints them.
- `extensions`: additional configuration, applied after Angular's, such as a rule turned off for one folder.

Add a ban only through `restrictedProperties` or `restrictedSyntax`, never through a configuration block that sets
`no-restricted-properties` or `no-restricted-syntax`: ESLint replaces the rule's whole list, so the shared bans would be
lost.

Beyond `@meadowlark-software/typescript-config`'s rules, the settings ban browser APIs newer than Angular's target
browsers, reading the time anywhere but `Clock` from `@meadowlark-software/angular`, and a message looked up by a
computed key.

## Prettier

In `.prettierrc.json`:

```json
"@meadowlark-software/angular-config/prettier"
```

Prettier wraps at 160 columns.
