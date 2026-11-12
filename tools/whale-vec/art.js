'use strict';
// 啾啾的矢量画法：所有部件都是代码画的路径，单位是 kanim 单位（1 格 = 200），y 向下。
// 约定：每个 draw* 函数假定 ctx 已经变换到它自己的局部坐标。

const C = {
  ink: '#1b1f48',
  skin: '#fde4d0', skinShade: '#f6cdb6', blush: '#ff9a9a',
  hair: '#22418f', hairDark: '#17306f', hairLight: '#3a66c8', tip: '#3f97ff', tip2: '#8fd0ff', purple: '#8266ea',
  dress: '#263c86', dressDark: '#1b2c69', white: '#ffffff', whiteShade: '#d5dff3',
  bow: '#2f70dd', bowLight: '#62a0f6', bowDark: '#2052b4',
  shoe: '#1d2452', shoeLight: '#44559c',
  eyeTop: '#15328c', eyeMid: '#2c74e4', eyeLow: '#86d6ff', pupil: '#101f66',
  fin: '#2b5fcb', finDark: '#1f469f', finLight: '#a6d6ff', finPurple: '#8d7df2',
};
const LW = 2.7;          // 主描边粗细
const LW2 = 1.5;         // 内部细线

const lerp = (a, b, t) => a + (b - a) * t;
const clamp = (x, a, b) => Math.max(a, Math.min(b, x));
const smooth = t => t * t * (3 - 2 * t);

// ---------- 路径工具 ----------
// 过点样条：pts = [[x,y,sharp?], ...]，sharp 的点是尖角
function spline(ctx, pts, closed = true, k = 1) {
  const n = pts.length;
  const g = i => closed ? pts[(i % n + n) % n] : pts[clamp(i, 0, n - 1)];
  ctx.moveTo(pts[0][0], pts[0][1]);
  const segs = closed ? n : n - 1;
  for (let i = 0; i < segs; i++) {
    const p0 = g(i - 1), p1 = g(i), p2 = g(i + 1), p3 = g(i + 2);
    let c1x = p1[0] + (p2[0] - p0[0]) / 6 * k, c1y = p1[1] + (p2[1] - p0[1]) / 6 * k;
    let c2x = p2[0] - (p3[0] - p1[0]) / 6 * k, c2y = p2[1] - (p3[1] - p1[1]) / 6 * k;
    if (p1[2]) { c1x = p1[0] + (p2[0] - p1[0]) / 3; c1y = p1[1] + (p2[1] - p1[1]) / 3; }
    if (p2[2]) { c2x = p2[0] - (p2[0] - p1[0]) / 3; c2y = p2[1] - (p2[1] - p1[1]) / 3; }
    ctx.bezierCurveTo(c1x, c1y, c2x, c2y, p2[0], p2[1]);
  }
  if (closed) ctx.closePath();
}
function shape(ctx, pts, fill, lw = LW, stroke = C.ink) {
  ctx.beginPath(); spline(ctx, pts, true);
  if (fill) { ctx.fillStyle = fill; ctx.fill(); }
  if (lw > 0) { ctx.lineWidth = lw; ctx.strokeStyle = stroke; ctx.lineJoin = 'round'; ctx.stroke(); }
}
function line(ctx, pts, lw = LW2, stroke = C.ink) {
  ctx.beginPath(); spline(ctx, pts, false);
  ctx.lineWidth = lw; ctx.strokeStyle = stroke; ctx.lineCap = 'round'; ctx.lineJoin = 'round'; ctx.stroke();
}
// Catmull-Rom 采样一条中心线
function sampleCurve(pts, n) {
  const out = [], m = pts.length;
  const g = i => pts[clamp(i, 0, m - 1)];
  for (let s = 0; s <= n; s++) {
    const t = s / n * (m - 1), i = Math.min(Math.floor(t), m - 2), u = t - i;
    const p0 = g(i - 1), p1 = g(i), p2 = g(i + 1), p3 = g(i + 2);
    const u2 = u * u, u3 = u2 * u;
    const f = (a, b, c, d) => 0.5 * ((2 * b) + (-a + c) * u + (2 * a - 5 * b + 4 * c - d) * u2 + (-a + 3 * b - 3 * c + d) * u3);
    out.push({ x: f(p0.x, p1.x, p2.x, p3.x), y: f(p0.y, p1.y, p2.y, p3.y) });
  }
  return out;
}
// 沿中心线的带状路径；wf(s) 给出半宽
function ribbonPts(pts, wf, n = 28) {
  const cl = sampleCurve(pts, n), L = [], R = [];
  for (let i = 0; i <= n; i++) {
    const a = cl[Math.max(i - 1, 0)], b = cl[Math.min(i + 1, n)];
    let tx = b.x - a.x, ty = b.y - a.y; const l = Math.hypot(tx, ty) || 1; tx /= l; ty /= l;
    const w = wf(i / n);
    L.push([cl[i].x - ty * w, cl[i].y + tx * w]); R.push([cl[i].x + ty * w, cl[i].y - tx * w]);
  }
  return { L, R, cl };
}
function ribbonPath(ctx, pts, wf, n = 28) {
  const { L, R } = ribbonPts(pts, wf, n);
  ctx.moveTo(L[0][0], L[0][1]);
  for (let i = 1; i < L.length; i++) ctx.lineTo(L[i][0], L[i][1]);
  for (let i = R.length - 1; i >= 0; i--) ctx.lineTo(R[i][0], R[i][1]);
  ctx.closePath();
}
// 一排荷叶边：沿 pts 折线放一串小圆弧（朝 side 一侧鼓出）
function scallops(ctx, cl, r, side = 1) {
  // cl: [{x,y}] 等距采样点；每两点之间一个半圆
  ctx.moveTo(cl[0].x, cl[0].y);
  for (let i = 0; i < cl.length - 1; i++) {
    const a = cl[i], b = cl[i + 1];
    const mx = (a.x + b.x) / 2, my = (a.y + b.y) / 2;
    const dx = b.x - a.x, dy = b.y - a.y, l = Math.hypot(dx, dy) || 1;
    const nx = -dy / l * side, ny = dx / l * side;
    ctx.quadraticCurveTo(mx + nx * r * 2 - dx * 0.0, my + ny * r * 2, b.x, b.y);
  }
}
function resampleEven(pts, n) {
  // pts: [{x,y}] 折线 -> n+1 个等距点
  const d = [0];
  for (let i = 1; i < pts.length; i++) d.push(d[i - 1] + Math.hypot(pts[i].x - pts[i - 1].x, pts[i].y - pts[i - 1].y));
  const T = d[d.length - 1], out = [];
  let j = 0;
  for (let s = 0; s <= n; s++) {
    const t = T * s / n;
    while (j < d.length - 2 && d[j + 1] < t) j++;
    const u = (t - d[j]) / ((d[j + 1] - d[j]) || 1);
    out.push({ x: lerp(pts[j].x, pts[j + 1].x, u), y: lerp(pts[j].y, pts[j + 1].y, u) });
  }
  return out;
}
// 胶囊：从 a 到 b、半径 r 的圆头线段路径
function capsulePath(ctx, a, b, r) {
  const ang = Math.atan2(b.y - a.y, b.x - a.x);
  ctx.arc(a.x, a.y, r, ang + Math.PI / 2, ang - Math.PI / 2);
  ctx.arc(b.x, b.y, r, ang - Math.PI / 2, ang + Math.PI / 2);
  ctx.closePath();
}
// 「双描」圆头线：先墨线后填色，描边和别的部件一样粗
function limb(ctx, pts, w, fill, opts = {}) {
  ctx.lineCap = opts.cap || 'round'; ctx.lineJoin = 'round';
  const path = () => { ctx.beginPath(); ctx.moveTo(pts[0].x, pts[0].y); if (pts.length === 3) ctx.quadraticCurveTo(pts[1].x, pts[1].y, pts[2].x, pts[2].y); else for (let i = 1; i < pts.length; i++) ctx.lineTo(pts[i].x, pts[i].y); };
  if (!opts.noInk) { path(); ctx.strokeStyle = C.ink; ctx.lineWidth = w + LW; ctx.stroke(); }
  path(); ctx.strokeStyle = fill; ctx.lineWidth = w - LW; ctx.stroke();
}

