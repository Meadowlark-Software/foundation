// @ts-check
/** @type {import('prettier').Config} */
const shared = require('./prettier.json');

/**
 * Returns the Prettier configuration with the project's plugins, for a `.prettierrc.mjs`.
 *
 *     import prettierConfig from '@meadowlark-software/typescript-config/prettier-config';
 *     export default prettierConfig({ plugins: ['prettier-plugin-astro'] });
 *
 * A project without plugins uses `@meadowlark-software/typescript-config/prettier` instead.
 *
 * @param {object} [options] The options.
 * @param {string[]} [options.plugins] The Prettier plugins to load, such as `prettier-plugin-astro`.
 * @returns {import('prettier').Config} The configuration.
 */
function prettierConfig({ plugins = [] } = {}) {
    return { ...shared, plugins: [...(shared.plugins ?? []), ...plugins] };
}

module.exports = prettierConfig;
