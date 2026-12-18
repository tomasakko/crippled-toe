// Style Dictionary's CLI doesn't build an array of configs, so build each one here: node build.mjs
import StyleDictionary from 'style-dictionary';
import configs from './style-dictionary.config.mjs';
for (const c of configs) {
  const sd = new StyleDictionary({ ...c, log: { verbosity: 'silent', warnings: 'disabled' } });
  await sd.buildAllPlatforms();
}
console.log('Built', configs.length, 'token sets into build/');
