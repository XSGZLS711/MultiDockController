// 拼出单文件的互动预览页。 node mkpage.mjs <symbols 目录> <out.html>
import fs from 'fs'; import path from 'path'; import { fileURLToPath } from 'url';
import { bgSvg, FAR, VIEW } from './bg.mjs';
const here = path.dirname(fileURLToPath(import.meta.url));
const [dir, out] = process.argv.slice(2);
const meta = JSON.parse(fs.readFileSync(path.join(dir, 'symbols.json')));
const SYMS = {}; for (const [n, fr] of Object.entries(meta.syms)) SYMS[n] = fr.map((f) => ({ x: +f.x.toFixed(3), y: +f.y.toFixed(3), w: +f.w.toFixed(3), h: +f.h.toFixed(3), u: 'data:image/png;base64,' + fs.readFileSync(path.join(dir, f.file)).toString('base64') }));
const strip = (s) => s.replace(/^import .*$/gm, '').replace(/^export /gm, '');
const art = strip(fs.readFileSync(path.join(here, 'art.mjs'), 'utf8')), rig = strip(fs.readFileSync(path.join(here, 'rig.mjs'), 'utf8'));
const bundle = `const Relay = (() => {\nconst { RINGS, ORB, PLATE, PHASES, NSEG } = (() => {\n${art}\nreturn { RINGS, ORB, PLATE, PHASES, NSEG };\n})();\n${rig}\nreturn { CLIPS, FPS, frame, pose, elements, nextClip, cutClip, STATES, EDGES };\n})();`;
let html = fs.readFileSync(path.join(here, 'page.src.html'), 'utf8');
html = html.replace('<!--BG-->', () => bgSvg()).replace('/*DATA*/', () => `const SYMS = ${JSON.stringify(SYMS)}; const FAR = ${JSON.stringify(FAR)}; const VIEW = ${JSON.stringify(VIEW)};`).replace('/*RIG*/', () => bundle);
fs.writeFileSync(out, html);
console.log(out, (html.length / 1024).toFixed(0) + ' KB');
