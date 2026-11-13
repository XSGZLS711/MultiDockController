'use strict';
// 常驻流程：啾啾住在控制器上。没磁盘时在屏幕里睡觉，磁盘送到就从屏幕里出来；
// 没活时摘了头盔待机，有活戴头盔干活，每半个周期吃一个菠菜叶包的三角米团，磁盘用完回屏幕。
// 摘戴头盔和干活用原版的帧；待机、吃米团、挥手是在原版站姿上自己摆的姿势（手臂用两段骨骼去够目标点）。

const rawOf = (clip, f) => SK.anims[clip][f].map(e => e.slice());
const symOf = e => SK.symbols[e[0]];
function shiftRaw(raw, dx, dy, pred) { for (const e of raw) if (!pred || pred(symOf(e))) { e[6] += dx; e[7] += dy; } return raw; }
function lerpRaw(A, B, t) { return A.map((a, i) => { const o = a.slice(), b = B[i]; for (let k = 2; k < 8; k++) o[k] = lerp(a[k], b[k], t); o[1] = t < 0.5 ? a[1] : b[1]; return o; }); }
// 右臂（画面右边那条）整条挪到身体前面：捧东西的时候两只手都要在身前
function armsFront(raw) { const o = [0, 1, 11, 12, 2, 3, 4, 5, 6, 13, 7, 8, 9, 10]; return o.map(i => raw[i]); }
const ramp = (i, a, b) => smooth(clamp((i - a) / (b - a), 0, 1));
const rnd = n => { const x = Math.sin(n * 127.1 + 311.7) * 43758.5453; return x - Math.floor(x); };

let PLAT = null, RELAX = null;      // 台子上的两个站姿：原版戴头盔前那一下（手臂张开）、放松站着
const HIP = { x: 71.14, y: -163.7 };   // 站在台子上时胯的位置
const CHEST = { x: HIP.x + 14, y: HIP.y - 70 }, FEET = { x: HIP.x, y: HIP.y + 64 };
const SCREEN = { x: -221.1, y: -285.6 };  // 左边那块屏幕的中心（角色坐标）

// 手臂去够一个点。o = {x, y（手腕目标，相对胯，画面坐标）, ang（手指朝向，度：0 朝下、90 朝左、180 朝上、-90 朝右）, frame（手型）,
//   l1, l2（上臂、小臂长度，默认 ARM_L）, elbow（'down' 手肘朝下；默认朝外）, bend（±1 直接指定手肘在哪一侧）, front（整条手臂画到最前面）,
//   via（±1 上臂转的方向）, curl（0..1 小臂从身前翻上来，中途缩短这么多）}，w = 0..1 混合（可略大于 1）。
// 混合按「关节角度」插值（上臂和小臂各自从放松的角度转到目标角度，长度也一起过渡），不是把肘、腕的位置直线拉过去：
// 这样中间每一帧上臂、小臂的长度都是对的，手腕走的是一段弧线，手肘不会突然翻到另一边。
const ARM_L = [54, 38];
const angTo = (a, b) => { let d = b - a; while (d > Math.PI) d -= 2 * Math.PI; while (d < -Math.PI) d += 2 * Math.PI; return d; };
function armPose(sk, k, o, w) {
  if (!o || w <= 0) return;
  // w 可以略大于 1（缓动冲过头）：角度跟着冲过去一点再回来，长度、手型按 1 算
  w = clamp(w, 0, 1.12); const wl = Math.min(w, 1);
  const arm = sk.lr[k], S = arm.S, L1 = o.l1 || ARM_L[0], L2 = o.l2 || ARM_L[1];
  // 目标姿势：两段骨骼去够手腕目标（够不到就伸直指过去）
  const Wt = { x: sk.hips.x + o.x, y: sk.hips.y + o.y };
  const dx = Wt.x - S.x, dy = Wt.y - S.y, d = Math.hypot(dx, dy) || 1, dd = clamp(d, Math.abs(L1 - L2) + 1, L1 + L2 - 0.01);
  const a = (L1 * L1 - L2 * L2 + dd * dd) / (2 * dd), h = Math.sqrt(Math.max(0, L1 * L1 - a * a)), ux = dx / d, uy = dy / d;
  const cand = [1, -1].map(bb => ({ x: S.x + ux * a - uy * h * bb, y: S.y + uy * a + ux * h * bb, bb }));
  const side = k ? 1 : -1;
  let E1;
  if (o.bend) E1 = cand[0].bb === o.bend ? cand[0] : cand[1];
  else if (o.elbow === 'down') E1 = cand[0].y >= cand[1].y ? cand[0] : cand[1];
  else { const sc = e => (e.x - S.x) * side + (e.y - S.y) * 0.8; E1 = sc(cand[0]) >= sc(cand[1]) ? cand[0] : cand[1]; }
  const W1 = { x: S.x + ux * dd, y: S.y + uy * dd };
  // 关节角度插值
  const r1 = Math.hypot(arm.E.x - S.x, arm.E.y - S.y), r2 = Math.hypot(arm.W.x - arm.E.x, arm.W.y - arm.E.y);
  const a10 = Math.atan2(arm.E.y - S.y, arm.E.x - S.x), a20 = Math.atan2(arm.W.y - arm.E.y, arm.W.x - arm.E.x);
  const a11 = Math.atan2(E1.y - S.y, E1.x - S.x), a21 = Math.atan2(W1.y - E1.y, W1.x - E1.x);
  let d1 = angTo(a10, a11), d2 = angTo(a20, a21);
  // 上臂转的方向：默认走外侧（不从身体前面绕过去）
  if (o.via) { if (Math.sign(d1) !== o.via && Math.abs(d1) > 0.2) d1 += o.via * 2 * Math.PI; }
  // curl：小臂从身前翻上来（像握拳打气、端东西），中途小臂朝着镜头，画短一些
  if (o.curl && Math.sign(d2) !== side && Math.abs(d2) > 0.2) d2 += side * 2 * Math.PI;
  const a1 = a10 + d1 * w, a2 = a20 + d2 * w, l1 = lerp(r1, L1, wl), l2 = lerp(r2, L2, wl) * (1 - (o.curl || 0) * Math.sin(Math.PI * wl));
  const E = { x: S.x + Math.cos(a1) * l1, y: S.y + Math.sin(a1) * l1 }, W = { x: E.x + Math.cos(a2) * l2, y: E.y + Math.sin(a2) * l2 };
  // 手：手腕弯的角度（手指方向相对小臂）从放松时的弯度过渡到目标的弯度，手跟着小臂一起转，
  // 中间不会出现手腕折到背面去的帧；手型过半时换
  const m = k ? -1 : 1, th0 = Math.atan2(-arm.hm.c, arm.hm.d), th1 = (o.ang || 0) * Math.PI / 180;
  const b0 = angTo(a20, th0 + Math.PI / 2), b1 = angTo(a21, th1 + Math.PI / 2);
  const th = a2 + b0 + angTo(b0, b1) * w - Math.PI / 2, fr = wl > 0.5 && o.frame != null ? o.frame : arm.handFrame;
  const hm = { a: m * Math.cos(th), b: m * Math.sin(th), c: -Math.sin(th), d: Math.cos(th), tx: 0, ty: 0 };
  const wr = WRIST[fr] || [0, 0], q = ap(hm, wr[0], wr[1]); hm.tx = W.x - q.x; hm.ty = W.y - q.y;
  arm.E = E; arm.W = W; arm.hm = hm; arm.handFrame = fr;
  // 举到头旁边的手臂整条画在最前面（不然上臂和泡泡袖压在头发下面，看着像手从头发里长出来）
  if (o.front && wl > 0.2) armToFront(sk, k, true);
}

