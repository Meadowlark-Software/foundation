// @ts-check
const angular = require('angular-eslint');
const typescriptConfig = require('@meadowlark-software/typescript-config');
// This is an ES module, which require can load in the Node versions the client builds with.
const paraglide = require('@inlang/paraglide-js/eslint').default;

/*
 * Angular targets Baseline "widely available" browsers and does not polyfill library methods. The tsconfig's lib is
 * ESNext, so these newer methods type-check and build, then fail in an older browser. Remove a method from this list
 * once the target includes it. The list cannot cover iterator helpers.
 */
const NOT_YET_IN_TARGET = 'is newer than the browsers the build targets (Baseline widely available).';
const notYetInTarget = [
    ...[
        ['Object', 'groupBy'],
        ['Map', 'groupBy'],
        ['Promise', 'withResolvers'],
        ['Array', 'fromAsync'],
        ['URL', 'parse'],
    ].map(([object, property]) => ({ object, property, message: `${object}.${property} ${NOT_YET_IN_TARGET}` })),
    ...['union', 'intersection', 'difference', 'symmetricDifference', 'isSubsetOf', 'isSupersetOf', 'isDisjointFrom'].map((property) => ({
        property,
        message: `Set.prototype.${property} ${NOT_YET_IN_TARGET}`,
    })),
];

// Only the implementation of Clock reads the time, and it suppresses this rule.
const USE_CLOCK = 'Read the time from Clock in @meadowlark-software/angular. In tests, use provideFakeClock.';

/**
 * Returns the ESLint configuration of an Angular client. It adds Angular's rules, for code and templates, and a ban on
 * browser APIs newer than the build targets to the configuration of `@meadowlark-software/typescript-config`.
 *
 *     module.exports = require('@meadowlark-software/angular-config')({ tsconfigRootDir: __dirname });
 *
 * Add a ban with `restrictedProperties` or `restrictedSyntax`, never with a configuration block that sets
 * `no-restricted-properties` or `no-restricted-syntax`, which would replace the shared bans.
 *
 * @param {object} options The options.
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
        // src/paraglide is compiled from messages/, and src/app/api is generated from the OpenAPI document.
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
                    // Calling m[key]() keeps every message in the bundle and loses type checking.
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
