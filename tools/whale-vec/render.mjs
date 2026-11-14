// 用无头浏览器把啾啾画出来。
//   node render.mjs frames <outDir> [--scale 4] [--from 0 --to 345]      整片逐帧 PNG
//   node render.mjs stills <outDir> <clip:frame,...> [--scale 4] [--nobg] [--zoom]   指定帧
// 需要的数据（不进仓库）：WHALE_VEC_DATA 目录里的 skeleton.json 和 symbols/*.png
import { createRequire } from 'node:module';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const { chromium } = createRequire(import.meta.url)('playwright');
const DATA = process.env.WHALE_VEC_DATA || '/mnt/project-files/multidock-controller/vec/data/';
const args = process.argv.slice(2);
const mode = args[0], outDir = args[1];
const opt = (k, d) => { const i = args.indexOf('--' + k); return i >= 0 ? args[i + 1] : d; };
const flag = k => args.includes('--' + k);
const K = parseFloat(opt('scale', '4'));

const b64 = f => 'data:image/png;base64,' + fs.readFileSync(path.join(DATA, 'symbols', f)).toString('base64');
const images = { back: b64('bld_back.png'), back_working: b64('bld_back_working.png'), front: b64('bld_front.png'), bld_helmet: b64('bld_helmet.png'), helmet: b64('helmet_int_2.png'), spring: b64('spring2_1.png') };
const sk = JSON.parse(fs.readFileSync(path.join(DATA, 'skeleton.json'), 'utf8'));

const browser = await chromium.launch();
const page = await browser.newPage();
page.on('console', m => console.log('[page]', m.text()));
page.on('pageerror', e => { console.error('[pageerror]', e.message); process.exitCode = 1; });
await page.setContent('<canvas id="cv"></canvas>');
// --flat：不画暗部、不加粗外轮廓（以前的平涂画法，对比用）
if (flag('flat')) await page.evaluate(() => { globalThis.NO_SHADE = true; });
await page.addScriptTag({ path: path.join(here, 'art.js') });
await page.addScriptTag({ path: path.join(here, 'head_g13.js') });
await page.addScriptTag({ path: path.join(here, 'hands_g7.js') });
await page.addScriptTag({ path: path.join(here, 'head.js') });
await page.addScriptTag({ path: path.join(here, 'rig.js') });
await page.addScriptTag({ path: path.join(here, 'life.js') });
await page.addScriptTag({ path: path.join(here, 'flow.js') });
await page.addScriptTag({ path: path.join(here, 'acts.js') });
await page.addScriptTag({ path: path.join(here, 'eat.js') });
// 原版吃东西的关节数据（eat_convert.py 生成），常驻流程里吃米团那一段用
const eatPath = path.join(DATA, 'eat_skeleton.json');
const eat = fs.existsSync(eatPath) ? JSON.parse(fs.readFileSync(eatPath, 'utf8')) : null;
const total = await page.evaluate(([s, im, m, e]) => setup(s, im, m, e), [sk, images, mode === 'game' ? 'game' : flag('flow') ? (opt('flow', '') === 'eatdbg' ? 'eatdbg' : 'flow') : '', eat]);
const seq = await page.evaluate(() => SEQ.map(e => ({ clip: e.clip, f: e.f, cap: e.cap || '', tag: e.tag || '' })));
fs.mkdirSync(outDir, { recursive: true });

const fullView = { K, W: Math.round(294 * K), H: Math.round(307 * K), ox: 164 * K, oy: 293 * K, bg: !flag('nobg'), bgColor: flag('nobg') ? '#8a8f9c' : '#3a3d4a' };
const save = async (gi, view, name) => {
  const url = await page.evaluate(([g, v]) => renderFrame(g, v), [gi, view]);
  fs.writeFileSync(path.join(outDir, name), Buffer.from(url.split(',')[1], 'base64'));
};