// ====================================================================
// 头（正面/四分之三面）。原点 = 脖子根，y 向上为负。yaw ∈ [-1,1]，+1 = 朝画面右。
// ====================================================================
const HEAD = { cx: 0, cy: -84, rx: 88, ry: 84 };  // 头发外轮廓（后脑勺）

// 戴头盔时头顶的头发被压扁一点，免得从头盔上面冒出来
function squashTop(pts, k) {
  if (!k) return pts;
  return pts.map(p => p[1] < -80 ? [p[0] * (1 - 0.14 * k * clamp((-80 - p[1]) / 89, 0, 1)), -80 + (p[1] + 80) * (1 - 0.56 * k), p[2]] : p);
}
function capPts(yaw = 0, worn = 0) {
  // 头发帽的外轮廓（正面看到的后发根部），底部开口在脸后面
  const s = -yaw * 3;
  return squashTop([
    [-70 + s, -22], [-86 + s, -58], [-88 + s, -96], [-74 + s, -138], [-40 + s, -163], [0 + s, -169],
    [40 + s, -163], [74 + s, -138], [88 + s, -96], [86 + s, -58], [70 + s, -22], [30, -6], [-30, -6],
  ], worn);
}

function facePts(yaw, worn = 0) {
  const w = yaw, sh = y => w * lerp(7, 3, clamp(-y / 150, 0, 1));
  const far = x => (x * w > 0 ? 1 - 0.07 * Math.abs(w) : 1 + 0.01 * Math.abs(w));
  const P = (x, y) => [x * far(x) + sh(y), y];
  return squashTop([P(0, -4), P(-30, -8.5), P(-54, -24), P(-66, -50), P(-65, -88), P(-48, -128), P(0, -146),
    P(48, -128), P(65, -88), P(66, -50), P(54, -24), P(30, -8.5)], worn * 1.25);
}

function drawEye(ctx, x, y, rx, ry, o) {
  // o: {closed 0..1, mode:'open'|'happy'|'wide', gaze:{x,y}, side:-1|1}
  ctx.save(); ctx.translate(x, y);
  const side = o.side;
  if (o.mode === 'happy' || o.closed > 0.8) {
    // 闭眼弧线
    ctx.beginPath();
    const up = o.mode === 'happy' ? -1 : 1;
    ctx.moveTo(-rx * 0.95, up * -3); ctx.quadraticCurveTo(0, up * (ry * 0.75) - 2, rx * 0.95, up * -3);
    ctx.lineWidth = 3.6; ctx.lineCap = 'round'; ctx.strokeStyle = C.ink; ctx.stroke();
    ctx.restore(); return;
  }
  const k = 1 - o.closed * 0.9; ry *= k * (o.mode === 'wide' ? 1.06 : 1);
  // 眼白
  ctx.beginPath(); ctx.ellipse(0, 0, rx, ry, 0, 0, Math.PI * 2);
  ctx.fillStyle = '#fff'; ctx.fill();
  ctx.save(); ctx.clip();
  // 虹膜
  const gx = (o.gaze ? o.gaze.x : 0), gy = (o.gaze ? o.gaze.y : 0);
  const irx = rx * 0.86, iry = ry * 0.95;
  const g = ctx.createLinearGradient(0, -iry, 0, iry);
  g.addColorStop(0, C.eyeTop); g.addColorStop(0.5, C.eyeMid); g.addColorStop(1, C.eyeLow);
  ctx.beginPath(); ctx.ellipse(gx, gy + 1, irx, iry, 0, 0, Math.PI * 2); ctx.fillStyle = g; ctx.fill();
  // 瞳孔
  ctx.beginPath(); ctx.ellipse(gx, gy + 1, irx * 0.42, iry * 0.5, 0, 0, Math.PI * 2); ctx.fillStyle = C.pupil; ctx.fill();
  // 上眼睑投下的暗部
  ctx.beginPath(); ctx.ellipse(0, -ry * 1.05, rx * 1.3, ry * 0.62, 0, 0, Math.PI * 2); ctx.fillStyle = 'rgba(16,26,90,0.55)'; ctx.fill();
  // 下缘亮弧
  ctx.beginPath(); ctx.ellipse(gx, gy + iry * 0.62, irx * 0.55, iry * 0.2, 0, 0, Math.PI * 2); ctx.fillStyle = 'rgba(190,240,255,0.75)'; ctx.fill();
  // 高光
  ctx.fillStyle = '#fff';
  ctx.beginPath(); ctx.ellipse(gx - irx * 0.36, gy - iry * 0.36, rx * 0.27, ry * 0.2, -0.4, 0, Math.PI * 2); ctx.fill();
  ctx.beginPath(); ctx.arc(gx + irx * 0.4, gy + iry * 0.3, rx * 0.12, 0, Math.PI * 2); ctx.fill();
  ctx.restore();
  // 眼眶细线
  ctx.beginPath(); ctx.ellipse(0, 0, rx, ry, 0, 0.15 * Math.PI, 0.85 * Math.PI);
  ctx.lineWidth = 1.3; ctx.strokeStyle = C.ink; ctx.lineCap = 'round'; ctx.stroke();
  // 上睫毛：一条两头收尖的粗弧 + 外眼角小翘
  ctx.beginPath();
  ctx.moveTo(-rx * 1.08, -ry * 0.18);
  ctx.bezierCurveTo(-rx * 0.9, -ry * 1.12, rx * 0.9, -ry * 1.12, rx * 1.08, -ry * 0.18);
  ctx.bezierCurveTo(rx * 0.84, -ry * 0.74, -rx * 0.84, -ry * 0.74, -rx * 1.08, -ry * 0.18);
  ctx.closePath(); ctx.fillStyle = C.ink; ctx.fill();
  ctx.lineWidth = 1.6; ctx.lineJoin = 'round'; ctx.strokeStyle = C.ink; ctx.stroke();
  ctx.beginPath(); ctx.moveTo(side * rx * 1.02, -ry * 0.3); ctx.lineTo(side * rx * 1.32, -ry * 0.62);
  ctx.lineWidth = 2.2; ctx.lineCap = 'round'; ctx.stroke();
  ctx.restore();
}

