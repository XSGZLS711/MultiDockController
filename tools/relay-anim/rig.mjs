// 信号中转站的动画：每段动画的每一帧 = 一串「部件 + 第几帧 + 仿射变换 + 透明度」，从后往前叠。
// 30 帧/秒。循环段首尾相接；过渡段的首尾正好是相邻循环段的第 0 帧，所以游戏里用 Queue 接起来不会跳。
//   off ──on_pre──▶ on ──working_pre──▶ working_loop ──working_pst──▶ on ──on_pst──▶ off
//                   on ──nosky_pre───▶ nosky ─────────nosky_pst───▶ on
// 断电不等：不管正播到哪，立刻切到关机段（亮着的用 on_pst，看不见太空那个样子用 nosky_off）。
import { RINGS, ORB, PLATE, PHASES, NSEG } from './art.mjs';

export const FPS = 30;
export const CLIPS = {
  off: { n: 1, loop: true }, on_pre: { n: 50 }, on: { n: 60, loop: true }, on_pst: { n: 42 },
  working_pre: { n: 18 }, working_loop: { n: 48, loop: true }, working_pst: { n: 26 },
  nosky_pre: { n: 16 }, nosky: { n: 60, loop: true }, nosky_pst: { n: 14 }, nosky_off: { n: 36 },
};

// ───── 小工具 ─────
const PI = Math.PI, sin = Math.sin, cos = Math.cos, exp = Math.exp;
const clamp = (x, a = 0, b = 1) => Math.max(a, Math.min(b, x));
const lerp = (a, b, t) => a + (b - a) * t;
const smooth = (t) => { t = clamp(t); return t * t * (3 - 2 * t); };
const outCubic = (t) => 1 - Math.pow(1 - clamp(t), 3);
const inQuad = (t) => clamp(t) * clamp(t);
const outBack = (t, s = 1.70158) => { t = clamp(t) - 1; return 1 + (s + 1) * t * t * t + s * t * t; };
const outElastic = (t) => { t = clamp(t); return t === 0 || t === 1 ? t : Math.pow(2, -9 * t) * sin((t * 9 - 0.75) * (2 * PI) / 3.2) + 1; };
const at = (arr, i, last) => (i < 0 ? arr[0] : i < arr.length ? arr[i] : (last === undefined ? arr[arr.length - 1] : last));
const mod = (a, n) => ((a % n) + n) % n;
const mul = (m, n) => [m[0] * n[0] + m[2] * n[1], m[1] * n[0] + m[3] * n[1], m[0] * n[2] + m[2] * n[3], m[1] * n[2] + m[3] * n[3], m[0] * n[4] + m[2] * n[5] + m[4], m[1] * n[4] + m[3] * n[5] + m[5]];
const T = (x, y) => [1, 0, 0, 1, x, y];
const S = (x, y) => [x, 0, 0, y, 0, 0];
const R = (deg) => { const a = deg * PI / 180; return [cos(a), sin(a), -sin(a), cos(a), 0, 0]; };
const about = (cx, cy, m) => mul(T(cx, cy), mul(m, T(-cx, -cy)));
const chain = (...ms) => ms.reduce(mul);

// ───── 姿势：一帧画面的全部参数 ─────
const BIG = RINGS.big, SML = RINGS.small;
function basePose() {
  return {
    bars: 0, rim: 0, strip: 0, stripA: 1, hi: [],       // 底座信号格、底座灯条、塔身灯带亮到第几节、流动的亮块
    pump: 1,                                              // 塔身上下一抻
    orbOff: 0, orbSx: 1, orbSy: 1, mag: 0, red: 0,        // 灯球：缩回去多少、压扁拉长、品红/红
    halo: 0, haloS: 1, haloRed: 0, haloRedS: 1,           // 灯球外面的光晕
    big: { y: BIG.cy, tilt: 0, k: 1, sx: 1, lit: 0, ph: 0, dx: 0 },
    small: { y: SML.cy, tilt: 0, k: 1, sx: 1, lit: 0, ph: 0, dx: 0 },
    waves: [], sparks: [],
  };
}
const OFF = () => { const p = basePose(); p.orbOff = ORB.retract; p.big.y = BIG.rest; p.small.y = SML.rest; return p; };

