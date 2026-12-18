// One build per theme (Style Dictionary v5). Run: npm i -D style-dictionary@5 && node build.mjs
const themes = ['grey', 'bordeaux', 'dark-blue'];

export default themes.map((theme) => ({
  source: ['tokens/base.tokens.json', `tokens/themes/${theme}.tokens.json`],
  platforms: {
    // Angular (Dragon These Dungeons): CSS custom properties; grey on :root, others on html[data-theme].
    css: {
      transformGroup: 'css',
      buildPath: 'build/css/',
      files: [{
        destination: `${theme}.css`,
        format: 'css/variables',
        options: { selector: theme === 'grey' ? ':root' : `html[data-theme='${theme}']`, outputReferences: true },
      }],
    },
    scss: {
      transformGroup: 'scss',
      buildPath: 'build/scss/',
      files: [{ destination: `_${theme}.scss`, format: 'scss/variables' }],
    },
    // Flutter (Crippled Toe): Dart constants, wrapped by a ThemeExtension in the app.
    flutter: {
      transformGroup: 'flutter',
      buildPath: 'build/dart/',
      files: [{ destination: `tokens_${theme.replace('-', '_')}.dart`, format: 'flutter/class.dart', options: { className: `Tokens${theme === 'grey' ? 'Grey' : theme === 'bordeaux' ? 'Bordeaux' : 'DarkBlue'}` } }],
    },
  },
}));
