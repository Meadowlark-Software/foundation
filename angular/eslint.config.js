// @ts-check
// Foundation lints itself, including the messages command, with the source of the settings it publishes.
module.exports = require('./projects/angular-config/eslint.js')({
    tsconfigRootDir: __dirname,
    prefix: 'mdl',
    javascriptFiles: ['projects/angular-config/*.mjs'],
});