// 待命（on）：光环慢慢转、轻轻浮动；每 2 秒一格亮块顺着灯带爬到塔尖，灯球一闪，放出一圈电波
function on(f) {
  const p = basePose(), w = 2 * PI * f / 60;
  p.bars = 3; p.rim = 1; p.strip = NSEG; p.mag = 1;
  for (let k = 0; k < NSEG; k++) { const a = 1 - Math.abs(f - (7 + 3 * k)) / 3.2; if (a > 0) p.hi.push({ seg: k, a: a * 0.9 }); }
  const blip = f >= 24 ? exp(-(f - 24) / 3) : 0;
  p.orbSx = p.orbSy = 1 + 0.16 * blip;
  p.halo = 0.62 + 0.1 * sin(w - 1.2) + 0.3 * blip; p.haloS = 0.95 + 0.05 * sin(w - 1.2) + 0.3 * blip;
  if (f >= 24 && f < 48) p.waves.push(waveAt(f - 24));
  p.big = { y: BIG.cy + 3 * sin(w), tilt: 1.6 * sin(w + 1), k: 1, sx: 1, lit: 1, ph: mod(Math.floor(f / 2), PHASES), dx: 0 };
  p.small = { y: SML.cy + 2.6 * sin(w + 2.4), tilt: -1.6 * sin(w + 3), k: 1, sx: 1, lit: 1, ph: mod(-Math.floor(f / 2), PHASES), dx: 0 };
  return p;
}
// 一圈电波：从灯球向外扩，越远越淡
function waveAt(age, L = 24) {
  const u = age / L;
  return { s: 0.5 + 1.75 * outCubic(u), a: u < 0.12 ? u / 0.12 : 1 - Math.pow((u - 0.12) / 0.88, 1.6), fr: 0, dy: 0, rot: 0, sy: 1 };
}

// 中转中（working）：光环高速对转、像陀螺一样晃；亮块一格接一格往上跑，灯球一下一下地放电波，塔身跟着一抻一抻
function workCore(f, amt, spin) {   // f 可以是负数或超出范围（过渡段沿用同一套节拍）；amt 0..1 是「干活的劲头」
  const p = on(0); p.hi = []; p.waves = [];
  const a = mod(f, 12);
  const beat = exp(-a / 2.6);
  p.pump = 1 + amt * (0.026 * beat - 0.006);
  p.orbSx = 1 + amt * 0.2 * beat; p.orbSy = 1 + amt * 0.26 * beat;
  p.halo = lerp(0.62, 0.78 + 0.22 * beat, amt); p.haloS = lerp(0.95, 1.08 + 0.42 * beat, amt);
  p.bars = amt > 0.5 ? [3, 3, 3, 1, 1, 1, 2, 2, 2, 3, 3, 3][a] : 3;
  const wb = 2 * PI * f / 24, ws = 2 * PI * f / 16;
  p.big = { y: lerp(BIG.cy, 105 + 2.5 * sin(wb), amt), tilt: amt * 8.5 * sin(wb + 0.5), k: 1 + amt * 0.3 * cos(wb + 0.5), sx: 1, lit: 1, ph: mod(spin, PHASES), dx: 0 };
  p.small = { y: lerp(SML.cy + 2.6 * sin(2.4), 184 + 2 * sin(ws + 1), amt), tilt: -amt * 9.5 * sin(ws), k: 1 + amt * 0.34 * cos(ws), sx: 1, lit: 1, ph: mod(-spin, PHASES), dx: 0 };
  return p;
}
const pulse = (p, f0, f, per = 2) => { for (let k = 0; k < NSEG; k++) { const d = f - (f0 + per * k); if (d >= 0 && d < per + 1) p.hi.push({ seg: k, a: d < per ? 1 : 0.45 }); } };
function workingLoop(f) {
  const p = workCore(f, 1, f);
  const a = mod(f, 12);
  pulse(p, 0, a); pulse(p, -12, a);
  p.waves.push(waveAt(a)); p.waves.push(waveAt(a + 12));
  return p;
}
function workingPre(f) {
  const N = CLIPS.working_pre.n, amt = smooth((f - 3) / (N - 3));
  const p = workCore(f - N, amt, Math.floor(f * f / 27));
  // 先往中间一缩（蓄力），再弹开
  const sq = sin(PI * clamp(f / 9)) * (1 - amt);
  p.big.y += 13 * sq; p.small.y -= 10 * sq;
  p.pump = 1 - 0.035 * sin(PI * clamp(f / 6)) + (f >= 6 ? 0.03 * exp(-(f - 6) / 2.6) : 0);
  const charge = sin(PI * clamp(f / 6));
  p.haloS = lerp(p.haloS, 0.55, charge); p.halo = lerp(p.halo, 1, charge);
  if (f >= 6) { const b = exp(-(f - 6) / 2.6); p.orbSx = 1 + 0.2 * b; p.orbSy = 1 + 0.26 * b; p.haloS = 1.08 + 0.42 * b; p.halo = 0.78 + 0.22 * b; p.waves.push(waveAt(f - 6)); }
  pulse(p, 0, f, 1); pulse(p, 6, f);
  if (f === 6) p.sparks.push({ x: ORB.x, y: ORB.y, s: 0.9, rot: 20, a: 0.9, fr: 0 });
  if (f === 7) p.sparks.push({ x: ORB.x, y: ORB.y, s: 1.25, rot: 45, a: 0.45, fr: 0 });
  return p;
}
function workingPst(f) {
  const N = CLIPS.working_pst.n, amt = 1 - smooth(f / (N - 6));
  const p = workCore(f, amt, -Math.floor((N - f) * (N - f) * 12 / (N * N)));
  if (f < 24) p.waves.push(waveAt(f)); if (f + 12 < 24) p.waves.push(waveAt(f + 12));
  // 光环收回来时带一点惯性回弹
  const set = exp(-f / 5) * sin(f * 0.75) * (1 - amt);
  p.big.y += 5 * set; p.small.y -= 4 * set;
  const o = on(0);
  if (f >= N - 1) return o;
  return p;
}

