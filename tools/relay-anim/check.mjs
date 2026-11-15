// 自查：过渡段的最后一帧接到下一段第 0 帧、循环段的最后一帧接回第 0 帧时，每个部件挪了多少（太大就是会跳）。
import { frame, CLIPS } from './rig.mjs';
const pairs = [['on_pre', 'on'], ['on', 'on'], ['on', 'on_pst'], ['on_pst', 'off'], ['on', 'working_pre'], ['working_pre', 'working_loop'], ['working_loop', 'working_loop'], ['working_loop', 'working_pst'], ['working_pst', 'on'], ['on', 'nosky_pre'], ['nosky_pre', 'nosky'], ['nosky', 'nosky'], ['nosky', 'nosky_pst'], ['nosky_pst', 'on'], ['off', 'on_pre'], ['nosky', 'nosky_off'], ['nosky_off', 'off']];
const key = (e) => e.sym.replace(/lit/, 'lit');
function delta(A, B) {
  let worst = 0, who = '';
  const idx = (L) => { const m = {}; for (const e of L) (m[e.sym] ||= []).push(e); return m; };
  const a = idx(A), b = idx(B);
  for (const s of new Set([...Object.keys(a), ...Object.keys(b)])) {
    const la = a[s] || [], lb = b[s] || [];
    for (let i = 0; i < Math.max(la.length, lb.length); i++) {
      const x = la[i], y = lb[i]; let d;
      if (!x || !y) d = (x || y).a * 20;
      else d = Math.max(Math.abs(x.m[4] - y.m[4]), Math.abs(x.m[5] - y.m[5]), 60 * Math.abs(x.m[0] - y.m[0]), 60 * Math.abs(x.m[3] - y.m[3]), 60 * Math.abs(x.m[1] - y.m[1]), 20 * Math.abs(x.a - y.a));
      if (d > worst) { worst = d; who = s; }
    }
  }
  return [worst, who];
}
for (const [a, b] of pairs) {
  const n = CLIPS[a].n;
  const [d1, w1] = delta(frame(a, n - 2), frame(a, n - 1)), [d2, w2] = delta(frame(a, n - 1), frame(b, 0)), [d3, w3] = delta(frame(b, 0), frame(b, Math.min(1, CLIPS[b].n - 1)));
  console.log(`${a.padEnd(13)}→ ${b.padEnd(13)} 前一步 ${d1.toFixed(1).padStart(5)} ${w1.padEnd(16)} 接缝 ${d2.toFixed(1).padStart(5)} ${w2.padEnd(16)} 后一步 ${d3.toFixed(1).padStart(5)} ${w3}`);
}
let mx = 0; for (const c of Object.keys(CLIPS)) for (let f = 0; f < CLIPS[c].n; f++) mx = Math.max(mx, frame(c, f).length);
console.log('一帧最多', mx, '个部件');
