/**
 * Violet stylelint config.
 *
 * Enforces ADR-004 review rule #1 via a scoped override: raw color
 * literals (#hex, rgb(), hsl()) are only legal inside the token layer
 * (src/styles/tokens.css). Any color value anywhere else must be
 * expressed via a var(--*) reference.
 */
module.exports = {
  extends: ['stylelint-config-standard'],
  rules: {
    'selector-class-pattern': null,
    'custom-property-pattern': null,
    'no-descending-specificity': null,
    // ADR-004: no raw color literals outside tokens.css.
    'color-no-hex': true,
    'color-named': 'never',
    'function-disallowed-list': ['rgb', 'rgba', 'hsl', 'hsla'],
  },
  overrides: [
    {
      // Token file is the single source of truth — it may declare oklch,
      // fallback hex/rgb, and any named colors the browser ships. Proper
      // font identifiers (Georgia, Menlo, SFMono-Regular) are case-sensitive
      // in the wild even though CSS treats them insensitively.
      files: ['src/styles/tokens.css'],
      rules: {
        'color-no-hex': null,
        'color-named': null,
        'function-disallowed-list': null,
        'value-keyword-case': null,
      },
    },
  ],
  ignoreFiles: ['dist/**', 'dev-dist/**', 'node_modules/**'],
}