function drawMouth(ctx, x, y, mode, yaw) {
  ctx.save(); ctx.translate(x, y);
  ctx.lineCap = 'round'; ctx.lineJoin = 'round';
  if (mode === 'open') {
    // 开心张嘴
    const mp = () => { ctx.beginPath(); ctx.moveTo(-8, -2.5); ctx.quadraticCurveTo(0, -0.5, 8, -2.5); ctx.quadraticCurveTo(7, 9, 0, 9.5); ctx.quadraticCurveTo(-7, 9, -8, -2.5); ctx.closePath(); };
    mp(); ctx.fillStyle = '#b8455e'; ctx.fill();
    ctx.save(); ctx.clip(); ctx.beginPath(); ctx.ellipse(0, 10, 5.5, 4, 0, 0, Math.PI * 2); ctx.fillStyle = '#ff8f9c'; ctx.fill(); ctx.restore();
    mp(); ctx.lineWidth = 1.8; ctx.strokeStyle = C.ink; ctx.stroke();
  } else if (mode === 'o') {
    ctx.beginPath(); ctx.ellipse(0, 2, 3.6, 4.4, 0, 0, Math.PI * 2); ctx.fillStyle = '#b8455e'; ctx.fill(); ctx.lineWidth = 1.8; ctx.strokeStyle = C.ink; ctx.stroke();
  } else if (mode === 'cat') {
    ctx.beginPath(); ctx.moveTo(-8, 0); ctx.quadraticCurveTo(-4, 5, 0, 0.5); ctx.quadraticCurveTo(4, 5, 8, 0);
    ctx.lineWidth = 2; ctx.strokeStyle = C.ink; ctx.stroke();
  } else {
    // 微笑
    ctx.beginPath(); ctx.moveTo(-7.5, 0); ctx.quadraticCurveTo(0, 6.5, 7.5, 0);
    ctx.lineWidth = 2.1; ctx.strokeStyle = C.ink; ctx.stroke();
  }
  ctx.restore();
}

// 刘海：一串发梢（尖）和发谷（尖），中间用鼓出的点连起来
function bangsPts(yaw, worn = 0) {
  const b = yaw * 9;                      // 刘海整体跟着脸转
  const e = yaw * 3;                      // 两鬓少动一点
  // [x, y, sharp]
  const T = (x, y) => [x, y, 1];
  const fr = [
    [86 - yaw * 3, -70],                  // 右外侧（接头发帽）
    [84 + e, -44], T(75 + e, -22),        // 右鬓发梢
    [70 + e, -40], T(63 + e, -60),        // 谷
    [60 + b, -46], T(52 + b, -36),        // 右侧刘海梢
    [47 + b, -54], T(40 + b, -78),        // 谷
    [32 + b, -72], T(27 + b, -68),        // 梢（短，停在眼睛上方）
    [22 + b, -70], T(19 + b, -88),        // 谷
    [14 + b, -66], T(3 + b, -48),         // 中间大发梢（落在两眼之间）
    [-6 + b, -62], T(-11 + b, -84),       // 谷
    [-20 + b, -74], T(-27 + b, -69),      // 梢（短）
    [-33 + b, -70], T(-39 + b, -82),      // 谷
    [-48 + b, -56], T(-53 + b, -36),      // 左侧刘海梢
    [-58 + b, -48], T(-63 + e, -62),      // 谷
    [-71 + e, -40], T(-75 + e, -22),      // 左鬓发梢
    [-84 + e, -44],
    [-86 - yaw * 3, -70],                 // 左外侧
  ];
  const s = -yaw * 3;
  const top = [[-88 + s, -98], [-74 + s, -139], [-40 + s, -164], [0 + s, -170], [40 + s, -164], [74 + s, -139], [88 + s, -98]];
  return squashTop(fr.concat(top), worn);
}

function drawFin(ctx, side, yaw) {
  // 鲸鳍头饰。局部：原点在鳍根，x 向外
  const fs = 1 - 0.28 * clamp(side * yaw, 0, 1) + 0.04 * clamp(-side * yaw, 0, 1);
  ctx.save(); ctx.scale(side * fs * 0.76, 0.76);
  const pts = [[-6, -14], [10, -17], [30, -13], [46, -14, 0], [57, -25, 1], [58, -8], [50, 6], [34, 15], [14, 16], [-4, 10], [-10, -2]];
  const g = ctx.createLinearGradient(-8, 0, 58, 0);
  g.addColorStop(0, C.finDark); g.addColorStop(0.5, C.fin); g.addColorStop(1, '#3f7fe6');
  shape(ctx, pts, g);
  ctx.save(); ctx.beginPath(); spline(ctx, pts, true); ctx.clip();
  // 波浪纹
  line(ctx, [[0, 4], [9, 0], [18, 5], [27, 1], [36, 6], [45, 2], [54, 6]], 3.2, C.finLight);
  line(ctx, [[2, 11], [11, 7.5], [20, 12], [29, 8.5], [38, 13], [47, 9.5]], 2.4, C.finPurple);
  ctx.restore();
  ctx.restore();
}

function drawHeadband(ctx, yaw) {
  // 女仆发箍：沿头顶的一条白色荷叶边
  const s = yaw * 4;
  const arc = [];
  for (let i = 0; i <= 40; i++) {
    const a = lerp(-Math.PI * 0.91, -Math.PI * 0.09, i / 40);
    arc.push({ x: s + 84 * Math.cos(a), y: -82 + 84 * Math.sin(a) });
  }
  const outer = arc.map(p => { const dx = p.x - s, dy = p.y + 82, l = Math.hypot(dx, dy); return { x: p.x + dx / l * 13, y: p.y + dy / l * 13 }; });
  const ev = resampleEven(outer, 11);
  ctx.beginPath();
  ctx.moveTo(arc[0].x, arc[0].y);
  ctx.lineTo(ev[0].x, ev[0].y);
  scallopsOn(ctx, ev, 3.6, 1);
  for (let i = arc.length - 1; i >= 0; i--) ctx.lineTo(arc[i].x, arc[i].y);
  ctx.closePath();
  ctx.fillStyle = C.white; ctx.fill(); ctx.lineWidth = LW; ctx.lineJoin = 'round'; ctx.strokeStyle = C.ink; ctx.stroke();
  // 褶子线
  ctx.lineWidth = 1.2; ctx.strokeStyle = '#9fb0d8'; ctx.lineCap = 'round';
  for (let i = 1; i < ev.length - 1; i++) {
    const p = ev[i], dx = p.x - s, dy = p.y + 82, l = Math.hypot(dx, dy);
    ctx.beginPath(); ctx.moveTo(p.x - dx / l * 1, p.y - dy / l * 1); ctx.lineTo(p.x - dx / l * 8, p.y - dy / l * 8); ctx.stroke();
  }
  // 发箍底下的深蓝丝带
  ctx.beginPath(); for (let i = 0; i < arc.length; i++) { const p = arc[i]; const dx = p.x - s, dy = p.y + 82, l = Math.hypot(dx, dy); const q = { x: p.x + dx / l * 1.2, y: p.y + dy / l * 1.2 }; if (i) ctx.lineTo(q.x, q.y); else ctx.moveTo(q.x, q.y); }
  ctx.lineWidth = 3.4; ctx.strokeStyle = C.ink; ctx.stroke();
  ctx.lineWidth = 1.4; ctx.strokeStyle = C.bow; ctx.stroke();
}
function scallopsOn(ctx, ev, r, side) {
  // 一串圆鼓鼓的小弧（朝法线 -side 一侧鼓出）
  for (let i = 0; i < ev.length - 1; i++) {
    const a = ev[i], b = ev[i + 1];
    const dx = b.x - a.x, dy = b.y - a.y, l = Math.hypot(dx, dy) || 1;
    const nx = dy / l * side, ny = -dx / l * side, h = r * 1.45;
    ctx.bezierCurveTo(a.x + nx * h + dx * 0.04, a.y + ny * h + dy * 0.04, b.x + nx * h - dx * 0.04, b.y + ny * h - dy * 0.04, b.x, b.y);
  }
}

