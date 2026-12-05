// @ts-check
const eslint = require('@eslint/js');
const { defineConfig } = require('eslint/config');
const tseslint = require('typescript-eslint');
const angular = require('angular-eslint');
const prettier = require('eslint-config-prettier/flat');
// an ES module; require loads it in the Node versions the client builds with
const paraglide = require('@inlang/paraglide-js/eslint').default;

/*
 * tsconfig's lib is ESNext, so TypeScript knows methods newer than the browsers the build targets. Angular targets
 * Baseline "widely available" and does not polyfill library methods, so these would type-check, build and then fail in
 * an older browser. Take one off this list once the target includes it. Iterator helpers cannot be caught here.
 */
const NOT_YET_IN_TARGET = 'is newer than the browsers the build targets (Baseline widely available)';
const notYetInTarget = [
    ...[
        ['Object', 'groupBy'],
        ['Map', 'groupBy'],
        ['Promise', 'withResolvers'],
        ['Array', 'fromAsync'],
    ].map(([object, property]) => ({ object, property, message: `${object}.${property} ${NOT_YET_IN_TARGET}` })),
    ...[
        'union',
        'intersection',
        'difference',
        'symmetricDifference',
        'isSubsetOf',
        'isSupersetOf',
        'isDisjointFrom',
    ].map((property) => ({ property, message: `Set.prototype.${property} ${NOT_YET_IN_TARGET}` })),
];

// Only the clock's own implementation reads the time, with a suppression saying so.
const USE_CLOCK = 'Read the time from Clock in @meadowlark-software/angular; tests use provideFakeClock';
const ambient = [
    { object: 'Date', property: 'now', message: USE_CLOCK },
    { object: 'performance', property: 'now', message: USE_CLOCK },
    { object: 'Math', property: 'random', message: 'Take randomness as a dependency' },
];
const ambientSyntax = [
    { selector: "NewExpression[callee.name='Date'][arguments.length=0]", message: USE_CLOCK },
    { selector: "CallExpression[callee.name='Date']", message: USE_CLOCK },
];

/**
 * The lint settings every Angular client builds with, from its `eslint.config.js`:
 *
 *     module.exports = require('@meadowlark-software/angular-config')({ tsconfigRootDir: __dirname });
 *
 * @param {object} options
 * @param {string} options.tsconfigRootDir The client's folder, where its `tsconfig.json` is.
 * @param {string} [options.prefix] The prefix of the client's selectors; `app` unless it is a library.
 * @param {string[]} [options.ignores] More files to leave unlinted, such as other generated code.
 */
function angularConfig({ tsconfigRootDir, prefix = 'app', ignores = [] }) {
    return defineConfig([
        {
            // src/paraglide is compiled from messages/, and src/app/api is generated from the OpenAPI document
            ignores: [
                '.angular/**',
                'dist/**',
                'coverage/**',
                'node_modules/**',
                'src/paraglide/**',
                'src/app/api/**',
                ...ignores,
            ],
        },
        {
            files: ['**/*.ts'],
            extends: [
                eslint.configs.recommended,
                tseslint.configs.strictTypeChecked,
                tseslint.configs.stylisticTypeChecked,
                angular.configs.tsRecommended,
            ],
            processor: angular.processInlineTemplates,
            plugins: { paraglide },
            languageOptions: {
                parserOptions: {
                    projectService: true,
                    tsconfigRootDir,
                },
            },
            rules: {
                '@angular-eslint/directive-selector': ['error', { type: 'attribute', prefix, style: 'camelCase' }],
                '@angular-eslint/component-selector': ['error', { type: 'element', prefix, style: 'kebab-case' }],
                '@angular-eslint/prefer-inject': 'error',
                '@angular-eslint/prefer-signals': 'error',
                '@angular-eslint/prefer-on-push-component-change-detection': 'error',
                '@typescript-eslint/consistent-type-imports': ['error', { fixStyle: 'separate-type-imports' }],
                '@typescript-eslint/explicit-member-accessibility': ['error', { accessibility: 'no-public' }],
                '@typescript-eslint/no-extraneous-class': ['error', { allowWithDecorator: true }],
                '@typescript-eslint/no-floating-promises': 'error',
                '@typescript-eslint/restrict-template-expressions': ['error', { allowNumber: true }],
                '@typescript-eslint/strict-boolean-expressions': 'error',
                // a default arm would hide a new case of a union
                '@typescript-eslint/switch-exhaustiveness-check': [
                    'error',
                    { allowDefaultCaseForExhaustiveSwitch: false, considerDefaultExhaustiveForUnions: false },
                ],
                'max-lines': ['error', { max: 300 }],
                'no-restricted-properties': ['error', ...notYetInTarget, ...ambient],
                'no-restricted-syntax': ['error', ...ambientSyntax],
                // m[key]() keeps every message in the bundle and loses the typing
                'paraglide/no-dynamic-message-access': 'error',
            },
        },
        {
            // test doubles use mocks and loosely typed fixtures
            files: ['**/*.spec.ts'],
            rules: {
                '@typescript-eslint/no-unsafe-assignment': 'off',
                '@typescript-eslint/no-unsafe-member-access': 'off',
                '@typescript-eslint/no-unsafe-call': 'off',
                '@typescript-eslint/unbound-method': 'off',
                '@typescript-eslint/no-non-null-assertion': 'off',
            },
        },
        {
            files: ['**/*.html'],
            extends: [angular.configs.templateRecommended, angular.configs.templateAccessibility],
        },
        prettier,
    ]);
}

module.exports = angularConfig;
