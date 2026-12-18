import StyleDictionary from 'style-dictionary';
// Style Dictionary's CLI doesn't build an array of configs, so build each theme here: node build.mjs
import configs from './style-dictionary.config.mjs';
for (const c of configs) { const sd = new StyleDictionary(c); await sd.buildAllPlatforms(); }