// 启动（on_pre）：信号格跳亮 → 灯带一节一节充上去 → 两个光环被吸起来、带着回弹浮到位 → 灯球「啵」地弹出来点亮 → 第一圈电波
function onPre(f) {
  const N = CLIPS.on_pre.n, p = OFF(), o = on(0);
  p.bars = at([0, 1, 0, 1, 2, 2, 3], f); p.rim = at([0, 0.75, 0.15, 0.9, 0.35, 1], f);
  p.strip = clamp(Math.floor((f - 2) / 2) + 1, 0, NSEG);
  if (f >= 2 && p.strip <= NSEG && f < 2 + 2 * NSEG) p.hi.push({ seg: Math.floor((f - 2) / 2), a: (f - 2) % 2 ? 0.5 : 1 });
  const lift = (ring, R, f0, dur, target) => {
    const t = f - f0;
    if (t < -3) return;
    if (t < 0) { ring.dx = [1.4, -1.3, 1][t + 3]; ring.y -= [0.6, 1.4, 0.4][t + 3]; return; }   // 起飞前抖两下
    const u = Math.pow(clamp(t / dur), 1.35);
    ring.y = lerp(R.rest, target, outBack(u, 2.1));
    const wob = exp(-t / 7) * (t < dur + 10 ? 1 : 0);
    ring.tilt = 7 * wob * sin(t * 0.85); ring.k = 1 + 0.16 * wob * cos(t * 0.85);
  };
  lift(p.big, BIG, 9, 15, o.big.y); lift(p.small, SML, 12, 15, o.small.y);
  // 灯球弹出
  const t = f - 17;
  if (t >= 0) {
    p.orbOff = ORB.retract * (1 - outElastic(t / 11));
    const v = t < 11 ? (outElastic((t + 0.5) / 11) - outElastic((t - 0.5) / 11)) * ORB.retract : 0;
    p.orbSy = 1 + clamp(v * 0.075, -0.2, 0.34); p.orbSx = 1 - clamp(v * 0.045, -0.14, 0.2);
  }
  // 点亮：霓虹灯那种闪两下才亮稳
  const L = f - 25, fl = [0.85, 0.15, 0.7, 0.3, 1];
  if (L >= 0) {
    p.mag = at([1, 0.35, 1], L); p.big.lit = at(fl, L); p.small.lit = at(fl, L - 1);
    const b = exp(-L / 3.2);
    p.halo = lerp(o.halo, 1, b); p.haloS = lerp(o.haloS, 1.55, b) * clamp(0.4 + L / 2.5);
    p.orbSx *= 1 + 0.2 * b; p.orbSy *= 1 + 0.2 * b;
    if (L < 7) p.sparks.push({ x: ORB.x, y: ORB.y, s: 0.5 + 0.95 * outCubic(L / 6), rot: 8 * L, a: 1 - inQuad(L / 7), fr: 0 });
    if (L >= 1 && L < 23) p.waves.push(waveAt(L - 1, 22));
    p.big.ph = mod(Math.floor(L / 3), PHASES); p.small.ph = mod(-Math.floor(L / 3), PHASES);
  }
  if (f >= N - 1) { const q = on(0); return q; }
  // 最后几帧把浮动对到待命第 0 帧
  const e = smooth((f - (N - 8)) / 7);
  for (const k of ['big', 'small']) { p[k].y = lerp(p[k].y, o[k].y, e); p[k].tilt = lerp(p[k].tilt, o[k].tilt, e); p[k].k = lerp(p[k].k, 1, e); if (e > 0.6) p[k].ph = 0; }
  p.halo = lerp(p.halo, o.halo, e); p.haloS = lerp(p.haloS, o.haloS, e);
  return p;
}

