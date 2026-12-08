// @ts-check
const shared = require('./prettier.json');

/**
 * The format settings, with the project's Prettier plugins, from its `.prettierrc.mjs`:
 *
 *     import prettierConfig from '@meadowlark-software/typescript-config/prettier.js';
 *     export default prettierConfig({ plugins: ['prettier-plugin-astro'] });
 *
 * A project without plugins references `@meadowlark-software/typescript-config/prettier` instead.
 *
 * @param {object} [options]
 * @param {string[]} [options.plugins] The Prettier plugins to load, such as `prettier-plugin-astro`.
 * @returns {import('prettier').Config}
 */
function prettierConfig({ plugins = [] } = {}) {
    return { ...shared, plugins };
}

module.exports = prettierConfig;
