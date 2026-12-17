# @meadowlark-software/typescript-config

Shared strict compiler, lint and format settings for Meadowlark TypeScript projects of any framework, such as an Astro
site. An Angular client uses `@meadowlark-software/angular-config` instead, which builds on this.

```bash
npm install --save-dev --save-exact @meadowlark-software/typescript-config
```

Its peer dependencies, ESLint, typescript-eslint and Prettier among them, are the project's own.

## TypeScript

The preset is strict TypeScript for a bundler, with the browser's and the latest library's types. In `tsconfig.json`:

```json
{ "extends": "@meadowlark-software/typescript-config/tsconfig.json", "compilerOptions": { "outDir": "./dist/out-tsc" } }
```

## ESLint

The preset is typescript-eslint's strict and stylistic type-checked rules, with bans on reading the time or randomness,
`default` in a switch over a union, files over 300 lines, unawaited promises, inline type imports, and strings or
numbers as conditions. In `eslint.config.js`:

```js
module.exports = require('@meadowlark-software/typescript-config')({
    tsconfigRootDir: __dirname,
    javascriptFiles: ['scripts/**/*.mjs', 'eslint.config.js'],
    restrictedSyntax: [
        { selector: "JSXAttribute[name.name='dangerouslySetInnerHTML']", message: 'Render text instead' },
    ],
});
```

The options are documented in `eslint.js`. Add a ban through `restrictedProperties` or `restrictedSyntax`, never in an
extension, or the shared bans are lost.

## Prettier

The preset wraps at 160 columns with single quotes and four-space indents. In `.prettierrc.json`:

```json
"@meadowlark-software/typescript-config/prettier"
```

A project with Prettier plugins uses a `.prettierrc.mjs` instead:

```js
import prettierConfig from '@meadowlark-software/typescript-config/prettier-config';

export default prettierConfig({ plugins: ['prettier-plugin-astro'] });
```
