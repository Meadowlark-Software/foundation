// @ts-check
const angular = require('angular-eslint');
const typescriptConfig = require('@meadowlark-software/typescript-config');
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
    ...['union', 'intersection', 'difference', 'symmetricDifference', 'isSubsetOf', 'isSupersetOf', 'isDisjointFrom'].map((property) => ({
        property,
        message: `Set.prototype.${property} ${NOT_YET_IN_TARGET}`,
    })),
];

// Only the clock's own implementation reads the time, with a suppression saying so.
const USE_CLOCK = 'Read the time from Clock in @meadowlark-software/angular; tests use provideFakeClock';

/**
 * Returns the ESLint configuration of an Angular client: `@meadowlark-software/typescript-config`'s, with Angular's
 * rules and templates and a ban on browser APIs newer than the build targets.
 *
 *     module.exports = require('@meadowlark-software/angular-config')({ tsconfigRootDir: __dirname });
 *
 * Add a ban with `restrictedProperties` or `restrictedSyntax`, never with a configuration block that sets
 * `no-restricted-properties` or `no-restricted-syntax`, which would replace the shared bans.
 *
 * @param {object} options
 * @param {string} options.tsconfigRootDir The client's folder, which holds its `tsconfig.json`.
 * @param {string} [options.prefix] The selector prefix. The default is `app`.
 * @param {string[]} [options.ignores] Additional files to ignore. Generated code in `src/paraglide/` and `src/app/api/`
 *     is always ignored, as are the files `@meadowlark-software/typescript-config` ignores.
 * @param {{ object?: string, property: string, message: string }[]} [options.restrictedProperties] Additional properties to ban.
 * @param {{ selector: string, message: string }[]} [options.restrictedSyntax] Additional AST selectors to ban.
 * @param {string[]} [options.javascriptFiles] The client's own JavaScript files, such as scripts, linted as
 *     `@meadowlark-software/typescript-config` lints them.
 * @param {import('eslint').Linter.Config[]} [options.extensions] Additional configuration, applied after Angular's and
 *     before Prettier's.
 * @returns The configuration.
 */
function angularConfig({ tsconfigRootDir, prefix = 'app', ignores = [], restrictedProperties = [], restrictedSyntax = [], javascriptFiles, extensions = [] }) {
    return typescriptConfig({
        tsconfigRootDir,
        // src/paraglide is compiled from messages/, and src/app/api is generated from the OpenAPI document
        ignores: ['.angular/**', 'src/paraglide/**', 'src/app/api/**', ...ignores],
        timeMessage: USE_CLOCK,
        restrictedProperties: [...restrictedProperties, ...notYetInTarget],
        restrictedSyntax,
        javascriptFiles,
        extensions: [
            {
                files: ['**/*.ts'],
                extends: [angular.configs.tsRecommended],
                processor: angular.processInlineTemplates,
                plugins: { paraglide },
                rules: {
                    '@angular-eslint/directive-selector': ['error', { type: 'attribute', prefix, style: 'camelCase' }],
                    '@angular-eslint/component-selector': ['error', { type: 'element', prefix, style: 'kebab-case' }],
                    '@angular-eslint/prefer-inject': 'error',
                    '@angular-eslint/prefer-signals': 'error',
                    '@angular-eslint/prefer-on-push-component-change-detection': 'error',
                    // m[key]() keeps every message in the bundle and loses the typing
                    'paraglide/no-dynamic-message-access': 'error',
                },
            },
            {
                files: ['**/*.html'],
                extends: [angular.configs.templateRecommended, angular.configs.templateAccessibility],
            },
            ...extensions,
        ],
    });
}

module.exports = angularConfig;
