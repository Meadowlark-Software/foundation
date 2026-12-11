# @meadowlark-software/angular-config

The compiler, lint and format settings every Meadowlark Angular client builds with, so they are the same in every
repository and change in one place: those of `@meadowlark-software/typescript-config`, which it depends on, with
Angular's own.

Install it, pinned, with the tools it configures:

```bash
npm install --save-dev --save-exact @meadowlark-software/angular-config
```

Its peer dependencies (`eslint`, `@eslint/js`, `typescript-eslint`, `angular-eslint`, `eslint-config-prettier`,
`prettier` and `@inlang/paraglide-js`) are the client's own, at the versions it pins.

- **`tsconfig.json`**: strict TypeScript and strict Angular templates.

  ```json
  { "extends": "@meadowlark-software/angular-config/tsconfig.json", "compilerOptions": { "outDir": "./dist/out-tsc" } }
  ```

- **`eslint.config.js`**:

  ```js
  module.exports = require('@meadowlark-software/angular-config')({ tsconfigRootDir: __dirname });
  ```

  Options: `prefix`, the selector prefix (`app` unless set); `ignores`, more files to leave unlinted; and
  `restrictedProperties` and `restrictedSyntax`, more properties and AST selectors to ban; `javascriptFiles`, the
  client's own scripts, linted as `@meadowlark-software/typescript-config` lints them; and `extensions`, more settings
  applied after Angular's, such as a rule turned off for one folder. Generated code in
  `src/paraglide/` and `src/app/api/` is already left out. Add a ban through these two options, never through a block
  of your own that sets `no-restricted-properties` or `no-restricted-syntax`: ESLint lets the later block replace the
  rule's whole list, so the shared bans would be lost.

- **`.prettierrc.json`**:

  ```json
  "@meadowlark-software/angular-config/prettier"
  ```

Beyond the recommended rules, the lint settings ban browser APIs newer than Angular's target browsers, reading the time
anywhere but `Clock` from `@meadowlark-software/angular`, `Math.random`, a `default` arm on a switch over a union, a
file other than a spec over 300 lines, a message looked up by a computed key, an inline type specifier
(`import { a, type B }`: write `import type { B }` on its own), and a string or number as a condition:
write `name !== ''` or `count !== 0`, since `''` and `0` are rarely meant as missing. Prettier wraps at 160 columns.
