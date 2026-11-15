// 用互动预览页一帧一帧出预览视频的画面。 node video.mjs <page.html> <帧目录> [--width 992]
import { createRequire } from 'module'; import fs from 'fs'; import path from 'path';
const require = createRequire(import.meta.url); const { chromium } = require('playwright');
const [page, out] = process.argv.slice(2); const wi = process.argv.indexOf('--width'); const WIDTH = wi > 0 ? +process.argv[wi + 1] : 992;
const HEIGHT = Math.round(WIDTH * 496 / 520 / 2) * 2;
fs.mkdirSync(out, { recursive: true });
// 剧本：去哪个状态、到了以后停多少帧、底下的字
const SCRIPT = [
  { to: 'off', hold: 36, cap: '断电：光环躺在底座上，灯球缩在塔尖里' },
  { to: 'on', hold: 150, cap: '通电：灯带充能，光环浮起来，灯球弹出点亮', cap2: '待命：每两秒往天上喊一声' },
  { to: 'working', hold: 192, cap: '有控制器接进来了', cap2: '中转中：光环对转，电波一圈接一圈，远处的星球有回应' },
  { to: 'on', hold: 60, cap: '中转结束，慢下来', cap2: '回到待命' },
  { to: 'nosky', hold: 180, cap: '头顶被盖住了', cap2: '看不见太空：电波撞到头顶，断成几截掉下来' },
  { to: 'on', hold: 60, cap: '头顶打开', cap2: '回到待命' },
  { to: 'off', hold: 50, cap: '断电：灯灭，光环掉回底座弹两下', cap2: '断电' },
];
const b = await chromium.launch();
const p = await b.newPage({ viewport: { width: WIDTH + 200, height: HEIGHT + 400 }, deviceScaleFactor: 1 });
await p.addInitScript(() => { window.__manual = true; });
await p.goto('file://' + path.resolve(page));
await p.addStyleTag({ content: `.wrap{max-width:none!important;padding:0!important} header,.side,.foot{display:none!important} .cols{display:block!important} .stage{width:${WIDTH}px!important;height:${HEIGHT}px!important;aspect-ratio:auto!important;border:0!important;border-radius:0!important} .cap{font-size:${Math.round(WIDTH * 0.031)}px!important;bottom:${Math.round(WIDTH * 0.026)}px!important;font-weight:600}` });
await p.waitForFunction(() => window.__relay && window.__relay.ready());
const el = await p.$('#stage');
let n = 0;
const shot = async () => { await p.evaluate(() => window.__relay.draw()); await el.screenshot({ path: path.join(out, `f${String(n++).padStart(4, '0')}.png`) }); };
for (const s of SCRIPT) {
  await p.evaluate(({ to, cap }) => { window.__relay.setTarget(to); window.__relay.cap(cap); }, s);
  let held = 0, arrived = false;
  for (let guard = 0; guard < 2000; guard++) {
    const st = await p.evaluate(() => window.__relay.get());
    if (!arrived && st.state === s.to && !st.going) { arrived = true; if (s.cap2) await p.evaluate((c) => window.__relay.cap(c), s.cap2); }
    await shot();
    if (arrived && ++held >= s.hold) { if (st.f === 0 || held > s.hold + 70) break; }   // 尽量在一圈的开头换状态
    await p.evaluate(() => window.__relay.advance());
  }
}
await b.close(); console.log(n, '帧', WIDTH + 'x' + HEIGHT);
