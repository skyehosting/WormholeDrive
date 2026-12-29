// Writes a shader with our own #include <Wormhole/...> files pasted in, so it needs no include lookup of ours in the game.
const fs = require('fs'), path = require('path');
const [from, to] = process.argv.slice(2);
const base = path.dirname(path.dirname(from)); // the Shaders folder
const text = fs.readFileSync(from, 'utf8').replace(/^#include <(Wormhole\/[^>]+)>\s*$/m, (_, file) =>
  `// ---- ${file}, pasted in by tools/inline_shader.js ----\n` + fs.readFileSync(path.join(base, file), 'utf8') + `// ---- end of ${file} ----\n`);
if (/#include <Wormhole\//.test(text)) throw new Error('an include of ours was left');
// (A file that differs in nothing but its line ends stays as it is: those of a checkout must not change what is kept.)
const plain = t => t.replace(/\r\n/g, '\n');
if (!fs.existsSync(to) || plain(fs.readFileSync(to, 'utf8')) !== plain(text)) {
  fs.mkdirSync(path.dirname(to), { recursive: true });
  fs.writeFileSync(to, text);
}
