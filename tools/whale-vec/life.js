'use strict';
// 让她「活」起来的那一层：关键帧曲线、身体重心和弯腰、腿的两段骨骼（脚踩住地面）、手臂绕肩摆动、
// 以及表情小道具（感叹号、汗滴、爱心、睡觉泡泡、闪光）。flow.js 里的待机、吃饭、登场退场都用这些来编排。
// 所有坐标都是「翻面之前」的（她脸朝画面右），单位和 rig.js 一样。

// ---------------- 关键帧曲线 ----------------
// keys = [[帧, 值, 缓动], ...]，缓动作用在「从上一个关键帧到这一个」这一段上。
const EASE = {
  lin: t => t,
  io: t => t * t * (3 - 2 * t),
  i: t => t * t * t,
  o: t => 1 - Math.pow(1 - t, 3),
  // 冲过头一点再回来
  back: t => { const s = 2.2; t -= 1; return t * t * ((s + 1) * t + s) + 1; },
  // 慢起、冲过头 6% 再轻轻落回（手臂抬起来用）：起步和落定速度都是 0，不会一帧蹦一大截
  sb: t => t * t * (3 - 2 * t) + 8 * t * t * t * (1 - t) * (1 - t),
  // 落定时弹两下（弹簧）
  el: t => t <= 0 ? 0 : t >= 1 ? 1 : 1 - Math.exp(-6.5 * t) * Math.cos(t * 2.6 * Math.PI),
  step: t => (t < 1 ? 0 : 1),
};
function track(keys) {
  return i => {
    if (i <= keys[0][0]) return keys[0][1];
    for (let k = 1; k < keys.length; k++) {
      const a = keys[k - 1], b = keys[k];
      if (i <= b[0]) { const t = (i - a[0]) / Math.max(1e-6, b[0] - a[0]); return lerp(a[1], b[1], (EASE[b[2] || 'io'])(t)); }
    }
    return keys[keys.length - 1][1];
  };
}
// 几条曲线打包：T({x: [[...]], y: [[...]]})(i) → {x, y}
function tracks(spec) { const f = {}; for (const k in spec) f[k] = Array.isArray(spec[k]) ? track(spec[k]) : () => spec[k]; return i => { const o = {}; for (const k in f) o[k] = f[k](i); return o; }; }
// 一个从 0 起、到 1 又回 0 的鼓包：a..b 升起，c..d 落下
const hump = (i, a, b, c, d, e = 'io') => track([[a, 0], [b, 1, e], [c, 1], [d, 0, e]])(i);

