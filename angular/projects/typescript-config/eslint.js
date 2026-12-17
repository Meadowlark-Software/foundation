// @ts-check
const fs = require('node:fs');
const path = require('node:path');
const eslint = require('@eslint/js');
const globals = require('globals');
const { defineConfig } = require('eslint/config');
const tseslint = require('typescript-eslint');
const prettier = require('eslint-config-prettier/flat');

const TAKE_THE_TIME = 'Take the time from a clock the code is given, so a test can set it';

/**
 * The bans on reading the time or randomness from the environment, which a test cannot set.
 *
 * @param {string} timeMessage What to read the time from instead.
 */
function ambient(timeMessage) {
    return {
        properties: [
            { object: 'Date', property: 'now', message: timeMessage },
            { object: 'performance', property: 'now', message: timeMessage },
            { object: 'Math', property: 'random', message: 'Take randomness as a dependency' },
        ],
        syntax: [
            { selector: "NewExpression[callee.name='Date'][arguments.length=0]", message: timeMessage },
            { selector: "CallExpression[callee.name='Date']", message: timeMessage },
        ],
    };
}

/*
 * consistent-type-imports writes its fixes as separate statements but accepts `import { a, type B }`; these reject the
 * inline form, so a type-only import or export is a statement of its own, which the compiler erases whole.
 */
const SEPARATE_TYPE_IMPORTS = [
    {
        selector: "ImportDeclaration[importKind='value'] > ImportSpecifier[importKind='type']",
        message: 'Import types in a statement of their own: import type { X }',
    },
    {
        selector: "ExportNamedDeclaration[exportKind='value'] > ExportSpecifier[exportKind='type']",
        message: 'Export types in a statement of their own: export type { X }',
    },
];

/**
 * The configuration of the project's own JavaScript: ESLint's recommended rules and Node's globals. A `.cjs` file is
 * CommonJS, and so is a `.js` file unless `package.json` says `"type": "module"`.
 *
 * @param {string[]} files
 * @param {string} tsconfigRootDir
 * @returns {import('eslint').Linter.Config[]}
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
            // each inner list matches a file that matches all of its patterns: one of the project's files that is CommonJS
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
 * @param {object} options
 * @param {string} options.tsconfigRootDir The project's folder, which holds its `tsconfig.json`.
 * @param {string[]} [options.files] The files to lint as TypeScript. The default is `**\/*.ts`.
 * @param {string[]} [options.ignores] Additional files to ignore, such as generated code. `dist/`, `coverage/` and
 *     `node_modules/` are always ignored.
 * @param {string} [options.timeMessage] The message of the ban on reading the time, saying what to use instead.
 * @param {{ object?: string, property: string, message: string }[]} [options.restrictedProperties] Additional properties to ban.
 * @param {{ selector: string, message: string }[]} [options.restrictedSyntax] Additional AST selectors to ban.
 * @param {string[]} [options.javascriptFiles] The project's own JavaScript files, such as scripts, linted with ESLint's
 *     recommended rules and Node's globals, without the bans on reading the time. A `.cjs` file is CommonJS, and so is a
 *     `.js` file unless `package.json` says `"type": "module"`. The default is none.
 * @param {import('eslint').Linter.Config[]} [options.extensions] Additional configuration, applied after these and before
 *     Prettier's.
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
                // a string or number as a condition treats '' and 0 as missing, which is rarely what was meant
                '@typescript-eslint/strict-boolean-expressions': ['error', { allowString: false, allowNumber: false }],
                // a default arm would hide a new case of a union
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
            // test doubles use mocks and loosely typed fixtures; a spec runs as long as the cases of what it tests
            files: ['**/*.{spec,test}.{ts,tsx,mts,cts}'],
            rules: {
                'max-lines': 'off',
                '@typescript-eslint/no-unsafe-assignment': 'off',
                '@typescript-eslint/no-unsafe-member-access': 'off',
                '@typescript-eslint/no-unsafe-call': 'off',
                // a spec passes a fake for a class it cannot build, such as `{} as ActivatedRouteSnapshot`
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
