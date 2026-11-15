// 把 art.mjs 的每个部件帧用无头 Chromium 画成透明 PNG（裁掉透明边），写出 symbols.json。
//   node build.mjs <输出目录> [--scale 3] [--blueprint]   （--blueprint：画成蓝图形态的线稿，给 place 用）
import { createRequire } from 'module';
import fs from 'fs'; import path from 'path';
import { symbols, DEFS as DEFS0, blueprint } from './art.mjs';
const require = createRequire(import.meta.url);
const { chromium } = require('playwright');
const out = process.argv[2]; const si = process.argv.indexOf('--scale'); const SCALE = si > 0 ? +process.argv[si + 1] : 3;
fs.mkdirSync(path.join(out, 'png'), { recursive: true });
const BP = process.argv.includes('--blueprint'); const DEFS = BP ? blueprint(DEFS0) : DEFS0;
const syms = symbols(); if (BP) for (const s of syms) for (const f of s.frames) f.svg = blueprint(f.svg);
const jobs = [];
for (const s of syms) s.frames.forEach((f, i) => jobs.push({ name: s.name, i, box: f.box, svg: `<svg xmlns="http://www.w3.org/2000/svg" width="${f.box[2] * SCALE}" height="${f.box[3] * SCALE}" viewBox="${f.box.join(' ')}"><defs>${DEFS}</defs><g filter="url(#wob)">${f.svg}</g></svg>` }));
const b = await chromium.launch(); const p = await b.newPage();
const res = await p.evaluate(async ({ jobs, SCALE }) => {
  const outp = [];
  for (const j of jobs) {
    const img = new Image();
    await new Promise((ok, no) => { img.onload = ok; img.onerror = no; img.src = 'data:image/svg+xml;charset=utf-8,' + encodeURIComponent(j.svg); });
    const c = document.createElement('canvas'); c.width = img.width; c.height = img.height; const g = c.getContext('2d'); g.drawImage(img, 0, 0);
    const d = g.getImageData(0, 0, c.width, c.height).data; let x0 = c.width, y0 = c.height, x1 = -1, y1 = -1;
    for (let y = 0; y < c.height; y++) for (let x = 0; x < c.width; x++) if (d[(y * c.width + x) * 4 + 3] > 2) { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; }
    x0 = Math.max(0, x0 - 2); y0 = Math.max(0, y0 - 2); x1 = Math.min(c.width - 1, x1 + 2); y1 = Math.min(c.height - 1, y1 + 2);
    const t = document.createElement('canvas'); t.width = x1 - x0 + 1; t.height = y1 - y0 + 1; t.getContext('2d').drawImage(c, -x0, -y0);
    outp.push({ name: j.name, i: j.i, x: j.box[0] + x0 / SCALE, y: j.box[1] + y0 / SCALE, w: t.width / SCALE, h: t.height / SCALE, pw: t.width, ph: t.height, url: t.toDataURL('image/png') });
  }
  return outp;
}, { jobs, SCALE });
await b.close();
const table = {}; let px = 0, bytes = 0;
for (const r of res) {
  const file = `png/${r.name}_${r.i}.png`; const buf = Buffer.from(r.url.split(',')[1], 'base64'); fs.writeFileSync(path.join(out, file), buf);
  (table[r.name] ||= [])[r.i] = { x: r.x, y: r.y, w: r.w, h: r.h, pw: r.pw, ph: r.ph, file };
  px += r.pw * r.ph; bytes += buf.length;
}
fs.writeFileSync(path.join(out, 'symbols.json'), JSON.stringify({ scale: SCALE, syms: table }));
console.log(`${Object.keys(table).length} 个部件 ${res.length} 帧  ${(px / 1e6).toFixed(2)} M 像素  png 共 ${(bytes / 1024).toFixed(0)} KB`);