// ---------------- 身体 ----------------
const rot = (p, c, s) => ({ x: p.x * c - p.y * s, y: p.x * s + p.y * c });
// 腿的两段长度（从放松站姿量出来，第一次用到时算）
let LEGLEN = null;
function legLens(sk) {
  if (LEGLEN) return LEGLEN;
  LEGLEN = sk.legs.map(l => {
    const Kn = { x: (l.K.x + (l.H.x + l.A.x) / 2) / 2, y: (l.K.y + (l.H.y + l.A.y) / 2) / 2 };
    return [Math.hypot(Kn.x - l.H.x, Kn.y - l.H.y), Math.hypot(l.A.x - Kn.x, l.A.y - Kn.y)];
  });
  return LEGLEN;
}
// 两段骨骼：从 H 够到 A，膝盖朝 dir（+1 朝前 = 画面右）
function ik2(H, A, L1, L2, dir) {
  const dx = A.x - H.x, dy = A.y - H.y, d = Math.hypot(dx, dy) || 1;
  if (d >= L1 + L2 - 0.01) { const k = L1 / (L1 + L2); return { x: H.x + dx * k, y: H.y + dy * k }; }
  const dd = Math.max(d, Math.abs(L1 - L2) + 0.5);
  const a = (L1 * L1 - L2 * L2 + dd * dd) / (2 * dd), h = Math.sqrt(Math.max(0, L1 * L1 - a * a)), ux = dx / d, uy = dy / d;
  const c1 = { x: H.x + ux * a - uy * h, y: H.y + uy * a + ux * h }, c2 = { x: H.x + ux * a + uy * h, y: H.y + uy * a - ux * h };
  return (c1.x - c2.x) * dir >= 0 ? c1 : c2;
}
// 身体重心、弯腰、伸缩，头的额外动作，脚的抬起和踮脚。b:
//   x, y：上身（胯）相对放松站姿的位移；lean：上身绕胯转多少度（正 = 往前倾，脸朝右时顺时针）；sq：上身竖直方向伸缩（1 = 不变）
//   hd: {x, y, tilt}：头在上身之外再动多少；legs: [{x, y, toe, knee}]（近侧、远侧两条腿；x、y 是脚踝抬起/挪动，toe 是脚尖往下压的角度，knee = 膝盖朝向 ±1）
//   arms: [deg, deg]：整条手臂绕肩转多少度（自然下垂的摆动）
function rigBody(sk, b) {
  if (!b) return sk;
  const H0 = { x: sk.hips.x, y: sk.hips.y }, ox = b.x || 0, oy = b.y || 0, sq = b.sq || 1;
  const th = (b.lean || 0) * Math.PI / 180, c = Math.cos(th), s = Math.sin(th);
  const U = p => { const q = rot({ x: (p.x - H0.x) / Math.sqrt(sq), y: (p.y - H0.y) * sq }, c, s); return { x: H0.x + ox + q.x, y: H0.y + oy + q.y }; };
  const UM = (m, scale) => {     // 矩阵：线性部分乘上转动（scale = 也乘伸缩），平移部分按点变换
    const sx = scale ? 1 / Math.sqrt(sq) : 1, sy = scale ? sq : 1;
    const a = m.a * sx, bb = m.b * sy, cc = m.c * sx, d = m.d * sy;
    const t = U({ x: m.tx, y: m.ty });
    return { a: a * c - bb * s, b: a * s + bb * c, c: cc * c - d * s, d: cc * s + d * c, tx: t.x, ty: t.y };
  };
  const legsOld = sk.legs.map(l => ({ H: l.H, A: l.A }));
  const lens = legLens(sk);
  sk.torso = Object.assign({}, sk.torso, UM(sk.torso, true));
  for (const arm of sk.arms) { arm.S = U(arm.S); arm.E = U(arm.E); arm.W = U(arm.W); arm.hm = UM(arm.hm, false); }
  sk.head.P = U(sk.head.P); sk.head.tilt += th;
  if (b.hd) { sk.head.P.x += b.hd.x || 0; sk.head.P.y += b.hd.y || 0; sk.head.tilt += (b.hd.tilt || 0) * Math.PI / 180; }
  if (sk.helmet) sk.helmet = Object.assign({}, sk.helmet, UM(sk.helmet, false));
  if (sk.spring) sk.spring = Object.assign({}, sk.spring, UM(sk.spring, false));
  sk.hips = { x: H0.x + ox, y: H0.y + oy };
  // 手臂整条绕肩转（自然下垂的摆动、呼吸时肩膀带一下）
  if (b.arms) sk.lr.forEach((arm, k) => {
    const a = (b.arms[k] || 0) * Math.PI / 180; if (!a) return;
    const ca = Math.cos(a), sa = Math.sin(a), S = arm.S, R = p => { const q = rot({ x: p.x - S.x, y: p.y - S.y }, ca, sa); return { x: S.x + q.x, y: S.y + q.y }; };
    arm.E = R(arm.E); arm.W = R(arm.W);
    const m = arm.hm, t = R({ x: m.tx, y: m.ty });
    arm.hm = { a: m.a * ca - m.b * sa, b: m.a * sa + m.b * ca, c: m.c * ca - m.d * sa, d: m.c * sa + m.d * ca, tx: t.x, ty: t.y };
  });
  // 腿：胯跟着上身走（转动只带一半），脚踩在原地（或按 legs 抬起），膝盖用两段骨骼重新算
  const ph = th * 0.5, pc = Math.cos(ph), ps = Math.sin(ph);
  sk.legs.forEach((l, k) => {
    const o = (b.legs && b.legs[k]) || {};
    const r = rot({ x: legsOld[k].H.x - H0.x, y: legsOld[k].H.y - H0.y }, pc, ps);
    const H = { x: H0.x + ox + r.x, y: H0.y + oy + r.y };
    const A = { x: legsOld[k].A.x + (o.x || 0), y: legsOld[k].A.y + (o.y || 0) };
    // 踮脚：脚尖往下压的同时脚踝抬起（绕脚尖转）
    const toe = (o.toe || 0) * Math.PI / 180;
    if (toe) { A.y -= Math.sin(toe) * 15; A.x -= (1 - Math.cos(toe)) * 15; }
    const Kn = ik2(H, A, lens[k][0], lens[k][1], o.knee || 1);
    l.H = H; l.A = A; l.K = { x: 2 * Kn.x - (H.x + A.x) / 2, y: 2 * Kn.y - (H.y + A.y) / 2 };
    if (toe || o.foot) { const ft = toe + (o.foot || 0) * Math.PI / 180, fc = Math.cos(ft), fs = Math.sin(ft); l.fwd = rot(l.fwd, fc, fs); l.down = rot(l.down, fc, fs); }
  });
  return sk;
}
// 把一条手臂（小臂和手）挪到最前面画（比如手托着脸颊时要在脸前面）
function armToFront(sk, k, whole) {
  const arm = sk.lr[k], pick = e => e.idx === arm.lIdx || e.idx === arm.hIdx || (whole && e.idx === arm.uIdx);
  sk.els = sk.els.filter(pick).concat(sk.els.filter(e => !pick(e)));
}
// 头的局部坐标里的一点 → 相对胯的画面坐标（手去够脸颊、发箍时用）
function headPt(sk, x, y) { const p = ap(headXf(sk, 0), x, y); return { x: p.x - sk.hips.x, y: p.y - sk.hips.y }; }

