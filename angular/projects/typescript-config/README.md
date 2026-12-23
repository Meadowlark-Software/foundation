# @meadowlark-software/typescript-config

Provides shared strict compiler, lint, and format settings for Meadowlark TypeScript projects of any framework, such as
an Astro site. For an Angular client, use `@meadowlark-software/angular-config`, which builds on this package.

```bash
npm install --save-dev --save-exact @meadowlark-software/typescript-config
```

The project installs the peer dependencies, which include ESLint, typescript-eslint, and Prettier.

## TypeScript

The preset sets strict TypeScript for a bundler, with the types of the browser and the latest standard library. In
`tsconfig.json`:

```json
{ "extends": "@meadowlark-software/typescript-config/tsconfig.json", "compilerOptions": { "outDir": "./dist/out-tsc" } }
```

## ESLint

The preset adds these bans to typescript-eslint's strict and stylistic type-checked rules: reading the time or
randomness, `default` in an exhaustive switch over a union, files over 300 lines, unawaited promises, inline type
imports, and strings or numbers as conditions. In `eslint.config.js`:

```js
module.exports = require('@meadowlark-software/typescript-config')({
    tsconfigRootDir: __dirname,
    javascriptFiles: ['scripts/**/*.mjs', 'eslint.config.js'],
    restrictedSyntax: [
        { selector: "JSXAttribute[name.name='dangerouslySetInnerHTML']", message: 'Render text instead.' },
    ],
});
```

The options are documented in `eslint.js`. Add a ban with `restrictedProperties` or `restrictedSyntax`; adding it in an
extension replaces the shared bans.

## Prettier

The preset wraps at 160 columns with single quotes and four-space indents. In `.prettierrc.json`:

```json
"@meadowlark-software/typescript-config/prettier"
```

For a project with Prettier plugins, use a `.prettierrc.mjs` instead:

```js
import prettierConfig from '@meadowlark-software/typescript-config/prettier-config';

export default prettierConfig({ plugins: ['prettier-plugin-astro'] });
```
