// @ts-check
const eslint = require('@eslint/js');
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

/**
 * The lint settings every TypeScript project builds with, whatever its framework, from its `eslint.config.js`:
 *
 *     module.exports = require('@meadowlark-software/typescript-config')({ tsconfigRootDir: __dirname });
 *
 * A framework's own settings package, such as `@meadowlark-software/angular-config`, builds on this one with
 * `extensions` and `restrictedProperties`.
 *
 * @param {object} options
 * @param {string} options.tsconfigRootDir The project's folder, where its `tsconfig.json` is.
 * @param {string[]} [options.files] The files to lint as TypeScript; `**\/*.ts` unless set.
 * @param {string[]} [options.ignores] More files to leave unlinted, such as generated code.
 * @param {string} [options.timeMessage] What reading the time says to read it from instead.
 * @param {{ object?: string, property: string, message: string }[]} [options.restrictedProperties] More properties to ban.
 * @param {import('eslint').Linter.Config[]} [options.extensions] More settings, applied after these and before Prettier's.
 */
function typescriptConfig({ tsconfigRootDir, files = ['**/*.ts'], ignores = [], timeMessage = TAKE_THE_TIME, restrictedProperties = [], extensions = [] }) {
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
                'no-restricted-syntax': ['error', ...banned.syntax],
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
                '@typescript-eslint/unbound-method': 'off',
                '@typescript-eslint/no-non-null-assertion': 'off',
            },
        },
        ...extensions,
        prettier,
    ]);
}

module.exports = typescriptConfig;