function drawAhoge(ctx, ang, k = 1) {
  // 呆毛：原点在发根，ang 是摆动角
  if (k <= 0.02) return;
  ctx.save(); ctx.rotate(ang); ctx.scale(k, k);
  const cl = [{ x: 0, y: 4 }, { x: -6, y: -14 }, { x: -9, y: -34 }, { x: 2, y: -50 }, { x: 20, y: -54 }, { x: 35, y: -44 }, { x: 40, y: -33 }];
  ctx.beginPath(); ribbonPath(ctx, cl, s => lerp(6.2, 0.4, Math.pow(s, 1.6)) * (0.55 + 0.45 * Math.sin(Math.min(1, s * 1.6 + 0.25) * Math.PI / 2)), 30);
  ctx.fillStyle = C.hair; ctx.fill(); ctx.lineWidth = LW; ctx.lineJoin = 'round'; ctx.strokeStyle = C.ink; ctx.stroke();
  line(ctx, [[-3, -12], [-5, -32], [4, -45], [18, -49]], 1.2, C.hairLight);
  ctx.restore();
}

// 头发的渐变色（沿一条发束从根到梢）
function hairGrad(ctx, x0, y0, x1, y1, purple, dark) {
  const g = ctx.createLinearGradient(x0, y0, x1, y1);
  const base = dark ? '#1d3a84' : C.hair;
  g.addColorStop(0, C.hair); g.addColorStop(0.2, base); g.addColorStop(0.42, base);
  if (purple) { g.addColorStop(0.62, '#4a52c8'); g.addColorStop(0.82, C.purple); g.addColorStop(1, '#a58cf5'); }
  else { g.addColorStop(0.66, '#2b62cf'); g.addColorStop(0.86, C.tip); g.addColorStop(1, C.tip2); }
  return g;
}

// 一束头发：chain = [{x,y}...]（世界/局部坐标都行），w0 根部半宽
function lockProfile(s) {
  const a = 0.5;
  if (s < a) return 1 + 0.16 * Math.sin(Math.PI * s / a * 0.8);
  const top = 1 + 0.16 * Math.sin(Math.PI * 0.8);
  const u = (s - a) / (1 - a);
  return top * Math.pow(1 - u, 0.85) * (1 - 0.25 * u);
}
function lockPath(ctx, chain, w0, curl = 1) {
  ribbonPath(ctx, chain, s => w0 * lockProfile(s) * (0.7 + 0.3 * smooth(clamp(s / 0.16, 0, 1))) + 0.3, 44);
}

// 画一组发束：先统一墨线、再统一填色，于是只有外轮廓有描边
function drawLocks(ctx, locks) {
  ctx.lineJoin = 'round';
  ctx.beginPath();
  for (const k of locks) lockPath(ctx, k.chain, k.w, k.curl);
  ctx.lineWidth = LW * 2; ctx.strokeStyle = C.ink; ctx.stroke();
  for (const k of locks) {
    const c = k.chain, n = c.length;
    ctx.beginPath(); lockPath(ctx, c, k.w, k.curl);
    ctx.fillStyle = hairGrad(ctx, c[0].x, c[0].y, c[n - 1].x, c[n - 1].y, k.purple); ctx.fill();
  }
  // 发束之间的分缝细线
  for (const k of locks) {
    if (!k.seam) continue;
    const { L, R } = ribbonPts(k.chain, s => k.w * lerp(1, 0.8, s), 20);
    const side = k.seam > 0 ? R : L;
    ctx.beginPath();
    for (let i = 5; i <= 17; i++) { if (i === 5) ctx.moveTo(side[i][0], side[i][1]); else ctx.lineTo(side[i][0], side[i][1]); }
    ctx.lineWidth = 1.3; ctx.strokeStyle = 'rgba(20,34,96,0.75)'; ctx.lineCap = 'round'; ctx.stroke();
  }
}

// 头的正面。o: {yaw, eyes:'open'|'happy'|'wide', mouth, blink, ahoge, ahogeK, helmetK}
function drawHeadFront(ctx, o) {
  const yaw = o.yaw;
  const f = yaw * 10;
  // 脸
  const fp = facePts(yaw);
  shape(ctx, fp, C.skin);
  ctx.save(); ctx.beginPath(); spline(ctx, fp, true); ctx.clip();
  // 腮红
  ctx.fillStyle = 'rgba(255,140,140,0.42)';
  for (const sd of [-1, 1]) { ctx.beginPath(); ctx.ellipse(sd * 45 + f, -33, 10.5 * (sd * yaw > 0 ? 0.8 : 1), 5.6, 0, 0, Math.PI * 2); ctx.fill(); }
  // 刘海在脸上的投影
  ctx.beginPath(); spline(ctx, bangsPts(yaw).map(p => [p[0], p[1] + 5, p[2]]), true); ctx.fillStyle = 'rgba(214,140,130,0.32)'; ctx.fill();
  ctx.restore();
  // 眼睛
  const ey = -55;
  if (!o.worn) for (const sd of [-1, 1]) {
    const farSide = sd * yaw > 0;
    const rx = 14.6 * (farSide ? 1 - 0.2 * Math.abs(yaw) : 1 + 0.02 * Math.abs(yaw));
    drawEye(ctx, sd * 32.5 + f + (farSide ? -sd * 1.5 * Math.abs(yaw) : 0), ey, rx, 18.5, { closed: o.blink || 0, mode: o.eyes || 'open', side: sd, gaze: { x: yaw * 1.6 + (o.gazeX || 0), y: o.gazeY || 0 } });
  }
  drawMouth(ctx, f * 1.1, -22, o.mouth || 'smile', yaw);
  // 刘海 + 头顶
  const bp = bangsPts(yaw);
  shape(ctx, bp, C.hair);
  ctx.save(); ctx.beginPath(); spline(ctx, bp, true); ctx.clip();
  // 头顶高光带
  ctx.beginPath();
  const hs = yaw * 6;
  spline(ctx, [[-70 + hs, -112], [-40 + hs, -124], [-10 + hs, -127], [22 + hs, -124], [52 + hs, -116], [70 + hs, -106], [52 + hs, -108, 1], [44 + hs, -113], [30 + hs, -110, 1], [18 + hs, -118], [2 + hs, -113, 1], [-12 + hs, -120], [-28 + hs, -112, 1], [-44 + hs, -117], [-58 + hs, -106, 1]], true);
  ctx.fillStyle = 'rgba(96,150,240,0.38)'; ctx.fill();
  // 发丝线
  const b = yaw * 9, pr = -8 + yaw * 5;   // 发旋
  const st = 'rgba(20,34,96,0.7)';
  line(ctx, [[pr, -166], [pr + 8, -130], [14 + b, -92], [8 + b, -62]], 1.3, st);
  line(ctx, [[pr - 4, -164], [-22, -128], [-26 + b, -92], [-24 + b, -68]], 1.3, st);
  line(ctx, [[pr + 14, -162], [36, -128], [38 + b, -98]], 1.3, st);
  line(ctx, [[-44, -140], [-54 + b * 0.5, -100], [-50 + b, -62]], 1.3, st);
  line(ctx, [[52, -140], [60 + b * 0.5, -100], [56 + b, -60]], 1.3, st);
  ctx.restore();
  // 发箍、鳍、呆毛（戴着头盔时收起来）
  if (o.worn) return;
  drawHeadband(ctx, yaw);
  for (const sd of [-1, 1]) {
    ctx.save(); ctx.translate(sd * 79 + yaw * 4, -113); ctx.rotate(sd * -0.16);
    drawFin(ctx, sd, yaw); ctx.restore();
  }
  ctx.save(); ctx.translate(-6 + yaw * 5, -166); drawAhoge(ctx, o.ahoge || 0, o.ahogeK == null ? 1 : o.ahogeK); ctx.restore();
}

