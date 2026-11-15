// 把全部动画段的每一帧导出成 JSON，给 pack_relay.py 写成游戏用的 kanim。 node export.mjs <out.json>
import fs from 'fs';
import { frame, CLIPS, FPS, pose, elements } from './rig.mjs';
const anims = [];
for (const [name, c] of Object.entries(CLIPS)) anims.push({ name, frames: Array.from({ length: c.n }, (_, f) => frame(name, f)) });
// 建造预览（place）和建造菜单图标（ui）：都是一帧静止画面
anims.push({ name: 'place', frames: [frame('off', 0)] });
const ui = pose('on', 0); ui.hi = []; ui.waves = [];
anims.push({ name: 'ui', frames: [elements(ui)] });
fs.writeFileSync(process.argv[2], JSON.stringify({ fps: FPS, anims }));
console.log(anims.map((a) => `${a.name}:${a.frames.length}`).join(' '));
