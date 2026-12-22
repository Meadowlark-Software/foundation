// @ts-check
const fs = require('node:fs');
const path = require('node:path');
const eslint = require('@eslint/js');
const globals = require('globals');
const { defineConfig } = require('eslint/config');
const tseslint = require('typescript-eslint');
const prettier = require('eslint-config-prettier/flat');

const TAKE_THE_TIME = 'Read the time from an injected clock, so a test can set it.';

/**
 * Returns the bans on reading the time or randomness from the environment, which a test cannot set.
 *
 * @param {string} timeMessage The message of the ban on reading the time.
 * @returns The properties and syntax to ban.
 */
function ambient(timeMessage) {
    return {
        properties: [
            { object: 'Date', property: 'now', message: timeMessage },
            { object: 'performance', property: 'now', message: timeMessage },
            { object: 'Math', property: 'random', message: 'Inject the source of randomness, so a test can set it.' },
        ],
        syntax: [
            { selector: "NewExpression[callee.name='Date'][arguments.length=0]", message: timeMessage },
            { selector: "CallExpression[callee.name='Date']", message: timeMessage },
        ],
    };
}

/*
 * consistent-type-imports writes its fixes as separate statements but accepts `import { a, type B }`. These selectors
 * reject the inline form, so the compiler erases a type-only import or export completely.
 */
const SEPARATE_TYPE_IMPORTS = [
    {
        selector: "ImportDeclaration[importKind='value'] > ImportSpecifier[importKind='type']",
        message: 'Import types in a separate statement: import type { X }.',
    },
    {
        selector: "ExportNamedDeclaration[exportKind='value'] > ExportSpecifier[exportKind='type']",
        message: 'Export types in a separate statement: export type { X }.',
    },
];

/**
 * Returns the configuration of the project's own JavaScript: ESLint's recommended rules and Node's globals. A `.cjs`
 * file is CommonJS, and so is a `.js` file unless `package.json` sets `"type": "module"`.
 *
 * @param {string[]} files The JavaScript files to lint.
 * @param {string} tsconfigRootDir The project's folder, which holds its `package.json`.
 * @returns {import('eslint').Linter.Config[]} The configuration.
 */
function javascript(files, tsconfigRootDir) {
    if (files.length === 0) {
        return [];
    }
    const manifest = path.join(tsconfigRootDir, 'package.json');
    const jsIsModule = fs.existsSync(manifest) && JSON.parse(fs.readFileSync(manifest, 'utf8')).type === 'module';
    const commonjs = jsIsModule ? ['**/*.cjs'] : ['**/*.cjs', '**/*.js'];
    return [
        {
            files,
            extends: [eslint.configs.recommended],
            languageOptions: { sourceType: 'module', globals: globals.nodeBuiltin },
        },
        {
            // An inner list matches a file that matches all its patterns: here, one of `files` that is CommonJS.
            files: files.flatMap((file) => commonjs.map((pattern) => [file, pattern])),
            languageOptions: { sourceType: 'commonjs', globals: globals.node },
        },
    ];
}

/**
 * Returns the ESLint configuration of a TypeScript project.
 *
 *     module.exports = require('@meadowlark-software/typescript-config')({ tsconfigRootDir: __dirname });
 *
 * Add a ban with `restrictedProperties` or `restrictedSyntax`, never with a configuration block that sets
 * `no-restricted-properties` or `no-restricted-syntax`, which would replace the shared bans.
 *
 * @param {object} options The options.
 * @param {string} options.tsconfigRootDir The project's folder, which holds its `tsconfig.json`.
 * @param {string[]} [options.files] The files to lint as TypeScript. The default is `**\/*.ts`.
 * @param {string[]} [options.ignores] Additional files to ignore, such as generated code. `dist/`, `coverage/`, and
 *     `node_modules/` are always ignored.
 * @param {string} [options.timeMessage] The message of the ban on reading the time, which says what to use instead.
 * @param {{ object?: string, property: string, message: string }[]} [options.restrictedProperties] Additional properties to ban.
 * @param {{ selector: string, message: string }[]} [options.restrictedSyntax] Additional AST selectors to ban.
 * @param {string[]} [options.javascriptFiles] The project's own JavaScript files, such as scripts, linted with ESLint's
 *     recommended rules and Node's globals, without the bans on reading the time. A `.cjs` file is CommonJS, and so is a
 *     `.js` file unless `package.json` sets `"type": "module"`. The default is none.
 * @param {import('eslint').Linter.Config[]} [options.extensions] Additional configuration, applied after the shared
 *     rules and before Prettier's.
 * @returns The configuration.
 */
function typescriptConfig({
    tsconfigRootDir,
    files = ['**/*.ts'],
    ignores = [],
    timeMessage = TAKE_THE_TIME,
    restrictedProperties = [],
    restrictedSyntax = [],
    javascriptFiles = [],
    extensions = [],
}) {
    const banned = ambient(timeMessage);
    return defineConfig([
        {
            ignores: ['dist/**', 'coverage/**', 'node_modules/**', ...ignores],
        },
        {
            files,
            extends: [eslint.configs.recommended, tseslint.configs.strictTypeChecked, tseslint.configs.stylisticTypeChecked],
            languageOptions: {
                parserOptions: {
                    projectService: true,
                    tsconfigRootDir,
                },
            },
            rules: {
                '@typescript-eslint/consistent-type-imports': ['error', { fixStyle: 'separate-type-imports' }],
                '@typescript-eslint/explicit-member-accessibility': ['error', { accessibility: 'no-public' }],
                '@typescript-eslint/no-extraneous-class': ['error', { allowWithDecorator: true }],
                '@typescript-eslint/no-floating-promises': 'error',
                '@typescript-eslint/restrict-template-expressions': ['error', { allowNumber: true }],
                // A string or number as a condition treats '' and 0 as missing, which is rarely intended.
                '@typescript-eslint/strict-boolean-expressions': ['error', { allowString: false, allowNumber: false }],
                // A default case would hide a new member of a union.
                '@typescript-eslint/switch-exhaustiveness-check': [
                    'error',
                    { allowDefaultCaseForExhaustiveSwitch: false, considerDefaultExhaustiveForUnions: false },
                ],
                'max-lines': ['error', { max: 300 }],
                'no-restricted-properties': ['error', ...restrictedProperties, ...banned.properties],
                'no-restricted-syntax': ['error', ...restrictedSyntax, ...banned.syntax, ...SEPARATE_TYPE_IMPORTS],
            },
        },
        {
            // Specs use mocks and loosely typed fixtures, and are as long as their cases require.
            files: ['**/*.{spec,test}.{ts,tsx,mts,cts}'],
            rules: {
                'max-lines': 'off',
                '@typescript-eslint/no-unsafe-assignment': 'off',
                '@typescript-eslint/no-unsafe-member-access': 'off',
                '@typescript-eslint/no-unsafe-call': 'off',
                // A spec passes a fake for a class it cannot construct, such as `{} as ActivatedRouteSnapshot`.
                '@typescript-eslint/no-unsafe-class-instance-assignment': 'off',
                '@typescript-eslint/unbound-method': 'off',
                '@typescript-eslint/no-non-null-assertion': 'off',
            },
        },
        ...javascript(javascriptFiles, tsconfigRootDir),
        ...extensions,
        prettier,
    ]);
}

module.exports = typescriptConfig;