function backCapPts() {
  return [[-78, -30], [-88, -62], [-88, -98], [-74, -138], [-40, -163], [0, -169], [40, -163], [72, -140], [84, -104], [80, -70], [66, -40], [40, -16], [0, -6], [-44, -12]];
}
// 背面露出来的一点脸颊和耳朵（画在头发下面）
function drawCheekBack(ctx) {
  shape(ctx, [[52, -16], [72, -22], [85, -40], [86, -60], [78, -76], [58, -80], [46, -48]], C.skin);
}
// 头的背面（斜背面，脸朝画面右后方）：后脑勺本身和长发一起描边填色，这里只画上面的细节
function drawHeadBack(ctx, o) {
  const cp = backCapPts();
  ctx.save(); ctx.beginPath(); spline(ctx, cp, true); ctx.clip();
  ctx.beginPath(); spline(ctx, [[-72, -110], [-40, -124], [-6, -128], [28, -124], [60, -112], [44, -112, 1], [30, -118], [14, -112, 1], [-2, -120], [-20, -113, 1], [-38, -118], [-54, -108, 1]], true);
  ctx.fillStyle = 'rgba(96,150,240,0.32)'; ctx.fill();
  const st = 'rgba(20,34,96,0.7)';
  line(ctx, [[-6, -166], [-10, -120], [-14, -60], [-16, -10]], 1.3, st);
  line(ctx, [[-10, -164], [-40, -122], [-50, -62], [-50, -16]], 1.3, st);
  line(ctx, [[0, -164], [30, -124], [36, -66], [30, -18]], 1.3, st);
  line(ctx, [[20, -158], [58, -118], [62, -70]], 1.3, st);
  ctx.restore();
  // 发箍（从后面看只露出顶上一段荷叶边）
  ctx.save(); ctx.translate(10, 0); drawHeadbandBack(ctx); ctx.restore();
  for (const sd of [-1, 1]) {
    ctx.save(); ctx.translate(sd * 78 + 6, -112); ctx.rotate(sd * -0.16);
    drawFin(ctx, sd, sd > 0 ? 0.5 : -0.2); ctx.restore();
  }
  ctx.save(); ctx.translate(2, -166); ctx.scale(1, 1); drawAhoge(ctx, o.ahoge || 0, 1); ctx.restore();
}
function drawHeadbandBack(ctx) {
  const arc = [];
  for (let i = 0; i <= 30; i++) { const a = lerp(-Math.PI * 0.80, -Math.PI * 0.12, i / 30); arc.push({ x: 84 * Math.cos(a), y: -82 + 85 * Math.sin(a) }); }
  const outer = arc.map(p => { const dx = p.x, dy = p.y + 82, l = Math.hypot(dx, dy); return { x: p.x + dx / l * 11, y: p.y + dy / l * 11 }; });
  const ev = resampleEven(outer, 9);
  ctx.beginPath(); ctx.moveTo(arc[0].x, arc[0].y); ctx.lineTo(ev[0].x, ev[0].y); scallopsOn(ctx, ev, 3.4, 1);
  for (let i = arc.length - 1; i >= 0; i--) ctx.lineTo(arc[i].x, arc[i].y);
  ctx.closePath(); ctx.fillStyle = C.white; ctx.fill(); ctx.lineWidth = LW; ctx.lineJoin = 'round'; ctx.strokeStyle = C.ink; ctx.stroke();
  ctx.lineWidth = 1.2; ctx.strokeStyle = '#9fb0d8';
  for (let i = 1; i < ev.length - 1; i++) { const p = ev[i], dx = p.x, dy = p.y + 82, l = Math.hypot(dx, dy); ctx.beginPath(); ctx.moveTo(p.x - dx / l, p.y - dy / l); ctx.lineTo(p.x - dx / l * 7, p.y - dy / l * 7); ctx.stroke(); }
}

// ====================================================================
// 身体（连衣裙 + 围裙）。局部坐标 = 原版 torso：原点在胯，肩在 y≈-88。
// o: {sL, sR, neck, yaw, sway, lift}（sL/sR/neck 是局部坐标里的肩、脖子根）
// ====================================================================
const WAIST = -50, HEM = 8;

function dressGeom(o) {
  const sw = o.sway || 0, lf = o.lift || 0;
  const top = Math.min(o.sL.y, o.sR.y) - 5;
  const wl = -20, wr = 20;
  const hemL = { x: -55 + sw - lf * 3, y: HEM - 4 - lf * 3 }, hemR = { x: 55 + sw + lf * 3, y: HEM - 4 - lf * 3 }, hemC = { x: sw * 0.8, y: HEM + 5 - lf };
  return { top, wl, wr, hemL, hemR, hemC, sw, lf };
}
function skirtPts(g) {
  return [[g.wl, WAIST - 2, 1], [g.wl - 12, WAIST + 16], [lerp(g.wl - 12, g.hemL.x, 0.6), lerp(WAIST + 16, g.hemL.y, 0.55)], [g.hemL.x, g.hemL.y, 1],
    [lerp(g.hemL.x, g.hemC.x, 0.5), lerp(g.hemL.y, g.hemC.y, 0.72)], [g.hemC.x, g.hemC.y], [lerp(g.hemR.x, g.hemC.x, 0.5), lerp(g.hemR.y, g.hemC.y, 0.72)],
    [g.hemR.x, g.hemR.y, 1], [lerp(g.wr + 12, g.hemR.x, 0.6), lerp(WAIST + 16, g.hemR.y, 0.55)], [g.wr + 12, WAIST + 16], [g.wr, WAIST - 2, 1]];
}
function hemCurve(g, off) {
  // 裙摆下缘的中心线（向下偏 off）
  const p = [g.hemL, { x: lerp(g.hemL.x, g.hemC.x, 0.5), y: lerp(g.hemL.y, g.hemC.y, 0.72) }, g.hemC, { x: lerp(g.hemR.x, g.hemC.x, 0.5), y: lerp(g.hemR.y, g.hemC.y, 0.72) }, g.hemR];
  return sampleCurve(p, 24).map((q, i) => ({ x: q.x + (i / 24 - 0.5) * off * 0.5, y: q.y + off }));
}
function bodicePts(o, g) {
  const { sL, sR } = o;
  const n = o.neck;
  return [[sL.x - 5, sL.y - 2], [n.x - 13, g.top - 1], [n.x + 13, g.top - 1], [sR.x + 5, sR.y - 2], [sR.x + 8, sR.y + 13], [g.wr + 1, WAIST + 1, 1], [g.wl - 1, WAIST + 1, 1], [sL.x - 8, sL.y + 13]];
}

