// #102：控制器配置页上大肥鱼开关的头像（开 = 微笑睁眼，关 = 灰色闭眼）。
//   node avatar.mjs <输出目录> [--size 128]
// 出 agent_on.png、agent_off.png：圆形头像，浅蓝底（关：浅灰底）、深色描边，四角透明。拷到仓库的 assets/ 下，编进 dll。
// 只用 art.js、head_g13.js、head.js 画头（drawHairBack + drawHeadFront），不需要游戏数据。
import { createRequire } from 'node:module';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const here = path.dirname(fileURLToPath(import.meta.url));
const { chromium } = createRequire(import.meta.url)('playwright');
const args = process.argv.slice(2);
const outDir = args[0] || '.';
const si = args.indexOf('--size');
const SIZE = si >= 0 ? parseInt(args[si + 1]) : 128;

const browser = await chromium.launch();
const page = await browser.newPage();
page.on('pageerror', e => { console.error('[pageerror]', e.message); process.exitCode = 1; });
await page.setContent('<canvas id="cv"></canvas>');
for (const f of ['art.js', 'head_g13.js', 'head.js']) await page.addScriptTag({ path: path.join(here, f) });
fs.mkdirSync(outDir, { recursive: true });
const variants = {
  agent_on: { o: { mouth: 'smile', blush: 0.3 }, bg: '#cfe3f7', gray: false },
  agent_off: { o: { blink: 1, mouth: 'flat' }, bg: '#c9cad0', gray: true },
};
for (const [name, v] of Object.entries(variants)) {
  const url = await page.evaluate(([v, S]) => {
    // 先在 600×600 的画布上按 1.5 倍画头（和 render.mjs --head 的取景一样），再裁出脸周围一块缩到 S×S 的圆里。
    const src = document.createElement('canvas'); src.width = 600; src.height = 600;
    const x = src.getContext('2d');
    x.save(); x.translate(300, 420); x.scale(1.5, 1.5); drawHairBack(x); drawHeadFront(x, v.o); x.restore();
    const c = document.getElementById('cv'); c.width = S; c.height = S;
    const g = c.getContext('2d');
    const r = S / 2, ring = Math.max(2, S / 32);
    g.save(); g.beginPath(); g.arc(r, r, r - ring / 2, 0, Math.PI * 2); g.clip();
    g.fillStyle = v.bg; g.fillRect(0, 0, S, S);
    g.filter = v.gray ? 'grayscale(1)' : 'none';
    g.drawImage(src, 130, 110, 320, 320, 0, 0, S, S);
    g.restore();
    g.beginPath(); g.arc(r, r, r - ring / 2, 0, Math.PI * 2); g.lineWidth = ring; g.strokeStyle = '#1c1e26'; g.stroke();
    return c.toDataURL();
  }, [v, SIZE]);
  fs.writeFileSync(path.join(outDir, name + '.png'), Buffer.from(url.split(',')[1], 'base64'));
}
await browser.close();
console.log('avatar', SIZE, outDir);