// 在台子上摆一个姿势。o: base（0 放松 .. 1 手臂张开）、bob（上身起伏）、hop（整个人上下）、tilt（歪头，度）、flip（脸朝左）、
// arms [左, 右]、aw（手臂混合 0..1）、front（右臂在身前）、expr、props、xf、fx、scene
function pose(o) {
  let raw = o.base ? lerpRaw(RELAX, PLAT, o.base) : RELAX.map(e => e.slice());
  if (o.bob) shiftRaw(raw, 0, o.bob, s => s !== 'leg');
  if (o.hop) shiftRaw(raw, 0, o.hop);
  if (o.front) raw = armsFront(raw);
  const sk = skeletonRaw(raw, true);
  sk.clip = 'flow'; sk.f = 0; sk.hk = 0;
  if (o.tilt) sk.head.tilt += o.tilt * Math.PI / 180;
  if (o.flip) sk.head.flip = true;
  if (o.body) rigBody(sk, o.body);
  if (o.arms) {
    const aw = o.aw == null ? 1 : o.aw;
    for (let k = 0; k < 2; k++) { let t = o.arms[k]; if (typeof t === 'function') t = t(sk); if (t) armPose(sk, k, t, t.w == null ? (Array.isArray(aw) ? aw[k] : aw) : t.w); }
  }
  sk.expr = o.expr || {}; sk.props = o.props; sk.xf = o.xf; sk.fx = o.fx;
  sk.scene = Object.assign({ bg: 'off', rail: true }, o.scene);
  return sk;
}
const breathe = i => 1.3 * Math.sin(i * 2 * Math.PI / 75);
const blinkAt = (i, list) => { for (const b of list) { if (i === b || i === b + 2) return 0.55; if (i === b + 1) return 1; } return 0; };

// ---------------- 道具 ----------------
function star4(ctx, x, y, r, col) {
  ctx.beginPath();
  for (let i = 0; i < 8; i++) { const a = i * Math.PI / 4, rr = i % 2 ? r * 0.28 : r; ctx.lineTo(x + Math.cos(a) * rr, y + Math.sin(a) * rr); }
  ctx.closePath(); ctx.fillStyle = col; ctx.fill();
}
// 数据磁盘（示意画法）
function drawDisk(ctx, s, glow) {
  ctx.save(); ctx.scale(s, s);
  if (glow) { ctx.shadowColor = 'rgba(120,220,255,0.9)'; ctx.shadowBlur = 14 * glow; }
  ctx.beginPath(); ctx.moveTo(-13, -13); ctx.lineTo(9, -13); ctx.lineTo(13, -9); ctx.lineTo(13, 13); ctx.lineTo(-13, 13); ctx.closePath();
  ctx.fillStyle = '#3bb4ea'; ctx.fill(); ctx.shadowBlur = 0;
  ctx.lineWidth = LW; ctx.lineJoin = 'round'; ctx.strokeStyle = C.ink; ctx.stroke();
  ctx.fillStyle = '#1c2a6b'; ctx.fillRect(-7, -12, 12, 8); ctx.fillStyle = '#bfe9ff'; ctx.fillRect(0.5, -11, 3, 6);
  ctx.fillStyle = '#f4fbff'; ctx.fillRect(-8.5, 0, 17, 11);
  ctx.strokeStyle = '#8fb9da'; ctx.lineWidth = 1.2; ctx.beginPath(); ctx.moveTo(-6, 4); ctx.lineTo(6, 4); ctx.moveTo(-6, 7.5); ctx.lineTo(3, 7.5); ctx.stroke();
  ctx.restore();
}
// 菠菜叶包着的三角米团。bites = 已经咬了几口（0..2）
const BITES = [[[-1, -27, 12.5], [9, -19, 7]], [[13, -10, 14], [-4, -13, 9.5]]];
function drawRiceBall(ctx, bites = 0, s = 1) {
  ctx.save(); ctx.scale(s, s); ctx.lineJoin = 'round'; ctx.lineCap = 'round';
  const tri = () => { ctx.beginPath(); ctx.moveTo(-9, -19); ctx.arcTo(0, -31, 9, -19, 9.5); ctx.arcTo(31, 20, 12, 20, 9.5); ctx.arcTo(-31, 20, -22, 5, 9.5); ctx.closePath(); };
  const cuts = BITES.slice(0, bites).flat();
  ctx.save();
  for (const [x, y, r] of cuts) { ctx.beginPath(); ctx.rect(-80, -80, 160, 160); ctx.arc(x, y, r, 0, Math.PI * 2); ctx.clip('evenodd'); }
  tri(); ctx.fillStyle = '#fffdf7'; ctx.fill();
  ctx.save(); tri(); ctx.clip();
  // 米粒
  ctx.strokeStyle = '#d3d9ea'; ctx.lineWidth = 1.3;
  for (const [x, y, a] of [[-4, -17, 0.4], [4, -13, -0.5], [-9, -8, -0.3], [1, -6, 0.7], [9, -4, 0.2], [-14, 1, 0.5], [15, 5, -0.6]]) { ctx.beginPath(); ctx.moveTo(x - Math.cos(a) * 2, y - Math.sin(a) * 2); ctx.lineTo(x + Math.cos(a) * 2, y + Math.sin(a) * 2); ctx.stroke(); }
  // 菠菜叶：从底下往上包住大半个米团
  ctx.beginPath(); ctx.moveTo(-34, 26); ctx.lineTo(-27, 13); ctx.bezierCurveTo(-18, 15, -12, 5, 0, 3); ctx.bezierCurveTo(12, 5, 18, 15, 27, 13); ctx.lineTo(34, 26); ctx.closePath();
  const g = ctx.createLinearGradient(0, 3, 0, 22); g.addColorStop(0, '#4cb154'); g.addColorStop(1, '#2f8a43');
  ctx.fillStyle = g; ctx.fill(); ctx.lineWidth = LW * 0.8; ctx.strokeStyle = C.ink; ctx.stroke();
  ctx.strokeStyle = '#9fe07d'; ctx.lineWidth = 1.4;
  ctx.beginPath(); ctx.moveTo(0, 20); ctx.lineTo(0, 7);
  for (const [y, dx, dy] of [[17, 13, -5], [12, 9, -5]]) { ctx.moveTo(0, y); ctx.lineTo(dx, y + dy); ctx.moveTo(0, y); ctx.lineTo(-dx, y + dy); }
  ctx.stroke();
  ctx.restore();
  tri(); ctx.lineWidth = LW; ctx.strokeStyle = C.ink; ctx.stroke();
  // 咬过的缺口也描边
  ctx.save(); tri(); ctx.clip();
  for (const [x, y, r] of cuts) { ctx.beginPath(); ctx.arc(x, y, r, 0, Math.PI * 2); ctx.lineWidth = LW * 2; ctx.strokeStyle = C.ink; ctx.stroke(); }
  ctx.restore();
  ctx.restore();
  ctx.restore();
}
// 托着米团的手（米团自己的坐标，未乘 BS）：手掌在米团底下托着，四根手指从米团后面绕上去、在右边沿露出指尖，
// 大拇指压在菠菜叶前面。小臂接在手掌左下角 GRIP_L。
// part：'back' 手掌和手指（画在米团后面，先墨线后填色）、'skin' 只填手掌的肤色（盖住小臂两条边线在手掌里的那段，手腕就是连着的）、
// 'front' 大拇指（画在米团前面）
const GRIP_L = { x: -4, y: 25.5 };
const GRIP_PALM = { x: 3, y: 24.5, rx: 18.5, ry: 9.6, rot: -0.12 };
const GRIP_TIPS = [[22.5, -1.5, 4.4], [25.8, 5.8, 4.4], [28.2, 13, 4.3]];
function riceTri(ctx) { ctx.beginPath(); ctx.moveTo(-9, -19); ctx.arcTo(0, -31, 9, -19, 9.5); ctx.arcTo(31, 20, 12, 20, 9.5); ctx.arcTo(-31, 20, -22, 5, 9.5); ctx.closePath(); }
function drawGrip(ctx, part, bs) {
  const lw = LW / bs, P = GRIP_PALM;
  const palm = (shrink = 0) => { ctx.beginPath(); ctx.ellipse(P.x, P.y, P.rx - shrink, P.ry - shrink, P.rot, 0, Math.PI * 2); };
  const band = () => { ctx.beginPath(); capsulePath(ctx, { x: 13, y: 18 }, { x: 21, y: 1 }, 7.5); };
  const tips = () => { ctx.beginPath(); for (const [x, y, r] of GRIP_TIPS) { ctx.moveTo(x + r, y); ctx.arc(x, y, r, 0, Math.PI * 2); } };
  ctx.save(); ctx.lineJoin = 'round'; ctx.lineCap = 'round';
  if (part === 'back') {
    ctx.strokeStyle = C.ink; ctx.lineWidth = lw * 2;
    for (const f of [palm, band, tips]) { f(); ctx.stroke(); }
    ctx.fillStyle = C.skin;
    for (const f of [palm, band, tips]) { f(); ctx.fill(); }
    // 指缝：指尖之间两道短线
    ctx.strokeStyle = C.ink; ctx.lineWidth = LW2 / bs;
    ctx.beginPath(); ctx.moveTo(21.5, 2.8); ctx.lineTo(24.6, 2.0); ctx.moveTo(24.4, 10); ctx.lineTo(27.4, 9.4); ctx.stroke();
  } else if (part === 'skin') {
    palm(lw); ctx.fillStyle = C.skin; ctx.fill();
  } else {
    const th = () => { ctx.beginPath(); ctx.moveTo(-12, 25); ctx.quadraticCurveTo(-11.8, 17, -6.2, 12); };
    th(); ctx.lineWidth = 9.4 + lw * 2; ctx.strokeStyle = C.ink; ctx.stroke();
    th(); ctx.lineWidth = 9.4; ctx.strokeStyle = C.skin; ctx.stroke();
    // 拇指根和手掌连着：米团下面露出来的那块手掌重新填一遍肤色，盖掉拇指根上的描边
    ctx.save(); ctx.beginPath(); ctx.rect(-80, -80, 160, 160); riceTri(ctx); ctx.clip('evenodd');
    palm(lw); ctx.fillStyle = C.skin; ctx.fill(); ctx.restore();
  }
  ctx.restore();
}
function drawNote(ctx, x, y, s, a) {
  ctx.save(); ctx.translate(x, y); ctx.scale(s, s); ctx.globalAlpha = a; ctx.lineJoin = 'round'; ctx.lineCap = 'round';
  const p = () => { ctx.beginPath(); ctx.ellipse(-3, 8, 5, 3.8, -0.4, 0, Math.PI * 2); ctx.moveTo(1.2, 7); ctx.lineTo(1.2, -9); ctx.quadraticCurveTo(7, -7, 8, -1); };
  p(); ctx.lineWidth = 5.4; ctx.strokeStyle = C.ink; ctx.stroke(); ctx.fillStyle = C.ink; ctx.fill();
  p(); ctx.lineWidth = 2.2; ctx.strokeStyle = '#bfe6ff'; ctx.stroke(); ctx.beginPath(); ctx.ellipse(-3, 8, 4, 2.8, -0.4, 0, Math.PI * 2); ctx.fillStyle = '#bfe6ff'; ctx.fill();
  ctx.restore();
}
function drawOrb(ctx, x, y, r, a = 1) {
  if (r <= 0 || a <= 0) return;
  ctx.save(); ctx.globalAlpha = a; ctx.globalCompositeOperation = 'lighter';
  const g = ctx.createRadialGradient(x, y, 0, x, y, r * 2.6);
  g.addColorStop(0, 'rgba(255,255,255,1)'); g.addColorStop(0.22, 'rgba(170,235,255,0.95)'); g.addColorStop(0.5, 'rgba(60,160,255,0.45)'); g.addColorStop(1, 'rgba(40,120,255,0)');
  ctx.beginPath(); ctx.arc(x, y, r * 2.6, 0, Math.PI * 2); ctx.fillStyle = g; ctx.fill();
  ctx.restore();
  ctx.save(); ctx.globalAlpha = a; star4(ctx, x, y, r * 1.5, 'rgba(255,255,255,0.9)'); ctx.restore();
}
// 蓝光在屏幕和台子之间飞的路线，u：0 = 屏幕，1 = 她胸口
function orbAt(u) { const c = { x: -70, y: -470 }, v = 1 - u; return { x: v * v * SCREEN.x + 2 * v * u * c.x + u * u * CHEST.x, y: v * v * SCREEN.y + 2 * v * u * c.y + u * u * CHEST.y }; }
function orbFlight(u, gi, dir = 1) {
  return ctx => {
    for (let k = 9; k >= 1; k--) { const p = orbAt(clamp(u - dir * k * 0.035, 0, 1)); drawOrb(ctx, p.x + (rnd(gi * 7 + k) - 0.5) * 6, p.y + (rnd(gi * 13 + k) - 0.5) * 6, 9 * (1 - k / 10), 0.5 * (1 - k / 10)); }
    const p = orbAt(u); drawOrb(ctx, p.x, p.y, 13, 1);
  };
}