function drawWhale(ctx, s = 1) {
  ctx.save(); ctx.scale(s, s);
  ctx.beginPath();
  // 身子
  ctx.moveTo(-11, 1); ctx.bezierCurveTo(-11, -6, -3, -8, 3, -6); ctx.bezierCurveTo(7, -5, 8, -2, 10, -3);
  ctx.bezierCurveTo(10, -6, 9, -8, 12, -9); ctx.bezierCurveTo(12, -6, 14, -6, 15, -8); ctx.bezierCurveTo(16, -4, 13, -1, 11, 1);
  ctx.bezierCurveTo(8, 6, -2, 8, -8, 6); ctx.bezierCurveTo(-10, 5, -11, 3, -11, 1); ctx.closePath();
  ctx.fillStyle = '#8fc6ff'; ctx.fill();
  ctx.lineWidth = 1.1; ctx.strokeStyle = '#3f7fe0'; ctx.lineJoin = 'round'; ctx.stroke();
  ctx.fillStyle = '#2b5fcb'; ctx.beginPath(); ctx.arc(-6.5, 0.5, 1.1, 0, Math.PI * 2); ctx.fill();
  // 喷水
  ctx.lineWidth = 1.2; ctx.strokeStyle = '#6fb0ff'; ctx.lineCap = 'round';
  ctx.beginPath(); ctx.moveTo(-3, -9.5); ctx.quadraticCurveTo(-3, -13, -6.5, -13.5); ctx.stroke();
  ctx.beginPath(); ctx.moveTo(-2.4, -9.5); ctx.quadraticCurveTo(-2, -13, 1.2, -13.8); ctx.stroke();
  ctx.restore();
}

function drawBow(ctx, col = C.bow, light = C.bowLight, dark = C.bowDark, s = 1) {
  ctx.save(); ctx.scale(s, s);
  // 飘带
  shape(ctx, [[-2, 1, 1], [-9, 15], [-12, 19, 1], [-6, 17, 1], [-3, 20, 1], [0, 4, 1]], dark, LW * 0.8 / s);
  shape(ctx, [[2, 1, 1], [9, 15], [12, 19, 1], [6, 17, 1], [3, 20, 1], [0, 4, 1]], dark, LW * 0.8 / s);
  // 两个蝴蝶结圈
  for (const sd of [-1, 1]) {
    const pts = [[0, 0, 1], [sd * 8, -7], [sd * 17, -9], [sd * 19, 0], [sd * 17, 8], [sd * 8, 6]];
    shape(ctx, pts, col, LW * 0.8 / s);
    line(ctx, [[sd * 4, 0], [sd * 12, -1.5]], 1.1 / s, dark);
    ctx.beginPath(); ctx.ellipse(sd * 12.5, -4.2, 3.6, 1.6, sd * -0.3, 0, Math.PI * 2); ctx.fillStyle = light; ctx.fill();
  }
  // 结
  ctx.beginPath(); ctx.roundRect(-4, -4.5, 8, 9, 2.6); ctx.fillStyle = col; ctx.fill(); ctx.lineWidth = LW * 0.8 / s; ctx.strokeStyle = C.ink; ctx.stroke();
  ctx.restore();
}

function drawRuffle(ctx, g) {
  // 裙摆底下的白色荷叶边（先画，裙子压在上面）
  const top = hemCurve(g, -3), bot = resampleEven(hemCurve(g, 9).map(p => p), 9);
  // 两头外扩一点
  bot[0].x -= 2.5; bot[bot.length - 1].x += 2.5;
  ctx.beginPath(); ctx.moveTo(top[0].x, top[0].y); ctx.lineTo(bot[0].x, bot[0].y);
  scallopsOn(ctx, bot, 2.6, -1);
  for (let i = top.length - 1; i >= 0; i--) ctx.lineTo(top[i].x, top[i].y);
  ctx.closePath(); ctx.fillStyle = C.white; ctx.fill(); ctx.lineWidth = LW; ctx.lineJoin = 'round'; ctx.strokeStyle = C.ink; ctx.stroke();
  ctx.lineWidth = 1.1; ctx.strokeStyle = '#9fb0d8'; ctx.lineCap = 'round';
  for (let i = 1; i < bot.length - 1; i++) { ctx.beginPath(); ctx.moveTo(bot[i].x, bot[i].y - 1); ctx.lineTo(bot[i].x * 0.985, bot[i].y - 7); ctx.stroke(); }
}