// 关机（on_pst）：灯闪两下灭掉、灯带从上往下退、灯球缩回去；光环失去磁力掉下来，在底座上弹两下、像硬币一样晃着躺平
const G = 2.6;
function drop(ring, R, from, f0, f, sparks) {
  let t = f - f0;
  if (t < 0) { ring.y = from + (t > -3 ? [0, 1.2, -0.8][t + 3] ?? 0 : 0); return; }
  const H = R.rest - from, t1 = Math.sqrt(2 * H / G);
  let land = null;
  if (t < t1) ring.y = from + 0.5 * G * t * t;
  else {
    let v = G * t1 * 0.34, tt = t - t1; land = tt; ring.y = R.rest;
    for (let i = 0; i < 3 && v > 0.8; i++) {
      const dur = 2 * v / G;
      if (tt < dur) { ring.y = R.rest - (v * tt - 0.5 * G * tt * tt); break; }
      tt -= dur; v *= 0.38;
    }
  }
  if (land !== null) {
    const d = exp(-land / 6.5);
    ring.tilt = 8 * d * sin(land * 1.05 + 0.6); ring.k = 1 + 0.2 * d * cos(land * 1.05 + 0.6);
    if (land < 1.2) { ring.sx = 1.05; ring.k *= 0.82; }
    if (land < 5) for (const sgn of [-1, 1]) sparks.push({ x: R.cx + sgn * (R.rx + 2 + land * 2.2), y: R.rest - 2 - land * 2.4, s: 0.55 + 0.7 * outCubic(land / 4), rot: sgn * 14 * land + 20, a: 1 - inQuad(land / 5), fr: 1 });
  }
}
function onPst(f) {
  const N = CLIPS.on_pst.n, o = on(0), p = on(0);
  p.hi = []; p.waves = [];
  const fl = [1, 0.3, 0.85, 0.15, 0.35, 0];
  p.mag = at([1, 0.45, 0.9, 0.2, 0.4, 0], f); p.big.lit = at(fl, f); p.small.lit = at(fl, f - 1);
  p.halo = o.halo * at([1, 0.4, 0.8, 0.15, 0.25, 0], f); p.haloS = o.haloS * (1 - 0.5 * clamp(f / 5));
  p.rim = at([1, 1, 0.5, 0.9, 0.3, 0.6, 0.15, 0], f);
  p.bars = f < 3 ? 3 : f < 6 ? 2 : f < 9 ? 1 : 0;
  p.strip = clamp(NSEG - Math.floor(f / 2), 0, NSEG);
  // 灯球缩回，落座时压一下
  const t = f - 6;
  if (t >= 0) {
    p.orbOff = ORB.retract * inQuad(t / 6);
    if (t >= 6) { const b = exp(-(t - 6) / 1.8); p.orbSy = 1 - 0.22 * b; p.orbSx = 1 + 0.16 * b; }
    else { p.orbSy = 1 + 0.1 * (t / 6); p.orbSx = 1 - 0.06 * (t / 6); }
  }
  drop(p.big, BIG, o.big.y, 7, f, p.sparks); drop(p.small, SML, o.small.y, 12, f, p.sparks);
  if (f >= N - 1) return OFF();
  const e = smooth((f - (N - 6)) / 5);
  for (const k of ['big', 'small']) { p[k].tilt *= 1 - e; p[k].k = lerp(p[k].k, 1, e); }
  return p;
}