// 屏幕上的小鲸鱼（在建筑图的像素坐标里画）。m = {lit 屏幕亮度 0..1, whale: 'sleep' | 'wake' | null, t, flash}
// MONQ = 控制器没在工作时那块暗屏幕的四个角（左上、右上、右下、左下），从 bld_back.png 上量出来的。
// 工作时显示器会抬起来换个位置，那时屏幕由原版自己的画面占着，这里不画。
const MONQ = [[23, 121.4], [60.5, 107], [79.9, 178.5], [50.4, 193.9]];
function drawMonitor(ctx, m) {
  const Q = MONQ, cx = (Q[0][0] + Q[1][0] + Q[2][0] + Q[3][0]) / 4, cy = (Q[0][1] + Q[1][1] + Q[2][1] + Q[3][1]) / 4;
  // 屏幕的横、竖方向（上下两条边、左右两条边各取平均）
  const u = [(Q[1][0] - Q[0][0] + Q[2][0] - Q[3][0]) / 2, (Q[1][1] - Q[0][1] + Q[2][1] - Q[3][1]) / 2], v = [(Q[3][0] - Q[0][0] + Q[2][0] - Q[1][0]) / 2, (Q[3][1] - Q[0][1] + Q[2][1] - Q[1][1]) / 2];
  const ul = Math.hypot(u[0], u[1]), vl = Math.hypot(v[0], v[1]);
  ctx.save();
  // 只画在屏幕玻璃里面：四个角各往里收一点
  ctx.beginPath(); Q.forEach((q, k) => { const x = lerp(q[0], cx, 0.035), y = lerp(q[1], cy, 0.035); k ? ctx.lineTo(x, y) : ctx.moveTo(x, y); }); ctx.closePath(); ctx.clip();
  ctx.transform(u[0] / ul, u[1] / ul, v[0] / vl, v[1] / vl, cx, cy);     // 之后的坐标：屏幕中心为原点，x 沿屏幕横向，y 沿屏幕竖向
  const lit = m.lit || 0;
  if (lit > 0) {
    const g = ctx.createLinearGradient(0, -vl / 2, 0, vl / 2);
    g.addColorStop(0, `rgba(60,150,235,${0.75 * lit})`); g.addColorStop(1, `rgba(24,60,150,${0.75 * lit})`);
    ctx.fillStyle = g; ctx.fillRect(-ul, -vl, ul * 2, vl * 2);
    // 顶上一条亮带，和原版工作画面的样式一致
    ctx.fillStyle = `rgba(170,225,255,${0.5 * lit})`; ctx.fillRect(-ul, -vl / 2 + 1.5, ul * 2, 6.5);
  }
  if (m.whale) {
    const sleep = m.whale === 'sleep', t = m.t || 0, w92 = t * 2 * Math.PI / 92, a = (sleep ? 0.62 + 0.14 * Math.sin(w92) : 1) * (m.wa == null ? 1 : m.wa);
    ctx.save(); ctx.translate(-1, 5 + (sleep ? Math.sin(w92) * 0.6 : -1.2 * Math.abs(Math.sin(t / 2.2))));
    ctx.scale(1.0, 1.0);
    ctx.globalAlpha = a; ctx.lineJoin = 'round'; ctx.lineCap = 'round';
    ctx.shadowColor = 'rgba(120,220,255,0.9)'; ctx.shadowBlur = 5;
    ctx.beginPath(); whalePath(ctx); ctx.fillStyle = 'rgba(70,160,235,0.28)'; ctx.fill();
    ctx.lineWidth = 1.25; ctx.strokeStyle = '#a8e6ff'; ctx.stroke();
    ctx.beginPath();
    if (sleep) { ctx.moveTo(-8.2, 0.2); ctx.quadraticCurveTo(-6.5, 2, -4.8, 0.2); ctx.lineWidth = 1.1; ctx.stroke(); }
    else { ctx.arc(-6.5, 0.3, 1.25, 0, Math.PI * 2); ctx.fillStyle = '#e6faff'; ctx.fill(); }
    if (sleep) {
      // z z
      for (let k = 0; k < 2; k++) {
        const ph = ((t / 46) + k * 0.5) % 1, zx = 1 + ph * 8 + k * 1.5, zy = -11 - ph * 13, zs = 2.2 + ph * 1.8;
        ctx.globalAlpha = a * Math.sin(ph * Math.PI);
        ctx.beginPath(); ctx.moveTo(zx - zs, zy - zs); ctx.lineTo(zx + zs, zy - zs); ctx.lineTo(zx - zs, zy + zs); ctx.lineTo(zx + zs, zy + zs); ctx.lineWidth = 1.1; ctx.stroke();
      }
    } else {
      // 喷水
      ctx.lineWidth = 1.2;
      ctx.beginPath(); ctx.moveTo(-3, -9.5); ctx.quadraticCurveTo(-3, -13, -6.5, -13.5); ctx.moveTo(-2.4, -9.5); ctx.quadraticCurveTo(-2, -13, 1.2, -13.8); ctx.stroke();
    }
    ctx.restore();
  }
  if (m.flash) { ctx.fillStyle = `rgba(200,240,255,${m.flash})`; ctx.fillRect(-ul, -vl, ul * 2, vl * 2); }
  ctx.restore();
}

