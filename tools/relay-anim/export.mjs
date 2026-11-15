// 把全部动画段的每一帧导出成 JSON，给 pack_relay.py 写成游戏用的 kanim。 node export.mjs <out.json>
import fs from 'fs';
import { frame, CLIPS, FPS, pose, elements } from './rig.mjs';
const anims = [];
for (const [name, c] of Object.entries(CLIPS)) anims.push({ name, frames: Array.from({ length: c.n }, (_, f) => frame(name, f)) });
// 建造预览（place）和建造菜单图标（ui）：都是一帧静止画面
// 两个用同一个姿势（待命那样：光环浮着、灯球伸出来），蓝图看着就是图标上那座塔；造好以后再按实际状态播。
const ui = pose('on', 0); ui.hi = []; ui.waves = [];
// 蓝图只画光环的管子：霓虹那层换成黑底白线后是一圈带模糊的黑，会把管子的白线压灰。线一律实白，不带半透明。
anims.push({ name: 'place', frames: [elements(ui).filter((e) => !e.sym.startsWith('ringlit')).map((e) => ({ ...e, a: 1 }))] });
anims.push({ name: 'ui', frames: [elements(ui)] });
fs.writeFileSync(process.argv[2], JSON.stringify({ fps: FPS, anims }));
console.log(anims.map((a) => `${a.name}:${a.frames.length}`).join(' '));