// 看不见太空（nosky）：有电但信号发不出去。光环黯淡地垂着，灯球变红；亮块照样爬到塔尖，
// 可放出去的电波撞到头顶被弹回来，断成几截掉下去
const SAG = { big: 150, small: 207, bt: 7, st: -5.5, lit: 0.2 };
function nosky(f) {
  const p = on(0), w = 2 * PI * f / 60;
  p.hi = []; p.waves = [];
  p.mag = 0; p.halo = 0;
  for (let k = 0; k < NSEG; k++) { const a = 1 - Math.abs(f - (5 + 3 * k)) / 3.2; if (a > 0) p.hi.push({ seg: k, a: a * 0.9 }); }
  const b1 = f >= 22 ? exp(-(f - 22) / 4) : 0, b2 = f >= 52 ? exp(-(f - 52) / 4) : exp(-(f + 8) / 4);
  const blink = Math.max(b1, b2);
  p.red = 0.42 + 0.58 * blink; p.haloRed = 0.3 + 0.6 * blink; p.haloRedS = 0.8 + 0.4 * blink;
  p.orbSx = p.orbSy = 1 + 0.14 * b1;
  p.bars = mod(f, 30) < 15 ? 4 : 0; p.rim = 0.35;
  const fk = (f === 38 || f === 40) ? 0.55 : (f === 39 ? 0.05 : SAG.lit);
  p.big = { y: SAG.big + 2 * sin(w), tilt: SAG.bt + 2 * sin(w + 1), k: 1 + 0.05 * sin(w), sx: 1, lit: fk, ph: mod(Math.floor(f / 10), PHASES), dx: 0 };
  p.small = { y: SAG.small + 1.6 * sin(w + 2), tilt: SAG.st + 2 * sin(w + 2.6), k: 1, sx: 1, lit: fk, ph: mod(-Math.floor(f / 10), PHASES), dx: 0 };
  // 撞回来的电波
  const a = f - 22;
  if (a >= 0 && a < 26) {
    let wv;
    if (a < 8) wv = { s: 0.5 + 1.0 * outCubic(a / 8), a: clamp(a / 2), fr: 1, dy: 0, rot: 0, sy: 1 };
    else if (a < 11) { const q = [0.5, 0.72, 0.95][a - 8]; wv = { s: 1.5 + 0.14 * (1 - q), a: 1, fr: 1, dy: 0, rot: 0, sy: q }; }
    else { const t = a - 11; wv = { s: 1.5, a: 1 - inQuad(t / 15), fr: 1, dy: 0.5 * 0.42 * t * t - 2.5 * t, rot: 2.2 * t, sy: 1 }; }
    p.waves.push(wv);
    if (a >= 8 && a < 12) p.sparks.push({ x: ORB.x, y: ORB.y - 34, s: 0.8 + 0.35 * (a - 8), rot: 22 * (a - 8), a: 1 - (a - 8) / 4.5, fr: 1 });
  }
  return p;
}
function noskyPre(f) {
  const N = CLIPS.nosky_pre.n, o = on(0), z = nosky(0), p = on(0);
  p.hi = []; p.waves = [];
  const u = f / (N - 1);
  p.mag = at([1, 0.4, 0.9, 0.15, 0.5, 0], f); p.red = at([0, 0.7, 0.1, 0.9, 0.5, 1], f) * lerp(1, z.red, smooth(u * 1.4 - 0.4));
  p.halo = o.halo * p.mag; p.haloRed = z.haloRed * at([0, 0.7, 0.1, 0.9, 0.5, 1], f); p.haloRedS = z.haloRedS;
  const fl = at([1, 0.3, 0.8, 0.12, 0.5, 0.1, 0.3], f, SAG.lit);
  p.rim = lerp(1, 0.35, smooth(u * 2)); p.bars = f < 2 ? 3 : (f < 4 ? 0 : (f < 9 ? 4 : 0));
  const sag = (k, to, tilt) => {
    const t = f - (k === 'big' ? 2 : 4); if (t < 0) { p[k].lit = fl; return; }
    const e = 1 - exp(-t / 3.2) * cos(t * 0.62);
    p[k].y = lerp(o[k].y, to, e); p[k].tilt = lerp(o[k].tilt, tilt, e); p[k].lit = fl;
  };
  sag('big', z.big.y, z.big.tilt); sag('small', z.small.y, z.small.tilt);
  const e = smooth((f - (N - 6)) / 5);
  for (const k of ['big', 'small']) { p[k].y = lerp(p[k].y, z[k].y, e); p[k].tilt = lerp(p[k].tilt, z[k].tilt, e); p[k].k = lerp(1, z[k].k, e); p[k].ph = z[k].ph; }
  if (f >= N - 1) return z;
  return p;
}
function noskyPst(f) {
  const N = CLIPS.nosky_pst.n, o = on(0), z = nosky(0), p = on(0);
  p.hi = []; p.waves = [];
  p.red = z.red * at([1, 0.3, 0.8, 0], f); p.haloRed = z.haloRed * at([1, 0.3, 0.8, 0], f); p.haloRedS = z.haloRedS;
  p.mag = at([0, 0.7, 0.2, 1], f); p.halo = o.halo * p.mag;
  p.rim = lerp(0.35, 1, smooth(f / 5)); p.bars = at([0, 1, 2, 3], Math.floor(f / 2));
  const fl = at([SAG.lit, 0.8, 0.25, 0.9, 0.5, 1], f);
  for (const k of ['big', 'small']) {
    const t = f - (k === 'big' ? 1 : 3); p[k].lit = fl;
    const e = t < 0 ? 0 : outBack(clamp(t / 9), 2.4);
    p[k].y = lerp(z[k].y, o[k].y, e); p[k].tilt = lerp(z[k].tilt, o[k].tilt, clamp(e)); p[k].k = lerp(z[k].k, 1, clamp(e)); p[k].ph = 0;
  }
  if (f >= N - 1) return o;
  return p;
}