// 角色画到离屏画布上，做成全息的样子再贴回去。fx = {holo 0..1, sx, sy, white, glitch}
let FXCV = null;
function drawCharFx(ctx, canvas, view, sk, st, gi) {
  const fx = sk.fx, K = view.K, W = canvas.width, H = canvas.height;
  if (!FXCV) FXCV = document.createElement('canvas');
  if (FXCV.width !== W || FXCV.height !== H) { FXCV.width = W; FXCV.height = H; }
  const o = FXCV.getContext('2d');
  o.setTransform(1, 0, 0, 1, 0, 0); o.globalCompositeOperation = 'source-over'; o.clearRect(0, 0, W, H);
  o.setTransform(K / 2, 0, 0, K / 2, view.ox, view.oy); applyXf(o, sk.xf); drawCharacter(o, sk, st, gi);
  o.setTransform(1, 0, 0, 1, 0, 0);
  // 扫描：只留扫描线以下的部分（reveal = 从脚往上露出来多少）
  let scanY = null;
  if (fx.reveal != null && fx.reveal < 1) {
    const yb = view.oy + (FEET.y + 22) / 2 * K, yt = view.oy + (HIP.y - 350) / 2 * K;
    scanY = lerp(yb, yt, fx.reveal);
    o.globalCompositeOperation = 'destination-out'; o.fillStyle = '#000'; o.fillRect(0, 0, W, Math.max(0, scanY)); o.globalCompositeOperation = 'source-over';
  }
  const h = fx.holo || 0;
  if (h > 0) {
    o.globalCompositeOperation = 'source-atop';
    o.fillStyle = `rgba(105,210,255,${0.78 * h})`; o.fillRect(0, 0, W, H);
    if (fx.white) { o.fillStyle = `rgba(235,250,255,${fx.white})`; o.fillRect(0, 0, W, H); }
    o.globalCompositeOperation = 'destination-out'; o.fillStyle = `rgba(0,0,0,${0.5 * h})`;
    const gap = 3.4 * K; for (let y = -((gi * 0.9 * K) % gap); y < H; y += gap) o.fillRect(0, y, W, gap * 0.38);
    o.globalCompositeOperation = 'source-over';
  }
  const ax = view.ox + CHEST.x / 2 * K, ay = view.oy + CHEST.y / 2 * K;
  ctx.save(); ctx.setTransform(1, 0, 0, 1, 0, 0);
  ctx.translate(ax, ay); ctx.scale(fx.sx == null ? 1 : fx.sx, fx.sy == null ? 1 : fx.sy); ctx.translate(-ax, -ay);
  if (h > 0) { ctx.save(); ctx.filter = `blur(${(2.2 * K * h).toFixed(1)}px)`; ctx.globalAlpha = 0.75 * h; ctx.globalCompositeOperation = 'lighter'; ctx.drawImage(FXCV, 0, 0); ctx.restore(); }
  const nb = 16, bh = H / nb, gl = (fx.glitch || 0) * K;
  for (let b = 0; b < nb; b++) {
    const r = rnd(gi * 17 + b * 3), off = gl && r > 0.72 ? (rnd(gi * 5 + b) - 0.5) * 2 * gl : 0;
    ctx.drawImage(FXCV, 0, Math.floor(b * bh), W, Math.ceil(bh), off, Math.floor(b * bh), W, Math.ceil(bh));
  }
  ctx.restore();
  // 扫描线：一道亮光，两头渐隐，带几颗小光点
  if (scanY != null && fx.scan && fx.reveal > 0.005) {
    ctx.save(); ctx.setTransform(1, 0, 0, 1, 0, 0); ctx.globalCompositeOperation = 'lighter';
    const cx = view.ox + (CHEST.x - 6) / 2 * K, hw = 62 * K;
    const g = ctx.createLinearGradient(cx - hw, 0, cx + hw, 0);
    g.addColorStop(0, 'rgba(80,190,255,0)'); g.addColorStop(0.25, 'rgba(120,215,255,0.75)'); g.addColorStop(0.5, 'rgba(235,250,255,0.95)'); g.addColorStop(0.75, 'rgba(120,215,255,0.75)'); g.addColorStop(1, 'rgba(80,190,255,0)');
    ctx.fillStyle = g; ctx.fillRect(cx - hw, scanY - 1.1 * K, hw * 2, 2.2 * K);
    const g2 = ctx.createLinearGradient(0, scanY, 0, scanY + 14 * K); g2.addColorStop(0, 'rgba(110,210,255,0.35)'); g2.addColorStop(1, 'rgba(110,210,255,0)');
    ctx.fillStyle = g2; ctx.fillRect(cx - hw * 0.8, scanY, hw * 1.6, 14 * K);
    for (let k = 0; k < 7; k++) { const r = rnd(gi * 31 + k * 7); star4(ctx, cx + (r - 0.5) * hw * 1.5, scanY - (rnd(gi * 13 + k) * 10) * K, (2 + 3 * rnd(gi + k * 3)) * K / 2, 'rgba(220,245,255,0.9)'); }
    ctx.restore();
  }
}
// 台面上一圈光环（t：0..1 光环张开，1..2 渐隐）。角色坐标，画在她身后
function drawPad(ctx, t) {
  const a = t < 1 ? EASE.o(t) : 1 - (t - 1), r = 30 + 38 * EASE.o(Math.min(1, t));
  if (a <= 0) return;
  ctx.save(); ctx.globalCompositeOperation = 'lighter';
  for (const [k, al] of [[1, 0.55], [0.72, 0.35]]) {
    ctx.beginPath(); ctx.ellipse(FEET.x + 6, FEET.y + 8, r * k * 1.4, r * k * 0.36, 0, 0, Math.PI * 2);
    ctx.lineWidth = 3.2; ctx.strokeStyle = `rgba(140,225,255,${al * a})`; ctx.stroke();
  }
  const g = ctx.createRadialGradient(FEET.x + 6, FEET.y + 8, 0, FEET.x + 6, FEET.y + 8, r * 1.4);
  g.addColorStop(0, `rgba(170,235,255,${0.45 * a})`); g.addColorStop(1, 'rgba(90,180,255,0)');
  ctx.save(); ctx.translate(FEET.x + 6, FEET.y + 8); ctx.scale(1, 0.26); ctx.beginPath(); ctx.arc(0, 0, r * 1.4, 0, Math.PI * 2); ctx.fillStyle = g; ctx.fill(); ctx.restore();
  ctx.restore();
}
// 化成蓝光的进度 d：0 = 实体，1 = 完全收成一个光点
function holoFx(d) {
  const a = ramp(d, 0, 0.42), b = ramp(d, 0.42, 0.74), c = ramp(d, 0.74, 1);
  return { holo: a, glitch: 5 * a * (1 - c), sx: lerp(lerp(1, 0.07, b), 0.02, c), sy: lerp(lerp(1, 1.1, b), 0.03, c), white: 0.75 * b };
}

