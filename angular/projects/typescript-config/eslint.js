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
 * Reading the time or randomness from the environment, which a test cannot set; only a clock's own implementation does,
 * with a suppression saying so.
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
 * The project's own JavaScript, such as its scripts and its `eslint.config.js`, with ESLint's recommended rules and
 * Node's globals. A `.cjs` file is CommonJS, and so is a `.js` one unless the project's `package.json` says
 * `"type": "module"`; the rest are ES modules.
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
 * The lint settings every TypeScript project builds with, whatever its framework, from its `eslint.config.js`:
 *
 *     module.exports = require('@meadowlark-software/typescript-config')({ tsconfigRootDir: __dirname });
 *
 * A framework's own settings package, such as `@meadowlark-software/angular-config`, builds on this one with
 * `extensions` and `restrictedProperties`. A project adds a ban with `restrictedProperties` or `restrictedSyntax`, never
 * with a block of its own that sets `no-restricted-properties` or `no-restricted-syntax`, which would replace these.
 *
 * @param {object} options
 * @param {string} options.tsconfigRootDir The project's folder, where its `tsconfig.json` is.
 * @param {string[]} [options.files] The files to lint as TypeScript; `**\/*.ts` unless set.
 * @param {string[]} [options.ignores] More files to leave unlinted, such as generated code.
 * @param {string} [options.timeMessage] What reading the time says to read it from instead.
 * @param {{ object?: string, property: string, message: string }[]} [options.restrictedProperties] More properties to ban.
 * @param {{ selector: string, message: string }[]} [options.restrictedSyntax] More syntax to ban, by AST selector.
 * @param {string[]} [options.javascriptFiles] The project's own JavaScript, such as scripts, to lint with ESLint's
 *     recommended rules and Node's globals, without the bans on reading the time; none unless set.
 * @param {import('eslint').Linter.Config[]} [options.extensions] More settings, applied after these and before Prettier's.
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
