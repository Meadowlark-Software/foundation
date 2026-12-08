# @meadowlark-software/typescript-config

The strict compiler, lint and format settings every Meadowlark TypeScript project builds with, whatever its framework:
an Angular client through `@meadowlark-software/angular-config`, which builds on this, and a project of another
framework, such as an Astro site, or of none, directly.

Install it, pinned, with the tools it configures:

```bash
npm install --save-dev --save-exact @meadowlark-software/typescript-config
```

Its peer dependencies (`eslint`, `@eslint/js`, `typescript-eslint`, `eslint-config-prettier` and `prettier`) are the
project's own, at the versions it pins.

- **`tsconfig.json`**: strict TypeScript, for a bundler, with the browser's and the newest library's types.

  ```json
  { "extends": "@meadowlark-software/typescript-config/tsconfig.json", "compilerOptions": { "outDir": "./dist/out-tsc" } }
  ```

- **`eslint.config.js`**:

  ```js
  module.exports = require('@meadowlark-software/typescript-config')({ tsconfigRootDir: __dirname });
  ```

  Options: `files`, the files linted as TypeScript (`**/*.ts` unless set); `ignores`, more files to leave unlinted
  (`dist/`, `coverage/` and `node_modules/` already are); `timeMessage`, what reading the time says to use instead;
  `restrictedProperties`, more properties to ban; and `extensions`, a framework's own settings, applied after these and
  before Prettier's.

- **`.prettierrc.json`**:

  ```json
  "@meadowlark-software/typescript-config/prettier"
  ```

Beyond the strict and stylistic type-checked rules, the lint settings ban reading the time (`Date.now()`, `new Date()`,
`performance.now()`) or `Math.random` from the environment, which a test cannot set, a `default` arm on a switch over a
union, a file other than a spec or test (`*.spec.ts`, `*.test.tsx` and the like, also `.mts` and `.cts`) over 300
lines, an unawaited promise, and a string or number as a condition:
write `name !== ''` or `count !== 0`, since `''` and `0` are rarely meant as missing. Prettier wraps at 160 columns.