// ---------------- 照原版吃东西的动作 ----------------
// 原版小人在餐桌吃东西（anim_eat_table）朝右、坐在凳子上。这里把上半身的动作左右镜像（她吃的时候脸朝左），
// 腿用台子上的站姿，胯只跟着原版起伏一点点（EAT_LIFT）。身体各部件镜像的是「动作」，部件本身不翻面；
// 两只手换了边，所以手型要翻面。
const EAT_LIFT = 0.3, EAT_BASE = { x: -2.91, y: -62.7 };
const _eatLif = {};
function eatRaw(clip, f) {
  const src = EAT.anims[clip][f], S = EAT.symbols, ti = S.indexOf('torso'), t = src.find(e => e[0] === ti);
  const legs = RELAX.filter(e => symOf(e) === 'leg'), lift = EAT_LIFT * (t[7] - EAT_BASE.y); let li = 0;
  const out = src.map(e => {
    const s = S[e[0]];
    if (s === 'leg') return legs[li++].slice();
    const x = HIP.x - (e[6] - EAT_BASE.x), y = HIP.y + (e[7] - t[7]) + lift;
    return s === 'hand_paint' ? [e[0], e[1], -e[2], e[3], -e[4], e[5], x, y] : [e[0], e[1], e[2], -e[3], -e[4], e[5], x, y];
  });
  // 送饭的那条手臂（原版的远侧手臂，镜像后在画面左边）：手和小臂画在最前面，上臂挪到裙子前面
  const idx = n => out.map((e, i) => S[e[0]] === n ? i : -1).filter(i => i >= 0);
  const fh = idx('hand_paint')[1], fl = idx('arm_lower')[1], fu = idx('arm_upper')[1];
  const rest = out.filter((e, i) => i !== fh && i !== fl && i !== fu), sk = rest.findIndex(e => S[e[0]] === 'skirt');
  rest.splice(sk, 0, out[fu]);
  return [out[fh], out[fl], ...rest];
}
// 画在前面的那条上臂是不是画面左边的肩（镜像以后）。两个肩挤在一起的帧沿用最近一帧分得出的结果
function eatLif(clip, f) {
  const key = clip + ':' + f; if (key in _eatLif) return _eatLif[key];
  const n = EAT.anims[clip].length, ui = EAT.symbols.indexOf('arm_upper'); let res = false;
  search: for (let d = 0; d < n; d++) for (const g of d ? [f - d, f + d] : [f]) {
    if (g < 0 || g >= n) continue;
    const u = EAT.anims[clip][g].filter(e => e[0] === ui).map(e => -e[6]);
    if (u.length === 2 && Math.abs(u[0] - u[1]) >= 10) { res = u[0] < u[1]; break search; }
  }
  return (_eatLif[key] = res);
}
const EAT_HAND = { 44: 11, 49: 1, 3: 10 };
const HEAD_REST = { x: -17.3, y: -102.65 };      // 镜像以后头相对胯的平常位置
function eatPose(clip, f, o = {}) {
  const raw = eatRaw(clip, f), sk = skeletonRaw(raw, eatLif(clip, f));
  sk.clip = 'flow'; sk.f = 0; sk.hk = 0;
  // 原版吃东西时头甩得很开、还会忽大忽小：幅度都收小
  const hd = o.headK == null ? 0.55 : o.headK;
  sk.head.flip = true; sk.head.tilt *= hd;
  sk.head.P.x = sk.hips.x + HEAD_REST.x + (sk.head.P.x - sk.hips.x - HEAD_REST.x) * hd; sk.head.P.y = sk.hips.y + HEAD_REST.y + (sk.head.P.y - sk.hips.y - HEAD_REST.y) * hd;
  sk.head.sx = 1 + (sk.head.sx - 1) * 0.5; sk.head.sy = 1 + (sk.head.sy - 1) * 0.5;
  // 原版这几种手型手头没有，换成最接近的：44 握着东西的拳头 → 11，49 按在嘴上的手掌 → 1，3 → 10
  for (const arm of sk.arms) { const m = EAT_HAND[arm.handFrame]; if (m != null) { arm.handFrame = m; const w = WRIST[m] || [0, 0]; arm.W = ap(arm.hm, w[0], w[1]); } }
  sk.face = EAT.face[clip][f];
  sk.expr = o.expr || {}; sk.props = o.props;
  sk.scene = Object.assign({ bg: 'off', rail: true }, o.scene);
  return sk;
}

// 两个姿势之间过渡：返回 B，但各关节按 t 从 A 混到 B（t=0 完全是 A）。两条手臂按画面左右一一对应
function blendSk(A, B, t) {
  if (t >= 1) return B;
  const L = (p, q) => { p.x = lerp(q.x, p.x, t); p.y = lerp(q.y, p.y, t); };
  L(B.head.P, A.head.P); B.head.tilt = lerp(A.head.tilt, B.head.tilt, t);
  for (const k of ['a', 'b', 'c', 'd', 'tx', 'ty']) B.torso[k] = lerp(A.torso[k], B.torso[k], t);
  L(B.hips, A.hips); L(B.sL, A.sL); L(B.sR, A.sR); L(B.neckL, A.neckL);
  for (let k = 0; k < 2; k++) {
    const p = B.lr[k], q = A.lr[k];
    L(p.S, q.S); L(p.E, q.E); L(p.W, q.W);
    for (const c of ['a', 'b', 'c', 'd', 'tx', 'ty']) p.hm[c] = lerp(q.hm[c], p.hm[c], t);
    if (t < 0.5) p.handFrame = q.handFrame;
  }
  return B;
}

