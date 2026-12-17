# @meadowlark-software/typescript-config

Shared strict compiler, lint and format settings for Meadowlark TypeScript projects of any framework. An Angular client
uses it through `@meadowlark-software/angular-config`; any other project, such as an Astro site, uses it directly.

```bash
npm install --save-dev --save-exact @meadowlark-software/typescript-config
```

Its peer dependencies (`eslint`, `@eslint/js`, `typescript-eslint`, `eslint-config-prettier` and `prettier`) are the
project's own, at the versions it pins.

## TypeScript

Strict TypeScript for a bundler, with the browser's and the latest library's types:

```json
{ "extends": "@meadowlark-software/typescript-config/tsconfig.json", "compilerOptions": { "outDir": "./dist/out-tsc" } }
```

## ESLint

```js
module.exports = require('@meadowlark-software/typescript-config')({ tsconfigRootDir: __dirname });
```

Options:

- `files`: the files to lint as TypeScript. The default is `**/*.ts`.
- `ignores`: additional files to ignore. `dist/`, `coverage/` and `node_modules/` are already ignored.
- `timeMessage`: the message of the ban on reading the time, saying what to use instead.
- `restrictedProperties` and `restrictedSyntax`: additional properties and AST selectors to ban.
- `javascriptFiles`: the project's own JavaScript files, such as `['scripts/**/*.mjs', 'eslint.config.js']`, linted with
  ESLint's recommended rules and Node's globals, without the bans on reading the time. A `.cjs` file is CommonJS, and so
  is a `.js` file unless `package.json` says `"type": "module"`. The default is none.
- `extensions`: a framework's or the project's own configuration, applied after these and before Prettier's.

Add a ban only through `restrictedProperties` or `restrictedSyntax`, never through an extension that sets
`no-restricted-properties` or `no-restricted-syntax`: ESLint replaces the rule's whole list, so the shared bans would be
lost.

```js
module.exports = require('@meadowlark-software/typescript-config')({
    tsconfigRootDir: __dirname,
    restrictedSyntax: [{ selector: "JSXAttribute[name.name='dangerouslySetInnerHTML']", message: 'Render text instead' }],
});
```

Beyond the strict and stylistic type-checked rules, the settings ban:

- reading the time (`Date.now()`, `new Date()`, `performance.now()`) or `Math.random`, which a test cannot set;
- a `default` case in a switch over a union;
- a file over 300 lines, other than a spec or test (`*.spec.ts`, `*.test.tsx` and the like, also `.mts` and `.cts`);
- an unawaited promise;
- an inline type specifier (`import { a, type B }`); write `import type { B }` on its own;
- a string or number as a condition; write `name !== ''` or `count !== 0`.

## Prettier

In `.prettierrc.json`:

```json
"@meadowlark-software/typescript-config/prettier"
```

A project with Prettier plugins, such as an Astro site, uses a `.prettierrc.mjs` instead:

```js
import prettierConfig from '@meadowlark-software/typescript-config/prettier-config';

export default prettierConfig({ plugins: ['prettier-plugin-astro'] });
```

Prettier wraps at 160 columns.
