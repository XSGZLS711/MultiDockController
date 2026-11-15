// 自查用：把指定的帧画成一张对比图。 node sheet.mjs <symbols 目录> <out.png> clip:f,clip:f,... [--px 2] [--cols 6]
import { createRequire } from 'module'; import fs from 'fs'; import path from 'path';
import { frame, CLIPS } from './rig.mjs';
const require = createRequire(import.meta.url); const { chromium } = require('playwright');
const [dir, out, spec] = process.argv.slice(2);
const opt = (k, d) => { const i = process.argv.indexOf(k); return i > 0 ? +process.argv[i + 1] : d; };
const PX = opt('--px', 2), COLS = opt('--cols', 6);
const meta = JSON.parse(fs.readFileSync(path.join(dir, 'symbols.json')));
const imgs = {}; for (const [n, fr] of Object.entries(meta.syms)) imgs[n] = fr.map((f) => ({ ...f, url: 'data:image/png;base64,' + fs.readFileSync(path.join(dir, f.file)).toString('base64') }));
let list = [];
for (const s of spec.split(',')) { const [c, r] = s.split(':'); if (r === undefined || r === '*') for (let i = 0; i < CLIPS[c].n; i++) list.push([c, i]); else if (r.includes('/')) { const st = +r.split('/')[1]; for (let i = 0; i < CLIPS[c].n; i += st) list.push([c, i]); } else list.push([c, +r]); }
const cells = list.map(([c, f]) => ({ label: `${c} ${f}`, els: frame(c, f) }));
const VW = 300, VH = 400, X0 = -50, Y0 = -70;
const b = await chromium.launch(); const rows = Math.ceil(cells.length / COLS);
const p = await b.newPage({ viewport: { width: Math.round(COLS * VW * PX), height: Math.round(rows * VH * PX) } });
await p.setContent('<body style="margin:0;background:#2b3040"><canvas id="c"></canvas></body>');
await p.evaluate(async ({ imgs, cells, VW, VH, X0, Y0, PX, COLS, rows }) => {
  const c = document.getElementById('c'); c.width = COLS * VW * PX; c.height = rows * VH * PX; const g = c.getContext('2d');
  const bm = {}; for (const [n, fr] of Object.entries(imgs)) bm[n] = await Promise.all(fr.map((f) => new Promise((ok) => { const im = new Image(); im.onload = () => ok(im); im.src = f.url; })));
  g.fillStyle = '#2b3040'; g.fillRect(0, 0, c.width, c.height);
  cells.forEach((cell, i) => {
    const ox = (i % COLS) * VW * PX, oy = Math.floor(i / COLS) * VH * PX;
    g.setTransform(PX, 0, 0, PX, ox - X0 * PX, oy - Y0 * PX);
    g.globalAlpha = 1; g.fillStyle = '#1b1e28'; g.fillRect(-50, 300, 300, 30); g.strokeStyle = 'rgba(255,255,255,.12)'; g.lineWidth = 1; g.setLineDash([5, 5]); g.strokeRect(0, 0, 200, 300); g.setLineDash([]);
    for (const e of cell.els) { const f = imgs[e.sym][e.fr]; g.save(); g.transform(...e.m); g.globalAlpha = e.a; g.drawImage(bm[e.sym][e.fr], f.x, f.y, f.w, f.h); g.restore(); }
    g.globalAlpha = 1; g.fillStyle = '#cfd6e6'; g.font = '14px sans-serif'; g.fillText(cell.label, -44, -52);
  });
}, { imgs, cells, VW, VH, X0, Y0, PX, COLS, rows });
await p.screenshot({ path: out }); await b.close();