// ---------------- 流程 ----------------
function buildFlow(SEQ, mode) {
  PLAT = rawOf('working_pre', 46);
  RELAX = shiftRaw(rawOf('working_pre', 0), HIP.x - (-2.91), HIP.y - (-62.7));
  if (mode === 'eatdbg') { for (const c of ['eat_pre', 'eat_loop', 'eat_pst']) for (let f = 0; f < EAT.anims[c].length; f++) SEQ.push({ clip: 'flow', f: SEQ.length, cap: c + ' ' + f, make: () => eatPose(c, f) }); return; }
  // tag：这一段在游戏里叫什么（导出用，见 pack_kanim.py）；game：导出给游戏时多出几段、个别地方略有不同
  let cap = '', tag = ''; const game = mode === 'game';
  const seg = (n, fn) => { for (let i = 0; i < n; i++) { const gi = SEQ.length; SEQ.push({ clip: 'flow', f: gi, cap, tag, make: () => fn(i, n, gi) }); } };
  const van = (clip, f0, f1, sceneFn) => { for (let f = f0; f <= f1; f++) SEQ.push({ clip, f, cap, tag, scene: Object.assign({ bg: 'working', rail: true }, sceneFn ? sceneFn(f) : null) }); };
  const none = scene => ({ none: true, scene: Object.assign({ bg: 'off', rail: false }, scene) });

  // 1. 没磁盘：屏幕里的小鲸鱼在睡觉；磁盘送到，它醒了
  cap = '没有磁盘：她在屏幕里睡觉';
  if (!game) seg(40, (i, n, gi) => none({ mon: { lit: 0.22, whale: 'sleep', t: gi } }));
  cap = '磁盘送到：登场'; tag = 'wake';
  seg(16, (i, n, gi) => none({ mon: { lit: lerp(0.22, 1, ramp(i, 0, 8)), whale: 'wake', t: gi, flash: i > 11 ? (i - 11) / 5 * 0.8 : 0 } }));
  // 2. 登场：蓝光从屏幕飞到台子上，展开成她
  tag = 'enter';
  seg(14, (i, n, gi) => none({ mon: { lit: lerp(1, 0, ramp(i, 0, 12)), flash: Math.max(0, 0.8 - i * 0.2) }, top: orbFlight(ramp(i, 0, 13), gi) }));
  // 光点落到台子上，脚下一圈光环；她从脚往上一行一行扫描出来（先是蓝色全息），再一下子上色，睁眼，蹦一下打招呼
  seg(6, (i, n, gi) => { const t = EASE.i((i + 1) / 6); return none({ top: ctx => { drawOrb(ctx, CHEST.x, lerp(CHEST.y, FEET.y - 6, t), 13, 1); } }); });
  seg(22, (i, n, gi) => { const r = EASE.io((i + 1) / 22); return pose({ fx: { holo: 1, reveal: r, scan: 1 }, expr: { blink: 1 }, scene: { under: ctx => drawPad(ctx, i / 22) } }); });
  seg(10, (i, n, gi) => { const h = 1 - EASE.o((i + 1) / 10); return pose({ fx: { holo: h, white: 0.6 * h * (i < 3 ? 1 : 0.5) }, expr: { blink: 1 }, scene: { under: ctx => drawPad(ctx, 1 + i / 10) } }); });
  seg(40, i => {
    const y = track([[0, 0], [8, 0], [12, 2.8], [16, -7, 'o'], [21, 1, 'i'], [28, 0, 'el']])(i), sq = track([[0, 1], [8, 1], [12, 0.955], [16, 1.05, 'o'], [21, 0.97, 'i'], [30, 1, 'el']])(i);
    const toe = track([[0, 0], [12, 0], [16, 16, 'o'], [21, 0, 'i']])(i), open = track([[0, 0], [9, 0], [21, 1, 'sb'], [30, 1], [40, 0]])(i);
    return pose({ body: { y, sq, legs: [{ toe }, { toe }], hd: { tilt: track([[0, 0], [12, 2], [17, -6, 'back'], [30, -6], [40, 0]])(i) } },
      arms: [{ x: -86, y: -118, ang: 140, frame: 0, w: open, front: true }, { x: 112, y: -114, ang: 220, frame: 0, w: open }],
      expr: { blink: i < 4 ? 1 : i < 6 ? 0.5 : blinkSeq(i, [9]), eyes: i >= 15 && i < 32 ? 'happy' : 'open', mouth: i >= 13 && i < 34 ? 'open' : 'smile', blush: 0.3 * open },
      scene: { top: ctx => sparkleBurst(ctx, CHEST.x, CHEST.y - 70, (i - 15) / 16, 8, 50, 120, 10) } });
  });

  // 3. 待机：几种小剧情，每段首尾都是放松站姿，游戏里随机接着播
  const ACT = makeActs();
  const act = (name, capText, tg) => { const A = ACT[name]; cap = capText; tag = tg === undefined ? name : tg; seg(A.n, i => A.f(i)); };
  if (game) {
    // 先空播一圈让头发的摆动稳下来（不导出），再导出各段
    act('idle_breathe', '', '');
    for (const nm of ['idle_breathe', 'idle_look', 'idle_hum', 'idle_stretch', 'idle_wave', 'idle_doze']) { act(nm, '', nm); act('idle_breathe', '', ''); }
  } else {
    act('idle_breathe', '待机：呼吸，重心在两只脚之间换，偶尔看你一眼');
    act('idle_look', '待机：瞟一眼屏幕，歪头「嗯？」，点头「嗯嗯」');
    act('idle_hum', '待机：踩着拍子哼歌，点脚尖');
    act('idle_stretch', '待机：伸个懒腰、打哈欠，松下来晃晃肩膀');
    act('idle_wave', '待机：发现你在看她，眨一只眼挥手');
    act('idle_breathe', '待机：呼吸，重心在两只脚之间换，偶尔看你一眼');
    act('idle_doze', '待机：站着打瞌睡，头一栽惊醒，左右看看，害羞地挠头');
  }

  // 4. 有活了：戴头盔干活
  cap = '有活了：戴上头盔开工';
  const helmetOn = () => { seg(8, (i, n, gi) => pose({ base: ramp(i + 1, 0, 8), bob: breathe(i) * (1 - (i + 1) / 8), scene: { bg: 'working' } })); van('working_pre', 47, 72); };
  // 游戏里摘头盔那段收尾短两帧：控制器的 working_pst 第 36 帧起栏杆不再画在她前面，要在那之前切回待机
  const OFFN = game ? 6 : 8;
  const helmetOff = () => { van('working_pst', 0, 26, f => ({ bg: f < 22 ? 'working' : 'off' })); seg(OFFN, (i, n, gi) => pose({ base: 1 - ramp(i + 1, 0, OFFN) })); };
  act('notice', '来活了：「！」一下精神起来，握拳打气'); cap = '有活了：戴上头盔开工';
  tag = 'helmet_on'; helmetOn();
  tag = 'loop_1'; van('working_loop_1', 0, 63);
  if (game) { tag = 'loop_2'; van('working_loop_2', 0, 84); }
  tag = 'loop_3'; van('working_loop_3', 0, 74);
  if (game) { tag = 'loop_4'; van('working_loop_4', 0, 56); tag = 'loop_5'; van('working_loop_5', 0, 60); }
  cap = '到点吃米团：做完手上这件，摘头盔';
  tag = 'helmet_off'; helmetOff();
  act('fluff', '摘了头盔：甩甩头把头发抖开');

  // 5. 吃米团。节奏照原版小人在餐桌吃东西的三段（拿起来 43 帧、嚼 28 帧一轮、咽下去收尾 27 帧），
  // 但身体不用原版的帧（原版嚼的时候整个身子一伸一缩，放在她身上像波浪）：她站稳了吃，只有呼吸、凑过去咬、嚼的时候点头。
  // 整个人连脚一起转向左边（整体左右翻面）。下面的坐标都是翻面之前的（脸朝右，x 正方向是她的前方）。
  cap = '吃米团：转过身，站稳了小口吃'; tag = 'eat';
  {
    const BS = 1.15, TOP = [25, 15, 4];   // 米团大小；咬过 k 口以后剩下的最高点（手腕位置见 GRIP_L）
    const PRE = 43, LOOP = 28, PST = 27, BITE = [36, 76, 116], PST0 = PRE + 3 * LOOP + 24, EATN = PST0 + PST, GRAB = 18;
    const bump = (i, a, b, c, d) => ramp(i, a, b) * (1 - ramp(i, c, d));
    const ease = t => t * t * (3 - 2 * t);
    // 身体和头每一帧的小动作
    const body = i => {
      const pf = i - PST0; let hx = 0, hy = 0, tilt = 0, bob = breathe(i), hop = 0;
      // 转身：先微微一蹲，轻轻一跳翻过去；结尾再翻回来
      for (const t of [2, EATN - 4]) hop += [1.2, 2.2, -3, -1.4, 0.4][i - t + 2] || 0;
      // 看着米团：头微微后仰
      const adm = ease(bump(i, GRAB, GRAB + 5, 29, 33)); tilt -= 4 * adm; hx -= 1 * adm;
      BITE.forEach((b, k) => {
        // 凑过去咬一口，咬完往回一收
        const ln = ease(bump(i, b - 6, b - 1, b + 1, b + 5)); hx += 3.2 * ln; hy += 2.2 * ln; tilt += 5 * ln;
        // 嚼：一下一下轻轻点头
        const c0 = b + 4, c1 = k < 2 ? BITE[k + 1] - 8 : PST0 + 5, w = bump(i, c0, c0 + 3, c1 - 3, c1);
        if (w > 0) { const ph = (i - c0) * 2 * Math.PI / 7; hy += w * 1.5 * (0.5 - 0.5 * Math.cos(ph)); tilt += w * 1.2 * Math.sin(ph / 2); }
      });
      // 咽下去：头轻轻一抬再落回来；然后舒一口气，肩膀起落一下
      const gp = ease(bump(pf, 5, 8, 9, 12)); hy -= 2.6 * gp; tilt -= 5 * gp;
      const sg = ease(bump(pf, 12, 16, 17, 22)); bob -= 2.2 * sg; hy -= 0.8 * sg;
      return { hx, hy, tilt, bob, hop };
    };
    const turned = i => i >= 2 && i < EATN - 4;
    const turnXf = i => turned(i) ? { x: HIP.x, y: 0, sx: -1, sy: 1 } : null;
    // 嚼的时候开心地左右轻轻晃；第一口托着脸颊「好吃～」，第二口身后翘起一只脚
    const chewSway = i => bump(i, 40, 47, 104, 112) * Math.sin((i - 40) * 2 * Math.PI / 28);
    const cheek = i => ease(bump(i, 40, 50, 61, 70));
    const kick = i => ease(bump(i, 81, 88, 110, 117));
    const rigOf = i => {
      const sw = chewSway(i), kk = kick(i), wig = kk * Math.sin((i - 81) * 2 * Math.PI / 14);
      let sq = 1; for (const t of [2, EATN - 4]) sq *= [0.97, 0.95, 1.05, 1.02, 1][i - t + 2] || 1;
      return { x: 2.4 * sw, lean: -1.6 * sw, sq, hd: { tilt: 2.4 * sw }, legs: [{ x: -15 * kk + 2 * wig, y: -25 * kk - 2 * wig, foot: 32 * kk + 6 * wig }, {}] };
    };
    const base = (i, o) => {
      // 托脸颊：脸颊就在肩膀上面一点，上臂画短（朝着镜头、藏在泡泡袖里），小臂竖起来，手背贴着脸
      const b = body(i), ck = cheek(i);
      const arms = ck > 0 ? [sk => { const p = ap(headXf(sk, 0), -26, 4); return { x: p.x - sk.hips.x, y: p.y - sk.hips.y, ang: 200, frame: 1, l1: 22, l2: 34, front: true, w: ck }; }, null] : undefined;
      const sk = pose(Object.assign({ bob: b.bob, hop: b.hop, tilt: b.tilt, front: turned(i), body: rigOf(i), arms }, o));
      sk.head.P.x += b.hx; sk.head.P.y += b.hy; return sk;
    };
    const rel = (sk, p) => ({ x: p.x - sk.hips.x, y: p.y - sk.hips.y });
    const mouthAt = i => { const sk = base(i); return rel(sk, ap(headXf(sk, 0), MOUTH.x, MOUTH.y)); };
    const PG = { x: 100, y: -88, th: 0 }, PA = { x: 84, y: -104, th: -0.12 }, PC = { x: 68, y: -80, th: -0.1 };
    // 第 k 口：米团剩下的最高点正好送到嘴边
    const M = (i, k) => { const m = mouthAt(i), d = TOP[k] * BS, th = -0.45; return { x: m.x - 3 - d * Math.sin(th), y: m.y + 3 + d * Math.cos(th), th }; };
    // 米团（中心位置和倾斜）的关键位置，用弹簧去追
    const K = [[0, () => PG], [GRAB + 1, () => PA], [30, i => M(i, 0)], [38, () => PC]];
    BITE.slice(1).forEach((b, k) => K.push([b - 7, i => M(i, k + 1)], [b + 2, () => PC]));
    const TB = []; { let cur = Object.assign({}, PG), v = { x: 0, y: 0, th: 0 }, ki = 0;
      for (let i = 0; i < EATN; i++) {
        while (ki + 1 < K.length && K[ki + 1][0] <= i) ki++;
        const T = K[ki][1](i), kk = 520, cd = 2 * 0.85 * Math.sqrt(kk);
        for (let sub = 0; sub < 4; sub++) for (const c of ['x', 'y', 'th']) { v[c] += (kk * (T[c] - cur[c]) - cd * v[c]) / 120; cur[c] += v[c] / 120; }
        TB.push(Object.assign({}, cur));
      } }
    seg(EATN, (i, n, gi) => {
      const B = TB[i], pf = i - PST0;
      const bites = i >= BITE[2] ? 3 : i >= BITE[1] ? 2 : i >= BITE[0] ? 1 : 0, grip = bites < 3;
      // 表情
      let mouth = 'smile', eyes = 'open', blush = 0, blink = 0;
      if (i >= 6 && i < 17) eyes = 'wide';
      if (i >= 20 && i < 31) { mouth = 'o'; eyes = 'wide'; }
      if (i >= BITE[0] && i < PST0 + 6) { mouth = Math.floor(i / 4) % 2 ? 'chew1' : 'chew2'; eyes = 'happy'; blush = 0.7; }
      for (const b of BITE) { if (i >= b - 6 && i < b) { eyes = 'open'; mouth = 'smile'; blush = 0.3; } if (i >= b - 3 && i < b) mouth = 'ah'; }
      if (pf >= 0) { if (pf >= 6 && pf < 11) { blink = 1; eyes = 'open'; mouth = 'chew1'; blush = 0.7; } else if (pf >= 11 && pf < 14) { blush = 0.5; } else if (pf >= 14 && pf < 22) { eyes = 'happy'; blush = 0.5; } }
      // 道具：磁盘在面前亮出来，一闪变成米团浮着；被拿走以后跟着手
      const props = [], fl = Math.sin(i / 3) * 1.6;
      const c = i < GRAB ? { x: PG.x, y: PG.y + fl, th: 0 } : B;
      const at = (ctx, fn) => { ctx.save(); ctx.translate(HIP.x + c.x, HIP.y + c.y); fn(); ctx.restore(); };
      if (i >= 4 && i < 11) props.push({ layer: 'mid', draw: ctx => at(ctx, () => { ctx.rotate(-0.2 + 0.2 * ramp(i, 4, 10)); drawDisk(ctx, 1.2 * ramp(i, 4, 8) * (1 - 0.15 * ramp(i, 8, 10)), 1.4); }) });
      if (i >= 4 && i < 10) props.push({ layer: 'top', draw: ctx => { const t = (i - 4) / 6; ctx.save(); ctx.globalAlpha = 1 - t; for (let k = 0; k < 5; k++) { const a = k * 1.26 + 0.4, rr = 12 + 22 * t; star4(ctx, HIP.x + c.x + Math.cos(a) * rr, HIP.y + c.y + Math.sin(a) * rr, 5, '#bfeaff'); } ctx.restore(); } });
      if (i >= 11 && bites < 3) props.push({ layer: 'hand', arm: 1, draw: ctx => at(ctx, () => {
        ctx.rotate(c.th); ctx.scale(BS, BS);
        ctx.save(); ctx.scale(-1, 1); drawRiceBall(ctx, bites, i < 16 ? lerp(1.3, 1, ramp(i, 11, 16)) : 1); ctx.restore();
        if (sk.lr[1].handFrame === 'grip') drawGrip(ctx, 'front', BS);
      }) });
      if (i >= 9 && i < 18) props.push({ layer: 'top', draw: ctx => {
        const t = (i - 9) / 9, x = HIP.x + c.x, y = HIP.y + c.y;
        ctx.save(); ctx.globalAlpha = 1 - t * t;
        const g = ctx.createRadialGradient(x, y, 0, x, y, 20 + 36 * t); g.addColorStop(0, 'rgba(255,255,255,0.95)'); g.addColorStop(0.5, 'rgba(190,240,255,0.6)'); g.addColorStop(1, 'rgba(120,200,255,0)');
        ctx.beginPath(); ctx.arc(x, y, 20 + 36 * t, 0, Math.PI * 2); ctx.fillStyle = g; ctx.fill();
        for (let k = 0; k < 6; k++) { const a = k * Math.PI / 3 + 0.3, rr = 22 + 42 * t; star4(ctx, x + Math.cos(a) * rr, y + Math.sin(a) * rr, 8 * (1 - t) + 2, k % 2 ? '#fff6a8' : '#ffffff'); }
        ctx.restore();
      } });
      if (pf >= 2 && pf < 26) props.push({ layer: 'top', draw: ctx => {
        for (let k = 0; k < 3; k++) { const t = (pf - 2 - k * 4) / 16; if (t <= 0 || t >= 1) continue; drawHeart(ctx, HIP.x + [70, 96, 40][k] + Math.sin(t * 6 + k) * 5, HIP.y - 232 - t * 46 - k * 8, 0.8 + 0.35 * EASE.back(clamp(t * 3, 0, 1)), Math.sin(t * Math.PI)); }
      } });
      if (pf >= 13 && pf < 24) props.push({ layer: 'top', draw: ctx => {
        const t = (pf - 13) / 11;
        ctx.save(); ctx.globalAlpha = Math.sin(t * Math.PI);
        for (const [dx, dy, r] of [[98, -215, 11], [-86, -205, 9], [84, -150, 7]]) star4(ctx, HIP.x + dx, HIP.y + dy - t * 10, r, '#fff6a8');
        ctx.restore();
      } });
      const sk = base(i, { expr: { eyes, mouth, blush, blink }, props, xf: turnXf(i) });
      // 拿米团的手：手掌在米团底下托着，手指从后面绕上去，大拇指压在叶子前面（drawGrip，跟着米团的坐标画）；
      // 伸手去拿的时候是张开的手；最后一口吃掉以后握着空拳放下
      const wf = ease(ramp(i, 11, 17)) * (1 - ease(ramp(i, BITE[2] + 10, BITE[2] + 24))), cs = Math.cos(c.th), sn = Math.sin(c.th);
      const G = { x: GRIP_L.x * BS, y: GRIP_L.y * BS };
      armPose(sk, 1, { x: c.x + G.x * cs - G.y * sn, y: c.y + G.x * sn + G.y * cs, ang: 180 + c.th * 57.3, frame: i < GRAB - 1 ? 0 : grip ? 'grip' : 10, elbow: 'down', l1: 40, l2: 30 }, wf);
      if (sk.lr[1].handFrame === 'grip') sk.lr[1].custom = (ctx, skinOnly) => at(ctx, () => { ctx.rotate(c.th); ctx.scale(BS, BS); drawGrip(ctx, skinOnly ? 'skin' : 'back', BS); });
      return sk;
    });
  }

  // 6. 吃完再开工
  if (!game) {
    act('notice', '吃完再开工', ''); cap = '吃完再戴头盔开工';
    helmetOn();
    van('working_loop_5', 0, 60);
    cap = '磁盘用完：做完手上这件，摘头盔';
    helmetOff();
    act('fluff', '摘了头盔：甩甩头把头发抖开', '');
  }

  // 7. 退场：提着裙边行个屈膝礼，挥挥手，从头往下化成光点，光点飞回屏幕
  cap = '退场：提裙行个屈膝礼，挥挥手，从头往下化成光'; tag = 'bye';
  seg(70, i => {
    const aw = track([[0, 0], [9, 1, 'io'], [31, 1], [40, 0, 'io']])(i);
    const dip = track([[0, 0], [8, 0], [18, 1, 'io'], [29, 1], [38, 0, 'io']])(i);
    const ww = track([[0, 0], [38, 0], [52, 1, 'sb'], [64, 1], [70, 0.85]])(i), wv = Math.sin((i - 47) * Math.PI / 5.5) * hump(i, 45, 50, 70, 80);
    return pose({ body: { y: 6 * dip, lean: 5 * dip, hd: { tilt: 12 * dip - 4 * ww + wv, y: 3 * dip }, legs: [{ x: -12 * dip, foot: 8 * dip }, {}] },
      arms: [{ x: -54, y: -14, ang: 28, frame: 2, w: aw }, ww > 0 ? { x: 112 + 5 * wv, y: -142, ang: 180 + 22 * wv, frame: 0, l1: 54, l2: 42, w: ww } : { x: 60, y: -12, ang: -28, frame: 2, w: aw }],
      expr: { eyes: (i >= 12 && i < 34) || i >= 46 ? 'happy' : 'open', mouth: i >= 44 ? 'open' : 'smile', blush: 0.25 * Math.max(dip, ww) } });
  });
  tag = 'exit';
  seg(26, i => {
    const r = 1 - EASE.io(clamp((i - 4) / 20, 0, 1)), wv = Math.sin((i + 24) * Math.PI / 5.5);
    return pose({ fx: { holo: EASE.o(clamp(i / 5, 0, 1)), reveal: r, scan: 1, glitch: 2 }, expr: { eyes: 'happy', mouth: 'open' },
      arms: [null, { x: 112 + 5 * wv, y: -142, ang: 180 + 22 * wv, frame: 0, l1: 54, l2: 42, w: 0.85 }],
      scene: { top: ctx => drawOrb(ctx, CHEST.x, CHEST.y, 13 * EASE.o(ramp(i, 14, 25)), 1) } });
  });
  seg(14, (i, n, gi) => none({ mon: { lit: lerp(0, 1, ramp(i, 4, 13)), flash: i === 13 ? 0.9 : 0 }, top: orbFlight(1 - ramp(i, 0, 13), gi, -1) }));
  cap = '没有磁盘：屏幕上留一只睡着的小鲸鱼'; tag = 'settle';
  seg(50, (i, n, gi) => none({ mon: { lit: lerp(1, 0.22, ramp(i, 0, 16)), whale: i < 12 ? 'wake' : 'sleep', t: game ? i + 42 : gi, wa: i < 12 ? 1 : ramp(i, 12, 18) * 0.9 + 0.1, flash: Math.max(0, 0.9 - i * 0.2) } }));
  if (game) {
    // 屏幕上睡着的小鲸鱼：92 帧一圈，首尾相接
    tag = 'mon_sleep'; seg(92, i => none({ mon: { lit: 0.22, whale: 'sleep', t: i } }));
    // 挥手的最后 6 帧并进退场那一段：游戏里从这儿起控制器开始播收工动画
    const b = SEQ.map((e, k) => e.tag === 'bye' ? k : -1).filter(k => k >= 0); for (const k of b.slice(-6)) SEQ[k].tag = 'exit';
    // 退场再切一刀：化成蓝光（exit，她还站在台子上）和蓝光飞回屏幕（exit_orb，这时控制器才开始收工、栏杆退到后面）
    const x = SEQ.map((e, k) => e.tag === 'exit' ? k : -1).filter(k => k >= 0); for (const k of x.slice(-14)) SEQ[k].tag = 'exit_orb';
  }
}
