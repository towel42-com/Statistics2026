/** @type {import('eslint').Linter.Config[]} */
const stylistic = require('@stylistic/eslint-plugin');

module.exports = [
  {
    files: ['Pages/**/*.js', 'Configuration/**/*.js'],
    plugins: {
      '@stylistic': stylistic
    },
    rules: {
      '@stylistic/quotes': ['error', 'single', { avoidEscape: true, allowTemplateLiterals: 'always' }],
      'no-template-curly-in-string': 'error'
    }
  }
];