// 看不见太空时断电（nosky_off）：红灯闪两下灭掉，灯球缩回，垂着的光环直接掉到底座上
function noskyOff(f) {
  const N = CLIPS.nosky_off.n, z = nosky(0), p = nosky(0);
  p.hi = []; p.waves = []; p.sparks = [];
  const fl = [1, 0.3, 0.8, 0.1, 0.3, 0];
  p.red = z.red * at(fl, f); p.haloRed = z.haloRed * at(fl, f); p.haloRedS = z.haloRedS * (1 - 0.4 * clamp(f / 5));
  p.rim = 0.35 * at([1, 0.4, 0.8, 0.2, 0], f); p.bars = 0;
  p.big.lit = SAG.lit * at(fl, f); p.small.lit = SAG.lit * at(fl, f - 1);
  p.strip = clamp(NSEG - Math.floor(f / 2), 0, NSEG);
  const t = f - 5;
  if (t >= 0) {
    p.orbOff = ORB.retract * inQuad(t / 6);
    if (t >= 6) { const b = exp(-(t - 6) / 1.8); p.orbSy = 1 - 0.22 * b; p.orbSx = 1 + 0.16 * b; }
    else { p.orbSy = 1 + 0.1 * (t / 6); p.orbSx = 1 - 0.06 * (t / 6); }
  }
  drop(p.big, BIG, z.big.y, 3, f, p.sparks); drop(p.small, SML, z.small.y, 6, f, p.sparks);
  if (f >= N - 1) return OFF();
  const e = smooth((f - (N - 6)) / 5);
  for (const k of ['big', 'small']) { p[k].tilt *= 1 - e; p[k].k = lerp(p[k].k, 1, e); }
  return p;
}