// ---------------- 小道具 ----------------
function inked(ctx, path, fill, lw = LW) { path(); ctx.lineJoin = 'round'; ctx.lineCap = 'round'; ctx.lineWidth = lw; ctx.strokeStyle = C.ink; ctx.stroke(); if (fill) { ctx.fillStyle = fill; ctx.fill(); } }
// 感叹号（s = 大小，从 0 弹到 1）
function drawBang(ctx, x, y, s, a = 1) {
  if (s <= 0 || a <= 0) return;
  ctx.save(); ctx.translate(x, y); ctx.scale(s, s); ctx.globalAlpha = a;
  inked(ctx, () => { ctx.beginPath(); ctx.moveTo(-5.5, -26); ctx.lineTo(5.5, -26); ctx.lineTo(3, 4); ctx.lineTo(-3, 4); ctx.closePath(); }, '#ffd84a', LW * 1.4);
  inked(ctx, () => { ctx.beginPath(); ctx.arc(0, 12, 4.6, 0, Math.PI * 2); }, '#ffd84a', LW * 1.4);
  ctx.beginPath(); ctx.moveTo(-5.5, -26); ctx.lineTo(5.5, -26); ctx.lineTo(3, 4); ctx.lineTo(-3, 4); ctx.closePath(); ctx.fillStyle = '#ffd84a'; ctx.fill();
  ctx.beginPath(); ctx.arc(0, 12, 4.6, 0, Math.PI * 2); ctx.fill();
  ctx.fillStyle = 'rgba(255,255,255,0.8)'; ctx.fillRect(-3, -23, 2.2, 14);
  // 三道小线
  ctx.strokeStyle = C.ink; ctx.lineWidth = 2.6; ctx.lineCap = 'round';
  for (const [a1, r0, r1] of [[-2.55, 22, 31], [-2.1, 24, 33], [-1.0, 24, 33]]) { ctx.beginPath(); ctx.moveTo(Math.cos(a1) * r0, -8 + Math.sin(a1) * r0); ctx.lineTo(Math.cos(a1) * r1, -8 + Math.sin(a1) * r1); ctx.stroke(); }
  ctx.restore();
}
// 汗滴
function drawSweat(ctx, x, y, s, a = 1) {
  if (s <= 0 || a <= 0) return;
  ctx.save(); ctx.translate(x, y); ctx.scale(s, s); ctx.globalAlpha = a;
  const p = () => { ctx.beginPath(); ctx.moveTo(0, -11); ctx.bezierCurveTo(4, -4, 7, 1, 7, 4.5); ctx.arc(0, 4.5, 7, 0, Math.PI); ctx.bezierCurveTo(-7, 1, -4, -4, 0, -11); ctx.closePath(); };
  inked(ctx, p, '#9fdcff', LW * 0.9);
  ctx.beginPath(); ctx.ellipse(-2.5, 3.5, 1.6, 2.6, 0.3, 0, Math.PI * 2); ctx.fillStyle = '#ffffff'; ctx.fill();
  ctx.restore();
}
function drawHeart(ctx, x, y, s, a = 1, col = '#ff7fa8') {
  if (s <= 0 || a <= 0) return;
  ctx.save(); ctx.translate(x, y); ctx.scale(s, s); ctx.globalAlpha = a;
  const p = () => { ctx.beginPath(); ctx.moveTo(0, 9); ctx.bezierCurveTo(-13, 0, -11, -11, -5, -11); ctx.bezierCurveTo(-2, -11, 0, -8, 0, -6); ctx.bezierCurveTo(0, -8, 2, -11, 5, -11); ctx.bezierCurveTo(11, -11, 13, 0, 0, 9); ctx.closePath(); };
  inked(ctx, p, col, LW * 0.9);
  ctx.beginPath(); ctx.ellipse(-5, -5.5, 2.4, 1.5, -0.6, 0, Math.PI * 2); ctx.fillStyle = 'rgba(255,255,255,0.85)'; ctx.fill();
  ctx.restore();
}
// 睡觉的鼻涕泡（r = 半径，pop = 破掉 0..1）
function drawBubble(ctx, x, y, r, pop = 0) {
  if (r <= 0) return;
  ctx.save(); ctx.translate(x, y);
  if (pop > 0) {
    ctx.globalAlpha = 1 - pop; ctx.strokeStyle = '#bfe9ff'; ctx.lineWidth = 2.2; ctx.lineCap = 'round';
    for (let k = 0; k < 6; k++) { const a = k * Math.PI / 3 + 0.4, r0 = r * (0.8 + pop), r1 = r * (1.1 + pop * 1.4); ctx.beginPath(); ctx.moveTo(Math.cos(a) * r0, Math.sin(a) * r0); ctx.lineTo(Math.cos(a) * r1, Math.sin(a) * r1); ctx.stroke(); }
  } else {
    ctx.beginPath(); ctx.arc(0, 0, r, 0, Math.PI * 2); ctx.fillStyle = 'rgba(190,232,255,0.42)'; ctx.fill(); ctx.lineWidth = 1.8; ctx.strokeStyle = '#7cc4f0'; ctx.stroke();
    ctx.beginPath(); ctx.arc(-r * 0.35, -r * 0.35, r * 0.22, 0, Math.PI * 2); ctx.fillStyle = 'rgba(255,255,255,0.9)'; ctx.fill();
  }
  ctx.restore();
}
function drawZ(ctx, x, y, s, a) {
  if (a <= 0) return;
  ctx.save(); ctx.translate(x, y); ctx.scale(s, s); ctx.globalAlpha = a; ctx.lineJoin = 'round'; ctx.lineCap = 'round';
  const p = () => { ctx.beginPath(); ctx.moveTo(-6, -7); ctx.lineTo(6, -7); ctx.lineTo(-6, 7); ctx.lineTo(6, 7); };
  p(); ctx.lineWidth = 6; ctx.strokeStyle = C.ink; ctx.stroke(); p(); ctx.lineWidth = 2.6; ctx.strokeStyle = '#bfe6ff'; ctx.stroke();
  ctx.restore();
}
// 一圈闪光（t = 0..1 的进度）
function sparkleBurst(ctx, x, y, t, n = 6, r0 = 14, r1 = 44, size = 8, phase = 0.3) {
  if (t <= 0 || t >= 1) return;
  ctx.save(); ctx.globalAlpha = 1 - t * t;
  for (let k = 0; k < n; k++) { const a = k * 2 * Math.PI / n + phase, rr = lerp(r0, r1, EASE.o(t)); star4(ctx, x + Math.cos(a) * rr, y + Math.sin(a) * rr, size * (1 - t) + 2, k % 2 ? '#fff6a8' : '#ffffff'); }
  ctx.restore();
}