function drawDressFront(ctx, o) {
  const g = dressGeom(o), yaw = o.yaw || 0, ax = yaw * 7 + g.sw * 0.5;
  drawRuffle(ctx, g);
  // 裙子
  const sp = skirtPts(g);
  shape(ctx, sp, C.dress);
  ctx.save(); ctx.beginPath(); spline(ctx, sp, true); ctx.clip();
  // 裙褶暗部
  ctx.fillStyle = C.dressDark;
  for (const x of [-38, 36]) { ctx.beginPath(); spline(ctx, [[x * 0.5, WAIST + 6, 1], [x + g.sw - 5, HEM + 6], [x + g.sw + 7, HEM + 6, 1]], true); ctx.fill(); }
  ctx.restore();
  // 上身
  const bp = bodicePts(o, g);
  shape(ctx, bp, C.dress);
  // 围裙下摆（带荷叶边的圆角 U 形）
  const aw = 27, ab = HEM - 12 - g.lf * 0.6, asx = g.sw * 0.55;
  const U = sampleCurve([{ x: ax - aw + 3, y: WAIST + 2 }, { x: ax - aw - 2 + asx * 0.5, y: WAIST + 18 }, { x: ax - aw + 3 + asx, y: ab - 10 }, { x: ax - 12 + asx, y: ab }, { x: ax + 12 + asx, y: ab }, { x: ax + aw - 3 + asx, y: ab - 10 }, { x: ax + aw + 2 + asx * 0.5, y: WAIST + 18 }, { x: ax + aw - 3, y: WAIST + 2 }], 40);
  const ev = resampleEven(U, 13);
  ctx.beginPath(); ctx.moveTo(ev[0].x, ev[0].y); scallopsOn(ctx, ev, 2.4, -1); ctx.closePath();
  ctx.fillStyle = C.white; ctx.fill(); ctx.lineWidth = LW; ctx.lineJoin = 'round'; ctx.strokeStyle = C.ink; ctx.stroke();
  // 荷叶边内侧的缝线
  const inner = U.map(p => ({ x: lerp(p.x, ax + asx * 0.6, 0.17), y: lerp(p.y, WAIST + 4, 0.13) }));
  ctx.beginPath(); inner.forEach((p, i) => i ? ctx.lineTo(p.x, p.y) : ctx.moveTo(p.x, p.y)); ctx.lineWidth = 1.1; ctx.strokeStyle = '#a9b8dc'; ctx.stroke();
  // 鲸鱼徽记（不跟身体镜像）
  ctx.save(); ctx.translate(ax + asx * 0.7, lerp(WAIST, ab, 0.56)); drawWhale(ctx, 0.92); ctx.restore();
  // 围裙上片（胸前）+ 肩带荷叶边
  const n = o.neck, bx = n.x + yaw * 5;
  for (const sd of [-1, 1]) {
    const a = { x: bx + sd * 15, y: g.top + 2 }, b = { x: ax + sd * 13, y: WAIST - 2 };
    const pts = resampleEven([a, { x: lerp(a.x, b.x, 0.5) + sd * 3, y: lerp(a.y, b.y, 0.5) }, b], 5);
    ctx.beginPath(); ctx.moveTo(pts[0].x - sd * 3, pts[0].y); ctx.lineTo(pts[0].x, pts[0].y); scallopsOn(ctx, pts, 2.2, sd); ctx.lineTo(b.x - sd * 4, b.y); ctx.closePath();
    ctx.fillStyle = C.white; ctx.fill(); ctx.lineWidth = LW * 0.85; ctx.strokeStyle = C.ink; ctx.stroke();
  }
  shape(ctx, [[bx - 13, g.top + 3, 1], [bx + 13, g.top + 3, 1], [ax + 12, WAIST - 1, 1], [ax - 12, WAIST - 1, 1]], C.white, LW * 0.85);
  // 腰带
  ctx.beginPath(); ctx.roundRect(g.wl - 2.5, WAIST - 4.5, g.wr - g.wl + 5, 8.5, 2.5); ctx.fillStyle = C.white; ctx.fill(); ctx.lineWidth = LW * 0.85; ctx.strokeStyle = C.ink; ctx.stroke();
  ctx.beginPath(); ctx.arc(g.wr - 4 + yaw * 2, WAIST - 0.3, 2.3, 0, Math.PI * 2); ctx.fillStyle = C.bow; ctx.fill(); ctx.lineWidth = 1; ctx.stroke();
}

// 领子和领结：画在脖子上面。o 同上
function drawCollar(ctx, o) {
  const g = dressGeom(o), yaw = o.yaw || 0, n = o.neck, bx = n.x + yaw * 4;
  for (const sd of [-1, 1]) {
    shape(ctx, [[bx, g.top + 5, 1], [bx + sd * 7, g.top - 2.5], [bx + sd * 15.5, g.top - 1], [bx + sd * 14, g.top + 6], [bx + sd * 6, g.top + 9.5, 1]], C.white, LW * 0.85);
  }
  ctx.save(); ctx.translate(bx + yaw * 1.5, g.top + 11); drawBow(ctx, C.bow, C.bowLight, C.bowDark, 0.78); ctx.restore();
}

function drawDressBack(ctx, o) {
  const g = dressGeom(o);
  drawRuffle(ctx, g);
  const sp = skirtPts(g);
  shape(ctx, sp, C.dress);
  ctx.save(); ctx.beginPath(); spline(ctx, sp, true); ctx.clip();
  ctx.fillStyle = C.dressDark;
  for (const x of [-36, 4, 38]) { ctx.beginPath(); spline(ctx, [[x * 0.5, WAIST + 6, 1], [x + g.sw - 5, HEM + 6], [x + g.sw + 6, HEM + 6, 1]], true); ctx.fill(); }
  ctx.restore();
  const bp = bodicePts(o, g);
  shape(ctx, bp, C.dress);
  // 背后交叉的围裙带
  ctx.save(); ctx.beginPath(); spline(ctx, bp, true); ctx.clip();
  for (const sd of [-1, 1]) limb(ctx, [{ x: o.neck.x + sd * 15, y: g.top - 2 }, { x: -sd * 14, y: WAIST }], 6.5, C.white, { cap: 'butt' });
  ctx.restore();
  ctx.beginPath(); ctx.roundRect(g.wl - 2.5, WAIST - 4.5, g.wr - g.wl + 5, 8.5, 2.5); ctx.fillStyle = C.white; ctx.fill(); ctx.lineWidth = LW * 0.85; ctx.strokeStyle = C.ink; ctx.stroke();
  // 腰后的大蝴蝶结
  ctx.save(); ctx.translate(g.sw * 0.3, WAIST + 2); drawBow(ctx, C.white, '#ffffff', C.whiteShade, 1.25); ctx.restore();
}

// ====================================================================
// 四肢（世界坐标）
// ====================================================================
const ARM_W = 14.5, LEG_W = 17.5;

