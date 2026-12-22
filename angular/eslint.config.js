// @ts-check
// Foundation lints with the settings it publishes, straight from source, the messages bin among them.
module.exports = require('./projects/angular-config/eslint.js')({
    tsconfigRootDir: __dirname,
    prefix: 'mdl',
    javascriptFiles: ['projects/angular-config/*.mjs'],
});