if (mode === 'frames') {
  const from = parseInt(opt('from', '0')), to = parseInt(opt('to', String(total - 1)));
  for (let gi = from; gi <= to; gi++) await save(gi, fullView, `f${String(gi).padStart(4, '0')}.png`);
  fs.writeFileSync(path.join(outDir, 'caps.json'), JSON.stringify(seq.map(e => e.cap)));
  fs.writeFileSync(path.join(outDir, 'tags.json'), JSON.stringify(seq.map(e => e.tag || '')));
  console.log('frames', from, to);
} else if (mode === 'stills') {
  const list = args[2].split(',').map(s => { const [c, f] = s.split(':'); return /^\d+$/.test(c) && f === undefined ? parseInt(c) : seq.findIndex(q => q.clip === c && q.f === parseInt(f)); });
  const nameOf = gi => flag('flow') ? `g${String(gi).padStart(4, '0')}.png` : `s_${seq[gi].clip.replace('working_', '')}_${String(seq[gi].f).padStart(2, '0')}.png`;
  for (const gi of list) {
    let view = fullView;
    if (flag('zoom')) {
      // 以头的位置为中心放大看角色
      // --head：只看头（调脸的时候用）
      const P = await page.evaluate(([g, hd]) => { const s = frameSk(g); if (s.none) return { x: 71, y: -230 }; if (hd) return ap(headXf(s, 0), 0, -88); return { x: (s.head.P.x + s.hips.x) / 2, y: (s.head.P.y - 60 + s.hips.y + 60) / 2 }; }, [gi, flag('head')]);
      // --zc x,y：改成以角色坐标里的这一点为中心（调身体细节的时候用）
      if (opt('zc', '')) { const [zx, zy] = opt('zc', '').split(',').map(Number); P.x = zx; P.y = zy; }
      const W = Math.round(parseFloat(opt('zw', '230')) * K), H = Math.round(parseFloat(opt('zh', '250')) * K);
      view = { K, W, H, ox: W / 2 - P.x / 2 * K, oy: H / 2 - P.y / 2 * K, bg: !flag('nobg'), bgColor: flag('nobg') ? '#8a8f9c' : '#3a3d4a' };
    }
    await save(gi, view, nameOf(gi));
  }
  console.log('stills', list.join(','));
}
else if (mode === 'game') {
  // 导出给游戏：每帧透明底、裁到内容，戴头盔的帧分「头盔下面」「头盔上面」两层；frames.json 记每帧的位置和头盔、弹簧的变换。
  // 之后用 pack_kanim.py 拼图集、写 kanim。--scale 是每个「建筑像素」出几个像素（1 = 和原版一样清楚，原版图集是 0.5 像素 / 单位）
  const pad = Math.round(24 * K), view = { K, W: Math.round(294 * K) + pad * 2, H: Math.round(307 * K) + pad * 2, ox: 164 * K + pad, oy: 293 * K + pad, bg: false, game: true };
  const info = await page.evaluate(() => SEQ.map((e, gi) => gameInfo(gi)));
  const out = [], count = {};
  for (let gi = 0; gi < total; gi++) {
    const it = info[gi]; if (!it.tag) { await page.evaluate(g => { advance(g); }, gi); continue; }
    const idx = count[it.tag] = (count[it.tag] || 0) + 1, rec = { tag: it.tag, i: idx - 1, helmet: it.helmet || null, spring: it.spring || null, layers: {} };
    for (const part of it.helmet ? ['below', 'above'] : ['below']) {
      const r = await page.evaluate(([g, v]) => renderGame(g, v), [gi, Object.assign({ part }, view)]);
      if (!r) continue;
      const file = `${it.tag}_${String(idx - 1).padStart(3, '0')}_${part}.png`;
      fs.writeFileSync(path.join(outDir, file), Buffer.from(r.url.split(',')[1], 'base64'));
      // 位置换成动画单位（原点 = 建筑原点，y 向下）：裁出来那块的左上角和大小
      rec.layers[part] = { file, x: (r.x - view.ox) * 2 / K, y: (r.y - view.oy) * 2 / K, w: r.w * 2 / K, h: r.h * 2 / K, pw: r.w, ph: r.h };
    }
    out.push(rec);
  }
  fs.writeFileSync(path.join(outDir, 'frames.json'), JSON.stringify({ scale: K, frames: out }));
  console.log('game', out.length, JSON.stringify(count));
}
await browser.close();