function upperArmCurve(arm) {
  // 长的上臂稍微带一点弧度，短的就是直的
  const { S, E } = arm; const dx = E.x - S.x, dy = E.y - S.y, l = Math.hypot(dx, dy);
  const bow = l > 80 ? (l - 80) * 0.16 * (arm.bowSide || 1) : 0;
  return [S, { x: (S.x + E.x) / 2 - dy / l * bow, y: (S.y + E.y) / 2 + dx / l * bow }, E];
}
function drawUpperArm(ctx, arm, back) {
  const pts = upperArmCurve(arm);
  limb(ctx, pts, ARM_W, C.skin);
  // 泡泡袖：肩上的一个小鼓包 + 白色荷叶袖口
  const { S } = arm; const dx = pts[1].x - S.x, dy = pts[1].y - S.y, l = Math.hypot(dx, dy) || 1, ux = dx / l, uy = dy / l;
  const ang = Math.atan2(uy, ux);
  ctx.save(); ctx.translate(S.x, S.y); ctx.rotate(ang);
  // 袖口荷叶边
  const fr = [];
  for (let i = 0; i <= 4; i++) fr.push({ x: 19.5, y: lerp(-11.5, 11.5, i / 4) });
  ctx.beginPath(); ctx.moveTo(13, -11.5); ctx.lineTo(fr[0].x, fr[0].y); scallopsOn(ctx, fr, 2.3, 1); ctx.lineTo(13, 11.5); ctx.closePath();
  ctx.fillStyle = C.white; ctx.fill(); ctx.lineWidth = LW * 0.85; ctx.lineJoin = 'round'; ctx.strokeStyle = C.ink; ctx.stroke();
  // 鼓包
  shape(ctx, [[-9, 0], [-6, -11], [4, -14.5], [14, -13], [18.5, -6], [18.5, 6], [14, 13], [4, 14.5], [-6, 11]], C.dress);
  ctx.beginPath(); ctx.ellipse(5, -7.5, 6, 2.6, -0.2, 0, Math.PI * 2); ctx.fillStyle = 'rgba(90,120,210,0.55)'; ctx.fill();
  ctx.restore();
}
function drawForearm(ctx, arm) {
  const { S, E, W } = arm;
  if (Math.hypot(W.x - E.x, W.y - E.y) < 1.5) return;
  // 先填色盖住上臂末端的描边，再只描两条侧边；侧边在上臂胶囊里面的那段不画
  limb(ctx, [E, W], ARM_W, C.skin, { noInk: true });
  ctx.save();
  ctx.beginPath(); ctx.rect(-4000, -4000, 8000, 8000);
  const uc = upperArmCurve(arm);
  capsulePath(ctx, uc[1], E, ARM_W / 2 - LW / 2 + 0.05);
  ctx.clip('evenodd');
  const dx = W.x - E.x, dy = W.y - E.y, l = Math.hypot(dx, dy), nx = -dy / l * ARM_W / 2, ny = dx / l * ARM_W / 2;
  ctx.beginPath();
  ctx.moveTo(E.x + nx, E.y + ny); ctx.lineTo(W.x + nx, W.y + ny);
  ctx.moveTo(E.x - nx, E.y - ny); ctx.lineTo(W.x - nx, W.y - ny);
  ctx.lineWidth = LW; ctx.lineCap = 'round'; ctx.strokeStyle = C.ink; ctx.stroke();
  ctx.restore();
}
function drawHand(ctx, arm) {
  const { W, hd } = arm; const ang = Math.atan2(hd.y, hd.x), ts = arm.thumb || 1;
  ctx.save(); ctx.translate(W.x, W.y); ctx.rotate(ang); ctx.scale(1, ts);
  if (arm.grip) {
    // 握拳
    const pts = [[-3, -7.4, 1], [6, -10.5], [15, -9.5], [20.5, -3], [20, 5], [14, 10], [5, 10], [-3, 7.4, 1]];
    ctx.beginPath(); spline(ctx, pts, true); ctx.fillStyle = C.skin; ctx.fill();
    ctx.beginPath(); spline(ctx, pts, false); ctx.lineWidth = LW; ctx.lineJoin = 'round'; ctx.lineCap = 'round'; ctx.strokeStyle = C.ink; ctx.stroke();
    line(ctx, [[19.5, -2], [14.5, -1.5]], 1.2); line(ctx, [[19.6, 3], [14.8, 3.2]], 1.2);
    // 大拇指压在外面
    shape(ctx, [[4, 3], [10, 1.5], [15, 4.5], [13, 8.5], [6, 8]], C.skin, LW * 0.8);
  } else {
    // 大拇指
    limb(ctx, [{ x: 4, y: 5 }, { x: 11, y: 12.5 }], 7.6, C.skin);
    // 手掌 + 并拢的手指（连指手套一样的圆手）
    const pts = [[-3, -7.4, 1], [5, -10], [15, -10.2], [23, -6.5], [25.5, 0], [23, 6.5], [15, 9.4], [5, 9], [-3, 7.4, 1]];
    ctx.beginPath(); spline(ctx, pts, true); ctx.fillStyle = C.skin; ctx.fill();
    ctx.beginPath(); spline(ctx, pts, false); ctx.lineWidth = LW; ctx.lineJoin = 'round'; ctx.lineCap = 'round'; ctx.strokeStyle = C.ink; ctx.stroke();
    line(ctx, [[25, -2.6], [19.5, -2.8]], 1.2); line(ctx, [[25, 2.6], [19.5, 2.4]], 1.2);
  }
  ctx.restore();
}

// 腿：leg = {H, K, A, fwd:{x,y}（脚尖方向）, down:{x,y}}
function drawLeg(ctx, leg) {
  const { H, K, A } = leg;
  limb(ctx, [H, K, A], LEG_W, C.skin);
  // 白袜子：小腿下半截
  const t0 = 0.56;
  const q = t => { const u = 1 - t; return { x: u * u * H.x + 2 * u * t * K.x + t * t * A.x, y: u * u * H.y + 2 * u * t * K.y + t * t * A.y }; };
  const sPts = []; for (let i = 0; i <= 6; i++) sPts.push(q(lerp(t0, 1, i / 6)));
  ctx.lineCap = 'butt'; ctx.lineJoin = 'round';
  ctx.beginPath(); sPts.forEach((p, i) => i ? ctx.lineTo(p.x, p.y) : ctx.moveTo(p.x, p.y)); ctx.strokeStyle = C.ink; ctx.lineWidth = LEG_W + LW; ctx.stroke();
  ctx.beginPath(); sPts.forEach((p, i) => i ? ctx.lineTo(p.x, p.y) : ctx.moveTo(p.x, p.y)); ctx.strokeStyle = C.white; ctx.lineWidth = LEG_W - LW; ctx.stroke();
  // 袜口荷叶边
  const a = sPts[0], b = sPts[1]; let dx = b.x - a.x, dy = b.y - a.y; const l = Math.hypot(dx, dy) || 1; dx /= l; dy /= l;
  ctx.save(); ctx.translate(a.x, a.y); ctx.rotate(Math.atan2(dy, dx));
  const fr = []; for (let i = 0; i <= 3; i++) fr.push({ x: -1.5, y: lerp(-LEG_W / 2 - 2, LEG_W / 2 + 2, i / 3) });
  ctx.beginPath(); ctx.moveTo(4.5, -LEG_W / 2 - 1.5); ctx.lineTo(fr[0].x, fr[0].y); scallopsOn(ctx, fr, 2.3, -1); ctx.lineTo(4.5, LEG_W / 2 + 1.5); ctx.closePath();
  ctx.fillStyle = C.white; ctx.fill(); ctx.lineWidth = LW * 0.85; ctx.strokeStyle = C.ink; ctx.stroke();
  ctx.restore();
  // 玛丽珍鞋
  const f = leg.fwd, d = leg.down;
  ctx.save(); ctx.transform(f.x, f.y, d.x, d.y, A.x, A.y);
  shape(ctx, [[-11.5, 3], [-11, 12], [-4, 15.5, 0], [10, 15.5], [21, 13.5], [24.5, 7], [20, 0.5], [11, -1.5], [8, 4], [-1, 5.5], [-8, 2]], C.shoe);
  ctx.beginPath(); ctx.ellipse(16.5, 4.8, 4.2, 1.9, 0.25, 0, Math.PI * 2); ctx.fillStyle = C.shoeLight; ctx.fill();
  // 鞋带
  limb(ctx, [{ x: -8.5, y: -1 }, { x: 8.5, y: -1.5 }], 6.2, C.shoe, { cap: 'butt' });
  ctx.restore();
}

function drawNeck(ctx, a, b) {
  limb(ctx, [a, b], 19, C.skin, { cap: 'butt' });
  // 下巴投下的一点阴影
  ctx.save(); ctx.lineCap = 'butt';
  ctx.beginPath(); ctx.moveTo(lerp(a.x, b.x, 0.45), lerp(a.y, b.y, 0.45)); ctx.lineTo(b.x, b.y); ctx.strokeStyle = C.skinShade; ctx.lineWidth = 19 - LW; ctx.stroke();
  ctx.restore();
}

if (typeof module !== 'undefined') module.exports = {};