const POSE = { off: () => OFF(), on, on_pre: onPre, on_pst: onPst, working_pre: workingPre, working_loop: workingLoop, working_pst: workingPst, nosky_pre: noskyPre, nosky, nosky_pst: noskyPst, nosky_off: noskyOff };
export const pose = (clip, f) => POSE[clip](f);

// ───── 姿势 → 一串部件 ─────
export function elements(p) {
  const E = [], add = (sym, fr, m, a = 1) => { if (a > 0.004) E.push({ sym, fr, m, a: Math.min(1, a) }); };
  const I = T(0, 0);
  const tower = about(100, 264, S(1, p.pump));
  const ringM = (r, R) => chain(T(r.dx, r.y - R.cy), about(R.cx, R.cy, chain(R_(r.tilt), S(r.sx, r.k))));
  const mb = ringM(p.big, BIG), ms = ringM(p.small, SML);
  add('cables', 0, I); add('base', 0, I); add('rimlit', 0, I, p.rim); add('bars', p.bars, I);
  add('ring_big_b', 0, mb); add('ringlit_big_b', p.big.ph, mb, p.big.lit);
  add('ring_small_b', 0, ms); add('ringlit_small_b', p.small.ph, ms, p.small.lit);
  add('mast', 0, tower);
  add('strip', 0, tower); if (p.strip > 0) add('strip', p.strip, tower, p.stripA);
  for (const h of p.hi) add('seghi', h.seg, tower, h.a);
  // 光环的光打在塔身上：跟着光环走，越往下塔越宽
  for (const r of [p.big, p.small]) { const wd = 0.62 + (r.y - 80) / 180 * 0.9; add('shine', 0, chain(T((r.y - 112) * 0.012, r.y - 112), about(98, 112, S(wd, 1))), r.lit * 0.36); }
  const orbM = chain(tower, T(0, p.orbOff), about(ORB.x, ORB.y + ORB.r, S(p.orbSx, p.orbSy)));
  const center = chain(tower, T(0, p.orbOff));
  add('halo', 0, chain(center, about(ORB.x, ORB.y, S(p.haloS, p.haloS))), p.halo);
  add('halo', 1, chain(center, about(ORB.x, ORB.y, S(p.haloRedS, p.haloRedS))), p.haloRed);
  add('orb', 0, orbM); add('orb', 1, orbM, p.mag); add('orb', 2, orbM, p.red);
  add('collar', 0, tower);
  add('ring_small_f', 0, ms); add('ringlit_small_f', p.small.ph, ms, p.small.lit);
  add('ring_big_f', 0, mb); add('ringlit_big_f', p.big.ph, mb, p.big.lit);
  for (const w of p.waves) add('wave', w.fr, chain(center, T(0, w.dy), about(ORB.x, ORB.y, chain(R_(w.rot), S(w.s, w.s * w.sy)))), w.a);
  for (const s of p.sparks) add('spark', s.fr, chain(T(s.x - ORB.x, s.y - ORB.y), about(ORB.x, ORB.y, chain(R_(s.rot), S(s.s, s.s)))), s.a);
  return E;
}
const R_ = R;
export const frame = (clip, f) => elements(pose(clip, f));

// 状态机（预览和游戏里是同一张图）：四个稳定状态，中间靠过渡段连起来
export const STATES = { off: 'off', on: 'on', working: 'working_loop', nosky: 'nosky' };
export const EDGES = { 'off>on': 'on_pre', 'on>off': 'on_pst', 'on>working': 'working_pre', 'working>on': 'working_pst', 'on>nosky': 'nosky_pre', 'nosky>on': 'nosky_pst' };
export function nextClip(state, target) {   // 当前在稳定状态 state，想去 target：返回 [要播的过渡段, 播完后的状态]
  if (state === target) return null;
  const via = state === 'on' ? target : 'on';
  return [EDGES[`${state}>${via}`], via];
}
// 断电：不等当前这段播完。正处在（或正要进入）看不见太空的样子就用 nosky_off，其它都用 on_pst。已经在关机或已经断电返回 null。
export function cutClip(state, clip) {
  if (clip === 'off' || clip === 'on_pst' || clip === 'nosky_off') return null;
  return clip === 'nosky' || clip === 'nosky_pre' ? 'nosky_off' : 'on_pst';
}
