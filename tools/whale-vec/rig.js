'use strict';
// 把原版小人操作控制器的骨架数据（每帧每个部件的位置/角度）接到 art.js 的矢量啾啾上，
// 外加长发、鬓发、裙摆、呆毛的跟随摆动，以及和控制器建筑的合成。

let SK = null;              // skeleton.json
let EAT = null;             // eat_skeleton.json：原版在餐桌吃东西的关节数据（可以没有）
const IMG = {};             // 建筑和头盔的位图
const SEQ = [];             // 预览片的帧序列 [{clip, f}]
const CLIPS = ['working_pre', 'working_loop_1', 'working_loop_5', 'working_loop_3', 'working_pst'];
const HELMET_DROP = 18;     // 头盔在她头上比在小人头上低多少（眼睛要落在面罩里面）

function setup(sk, images, mode, eat) {
  SK = sk; EAT = eat || null;
  SEQ.length = 0;
  if (mode === 'flow' || mode === 'eatdbg' || mode === 'game') buildFlow(SEQ, mode);     // flow.js：常驻流程（登场、待机、上工、吃米团、退场）
  else for (const c of CLIPS) for (let f = 0; f < SK.anims[c].length; f++) SEQ.push({ clip: c, f });
  return Promise.all(Object.entries(images).map(([k, url]) => new Promise((res, rej) => { const im = new Image(); im.onload = () => { IMG[k] = im; res(); }; im.onerror = rej; im.src = url; }))).then(() => SEQ.length);
}

const ap = (m, x, y) => ({ x: m.a * x + m.c * y + m.tx, y: m.b * x + m.d * y + m.ty });
function inv(m) { const det = m.a * m.d - m.b * m.c; return { a: m.d / det, b: -m.b / det, c: -m.c / det, d: m.a / det, tx: (m.c * m.ty - m.d * m.tx) / det, ty: (m.b * m.tx - m.a * m.ty) / det }; }
const norm = (x, y) => { const l = Math.hypot(x, y) || 1; return { x: x / l, y: y / l }; };

// 腿在各帧里的膝盖/脚踝位置（腿的局部坐标，原点在胯）
const LEGF = { 0: { K: [3, 28], A: [0, 55] }, 3: { K: [-1, 29], A: [-4, 58] }, 1: { K: [20, 20], A: [0, 40] }, 2: { K: [26, 15], A: [2, 30] } };
// 她自己的肩膀在上身局部坐标里的位置（左、右）。原版跑步、探身时会把肩关节挪到它窄身子的中间甚至胸口，
// 她的裙子肩膀是固定的，所以每帧把整条手臂平移，让肩根落回自己的肩上（允许偏 SH_TOL）。
const HEAD_MIN = -100;
const SHOULDER = [{ x: -24, y: -83 }, { x: 26, y: -85 }], SH_TOL = 4;
function upperLocs(clip, f) {
  const raw = SK.anims[clip][f], ti = SK.symbols.indexOf('torso'), ui = SK.symbols.indexOf('arm_upper');
  const t = raw.find(e => e[0] === ti), T = inv({ a: t[2], b: t[3], c: t[4], d: t[5], tx: t[6], ty: t[7] });
  return raw.filter(e => e[0] === ui).map(e => ap(T, e[6], e[7]));     // 按叠放顺序：前面的在先
}
// 画在前面的那条上臂是不是左肩。两个肩关节挤在一起分不出左右的帧，沿用最近一帧分得出的结果
const _lf = {};
function leftIsFront(clip, f) {
  const key = clip + ':' + f; if (key in _lf) return _lf[key];
  const n = SK.anims[clip].length; let res = true;
  search: for (let d = 0; d < n; d++) for (const g of d ? [f - d, f + d] : [f]) {
    if (g < 0 || g >= n) continue;
    const u = upperLocs(clip, g);
    if (u.length === 2 && Math.abs(u[0].x - u[1].x) >= 10) { res = u[0].x < u[1].x; break search; }
  }
  return (_lf[key] = res);
}

function skeleton(clip, f) {
  const sk = skeletonRaw(SK.anims[clip][f], leftIsFront(clip, f));
  sk.clip = clip; sk.f = f; sk.hk = helmetK(clip, f);
  return sk;
}
// 序列里第 gi 帧的骨架：原版帧，或 flow.js 里自己摆的姿势（make）。没有角色的帧返回 {none:true}
function frameSk(gi) {
  const e = SEQ[gi], sk = e.make ? e.make(gi) : skeleton(e.clip, e.f);
  if (e.scene && !sk.scene) sk.scene = e.scene;
  return sk;
}
function skeletonRaw(raw, lif) {
  const els = raw.map((e, i) => ({ sym: SK.symbols[e[0]], frame: e[1], a: e[2], b: e[3], c: e[4], d: e[5], tx: e[6], ty: e[7], idx: i }));
  const by = s => els.filter(e => e.sym === s);
  const sk = { els, hk: 0 };
  const h = by('snapto_headshape')[0];
  sk.head = { m: h, frame: h.frame, flip: h.a * h.d - h.b * h.c < 0, P: { x: h.tx, y: h.ty }, tilt: Math.atan2(-h.c, h.d), sx: Math.hypot(h.a, h.b), sy: Math.hypot(h.c, h.d), idx: h.idx };
  sk.back = h.frame === 1;
  const ey = by('snapto_eyes')[0], mo = by('snapto_mouth')[0];
  sk.eyes = ey ? ey.frame : -1; sk.mouth = mo ? mo.frame : -1;
  sk.torso = by('torso')[0]; sk.skirt = by('skirt')[0]; sk.neck = by('neck')[0];
  sk.helmet = by('helmet_int')[0] || null; sk.spring = by('spring2')[0] || null;
  // 手臂：小臂和手按顺序配对；上臂按几何关系找回自己的小臂
  const U = by('arm_upper'), L = by('arm_lower'), H = by('hand_paint');
  const dev = (u, l) => { const sy = Math.hypot(u.c, u.d), dx = u.c / sy, dy = u.d / sy; const al = ((l.tx - u.tx) * dx + (l.ty - u.ty) * dy) / sy, pe = (l.tx - u.tx) * -dy + (l.ty - u.ty) * dx; return Math.abs(al - (u.frame >= 3 ? 120 : 50)) + Math.abs(pe); };
  const swap = dev(U[0], L[1]) + dev(U[1], L[0]) < dev(U[0], L[0]) + dev(U[1], L[1]);
  sk.arms = [0, 1].map(i => {
    const l = L[i], hnd = H[i], u = U[swap ? 1 - i : i];
    const hd = norm(hnd.c, hnd.d);
    return { S: { x: u.tx, y: u.ty }, E: { x: l.tx, y: l.ty }, W: { x: hnd.tx, y: hnd.ty }, hd, hm: { a: hnd.a, b: hnd.b, c: hnd.c, d: hnd.d, tx: hnd.tx, ty: hnd.ty }, handFrame: hnd.frame, uIdx: u.idx, lIdx: l.idx, hIdx: hnd.idx, near: i === 0 };
  });
  sk.legs = by('leg').map(l => {
    const t = LEGF[l.frame] || LEGF[0];
    const Hh = { x: l.tx, y: l.ty }, Kn = ap(l, t.K[0], t.K[1]), A = ap(l, t.A[0], t.A[1]);
    const ctrl = { x: 2 * Kn.x - (Hh.x + A.x) / 2, y: 2 * Kn.y - (Hh.y + A.y) / 2 };
    return { H: Hh, K: ctrl, A, fwd: norm(l.a, l.b), down: norm(l.c, l.d), idx: l.idx };
  });
  // 肩和脖子在上身局部坐标里的位置
  const ti = inv(sk.torso), T = sk.torso;
  // 跑步那几帧原版把头压到肩膀以下，她的下巴会埋进领结里：身子直立的帧里头最低只到 HEAD_MIN，留出一点脖子
  sk.headShift = { x: 0, y: 0 };
  if (!sk.back && sk.torso.frame === 0) {
    const hl = ap(ti, sk.head.P.x, sk.head.P.y);
    if (hl.y > HEAD_MIN) { const dy = HEAD_MIN - hl.y; sk.headShift = { x: T.c * dy, y: T.d * dy }; sk.head.P.x += sk.headShift.x; sk.head.P.y += sk.headShift.y; }
  }
  // 肩根落回她自己的肩上
  const fb = sk.arms.slice().sort((p, q) => p.uIdx - q.uIdx), lr = lif ? fb : [fb[1], fb[0]];
  sk.lr = lr;
  lr.forEach((arm, k) => {
    const loc = ap(ti, arm.S.x, arm.S.y); let dx = SHOULDER[k].x - loc.x, dy = SHOULDER[k].y - loc.y; const L = Math.hypot(dx, dy);
    if (L > SH_TOL) {
      dx *= (L - SH_TOL) / L; dy *= (L - SH_TOL) / L;
      const wx = T.a * dx + T.c * dy, wy = T.b * dx + T.d * dy;
      for (const p of [arm.S, arm.E, arm.W, arm.hm]) { if (p === arm.hm) { p.tx += wx; p.ty += wy; } else { p.x += wx; p.y += wy; } }
    }
    // 小臂接到这种手型的手腕正中
    const w = WRIST[arm.handFrame] || [0, 0]; arm.W = ap(arm.hm, w[0], w[1]);
  });
  sk.sL = ap(ti, lr[0].S.x, lr[0].S.y); sk.sR = ap(ti, lr[1].S.x, lr[1].S.y);
  sk.neckL = ap(ti, sk.neck.tx, sk.neck.ty);
  sk.hips = { x: sk.torso.tx, y: sk.torso.ty };
  return sk;
}

// ---------------- 跟随摆动 ----------------
// 每束头发是一串节点；每个节点都有一个「目标位置」（跟着头走的设计形状），
// 节点用弹簧追目标：越靠发梢弹簧越软，于是发梢总是慢半拍，停下来还会晃两下。
const N = 7;
function mkLocks(n, x0, x1, o) {
  const out = [];
  for (let i = 0; i < n; i++) {
    const t = i / (n - 1), u = 2 * t - 1, x = lerp(x0, x1, t);
    out.push({ x, y: o.y0 - o.yr * u * u, len: o.len - o.dlen * u * u + (i % 2 ? o.jit : -o.jit), flare: (x - (o.cx || 0)) * o.fl, w: o.w * (1 - 0.12 * u * u), ph: i * 1.7 + (o.ph || 0),
      curl: u === 0 ? 1 : Math.sign(u), cs: o.cs, rt: o.rt, purple: i === (o.purple == null ? 1 : o.purple), seam: u < -0.05 ? 1 : u > 0.05 ? -1 : 0 });
  }
  return out;
}
const TUCK = 0.2, TUCK_CX = -12;
const FRONT_LOCKS = mkLocks(10, -91, 59, { y0: -62, yr: 24, len: 196, dlen: 18, jit: 8, fl: 0.46, w: 17.5, cx: -18, rt: 0.3 });
FRONT_LOCKS.forEach(d => { d.front = true; });
const BACK_LOCKS = mkLocks(9, -70, 66, { y0: -30, yr: 36, len: 146, dlen: 6, jit: 8, fl: 0.34, w: 18.5, purple: 2, cs: 0.45 });
const SIDE_LOCKS = [
  { x: -77, y: -64, len: 84, flare: -5, w: 10.5, ph: 0.5, curl: -1, side: -1 },
  { x: 77, y: -64, len: 84, flare: 5, w: 10.5, ph: 2.0, curl: 1, side: 1 },
];

function headXf(sk, yaw) {
  const c = Math.cos(sk.head.tilt), s = Math.sin(sk.head.tilt);
  return { a: c * sk.head.sx, b: s * sk.head.sx, c: -s * sk.head.sy, d: c * sk.head.sy, tx: sk.head.P.x, ty: sk.head.P.y };
}

function lockTargets(def, sk, st, lean) {
  const hx = headXf(sk, st.yaw);
  // 正面：头朝左时发根跟着头一起镜像；戴着头盔时整团头发往里收一点（TUCK），不从头盔边上支出来
  const fm = sk.back || !def.front ? 1 : headTurn(st.yaw).m, tk = def.front ? 1 - TUCK * (st.tuck || 0) : 1;
  const root = ap(hx, def.front ? (TUCK_CX + (def.x - TUCK_CX) * tk) * fm : def.x - (sk.back ? 0 : st.yaw * 3), def.y);
  const flare = def.flare * (def.front ? Math.sign(fm) * tk : 1), curl = def.curl * (def.front ? Math.sign(fm) : 1);
  const out = [];
  const tl = sk.head.tilt * 0.5;       // 头歪的时候头发只跟一半
  for (let j = 0; j < N; j++) {
    const s = j / (N - 1);
    // 发梢往外翘起一个小卷
    const cu = Math.max(0, (s - 0.62) / 0.38), cs = curl * (def.cs == null ? 1 : def.cs);
    const lx = flare * Math.pow(s, 1.25) + 8 * Math.sin(s * 5.2 + def.ph) * s + lean * s + cs * 17 * cu * cu;
    const ly = def.len * (s - 0.16 * cu * cu * cu);
    out.push({ x: root.x + lx * Math.cos(tl) - ly * Math.sin(tl), y: root.y + lx * Math.sin(tl) + ly * Math.cos(tl) });
  }
  return out;
}

function newState() { return { view: null, yaw: 0.85, groups: {}, skirtQ: null, ahoQ: null, t: 0 }; }

function stepSim(st, sk, first) {
  const view = sk.back ? 'back' : 'front';
  // 头的朝向：原版只会左右翻面，这里让脸平滑转过去
  const yt = sk.back ? 0.85 : (sk.head.flip ? -0.85 : 0.85);
  if (first || st.view !== view) st.yaw = yt; else st.yaw += (yt - st.yaw) * 0.62;
  if (Math.abs(yt - st.yaw) < 0.01) st.yaw = yt;
  st.tuck = sk.helmet && !sk.back ? sk.hk : 0;
  const lean = sk.back ? (sk.hips.x - sk.head.P.x) * 0.8 - 6 : (sk.hips.x - sk.head.P.x) * 0.35;
  const defs = sk.back ? { long: BACK_LOCKS } : { long: FRONT_LOCKS, side: SIDE_LOCKS };
  const reset = first || st.view !== view;
  // 脸从一边转到另一边的那一帧，发根整体镜像到了另一侧：头发直接落到新位置，不让弹簧把它们甩过去
  const fm = Math.sign(headTurn(st.yaw).m), turned = !reset && st.fm != null && fm !== st.fm; st.fm = fm;
  const SUB = 3, dt = 1 / 30 / SUB;
  for (const g in defs) {
    const tg = defs[g].map(d => lockTargets(d, sk, st, g === 'side' ? 0 : lean * (g === 'long' ? 1 : 0)));
    if (reset || (turned && !sk.back) || !st.groups[g] || st.groups[g].length !== tg.length) {
      st.groups[g] = tg.map(t => t.map(p => ({ x: p.x, y: p.y, vx: 0, vy: 0 })));
    } else {
      const prevT = st.groups[g].prevT || tg;
      for (let sub = 1; sub <= SUB; sub++) {
        const u = sub / SUB;
        st.groups[g].forEach((ch, li) => ch.forEach((p, j) => {
          const s = j / (N - 1);
          const T = { x: lerp(prevT[li][j].x, tg[li][j].x, u), y: lerp(prevT[li][j].y, tg[li][j].y, u) };
          if (j === 0) { p.x = T.x; p.y = T.y; return; }
          const k = lerp(1400, g === 'side' ? 260 : 150, Math.pow(s, 0.8)), cdamp = 2 * 0.42 * Math.sqrt(k);
          p.vx += (k * (T.x - p.x) - cdamp * p.vx) * dt; p.vy += (k * (T.y - p.y) - cdamp * p.vy) * dt;
          p.x += p.vx * dt; p.y += p.vy * dt;
        }));
      }
    }
    st.groups[g].prevT = tg;
  }
  if (sk.back) delete st.groups.side;
  // 裙摆：一个拖在后面的点
  const T = sk.torso, down = norm(T.c, T.d), right = norm(T.a, T.b);
  const P = { x: T.tx + down.x * 6, y: T.ty + down.y * 6 };
  if (reset || !st.skirtQ) st.skirtQ = { x: P.x, y: P.y, vx: 0, vy: 0, px: P.x, py: P.y };
  // 呆毛
  const hx = headXf(sk, st.yaw), A = ap(hx, 0, -215);
  if (reset || !st.ahoQ) st.ahoQ = { x: A.x, y: A.y, vx: 0, vy: 0, px: A.x, py: A.y };
  for (const [q, tgt, k, z] of [[st.skirtQ, P, 320, 0.38], [st.ahoQ, A, 420, 0.22]]) {
    for (let sub = 1; sub <= SUB; sub++) {
      const u = sub / SUB, tx = lerp(q.px, tgt.x, u), ty = lerp(q.py, tgt.y, u), cd = 2 * z * Math.sqrt(k);
      q.vx += (k * (tx - q.x) - cd * q.vx) * dt; q.vy += (k * (ty - q.y) - cd * q.vy) * dt; q.x += q.vx * dt; q.y += q.vy * dt;
    }
    q.px = tgt.x; q.py = tgt.y;
  }
  const dq = { x: st.skirtQ.x - P.x, y: st.skirtQ.y - P.y };
  st.sway = clamp((dq.x * right.x + dq.y * right.y) * 1.1, -13, 13);
  st.lift = clamp(-(dq.x * down.x + dq.y * down.y) * 0.35, -1.2, 3.2);
  const da = { x: st.ahoQ.x - A.x, y: st.ahoQ.y - A.y };
  st.ahoge = clamp((da.x * Math.cos(sk.head.tilt) + da.y * Math.sin(sk.head.tilt)) / 42, -0.7, 0.7);
  st.view = view; st.t++;
}

// 头盔戴到头上的进度 0..1
function helmetK(clip, f) {
  if (clip === 'working_pre') return clamp((f - 55) / 2, 0, 1);
  if (clip === 'working_pst') return clamp((16 - f) / 2, 0, 1);
  return 1;
}
function expression(sk, gi) {
  const e = sk.eyes, m = sk.mouth;
  const o = { eyes: 'open', mouth: 'smile', blink: 0 };
  if (e === 7 || m === 8) o.mouth = 'open';
  if (e === 22) { o.eyes = 'wide'; o.mouth = 'o'; }
  // 戴着头盔干活时只看得见嘴：专心时抿嘴、顺手时得意地 ω、偶尔「哦」一下，按段落换，不跟原版一帧一变
  if (sk.helmet && sk.hk >= 1 && sk.clip && sk.clip.includes('loop')) {
    const pat = ['smile', 'cat', 'flat', 'smile', 'tiny', 'cat', 'smile', 'o'], seg = Math.floor(sk.f / 18) + sk.clip.length * 3 + (sk.clip.charCodeAt(sk.clip.length - 1) % 5);
    o.mouth = pat[seg % pat.length];
  }
  // 眨眼
  for (const b of [10, 43, 303, 341]) { if (gi === b || gi === b + 2) o.blink = 0.55; if (gi === b + 1) o.blink = 1; }
  return o;
}

function drawSprite(ctx, im, m, meta, extra) {
  ctx.save();
  ctx.transform(m.a, m.b, m.c, m.d, m.tx, m.ty);
  ctx.imageSmoothingEnabled = true; ctx.imageSmoothingQuality = 'high';
  ctx.drawImage(im, -meta.ox * meta.upp, -meta.oy * meta.upp, im.width * meta.upp, im.height * meta.upp);
  ctx.restore();
}
const HELMET_META = { ox: 60.41, oy: 48.67, upp: 2.0081 }, SPRING_META = { ox: 16.99, oy: 29.75, upp: 2.0 };

function hairGroup(ctx, capFn, locks) {
  // 头发帽 + 发束：统一描边再统一填色
  ctx.lineJoin = 'round';
  ctx.beginPath(); if (capFn) capFn(); for (const k of locks) lockPath(ctx, k.chain, k.w, k.curl, k.rt);
  ctx.lineWidth = LW * 2; ctx.strokeStyle = C.ink; ctx.stroke();
  if (capFn) { ctx.beginPath(); capFn(); ctx.fillStyle = C.hair; ctx.fill(); }
  drawLocksFill(ctx, locks);
}
function drawLocksFill(ctx, locks) {
  if (!SHADE) return drawLocksFillFlat(ctx, locks);
  // 一束一束画：先在这一束的两条边上描墨线（从发梢往上越来越细，到中段就没了），再填色。
  // 后画的压在先画的上面，于是发梢是一绺一绺分开的，往上又连成一片。
  const M = 44;
  for (const k of locks) {
    const c = k.chain, n = c.length, wf = lockW(k.w, k.rt);
    const { L, R } = ribbonPts(c, wf, M);
    ctx.lineCap = 'round'; ctx.strokeStyle = C.ink;
    const i0 = Math.round(M * 0.34);
    for (const side of [L, R]) for (let i = i0; i < M; i++) {
      const u = (i - i0) / (M - i0);
      const lw = LW * 2 * Math.pow(smooth(clamp(u * 1.5, 0, 1)), 0.8); if (lw < 0.05) continue; ctx.lineWidth = lw;
      ctx.beginPath(); ctx.moveTo(side[i][0], side[i][1]); ctx.lineTo(side[i + 1][0], side[i + 1][1]); ctx.stroke();
    }
    ctx.beginPath(); lockPath(ctx, c, k.w, k.curl, k.rt);
    ctx.fillStyle = hairGrad(ctx, c[0].x, c[0].y, c[n - 1].x, c[n - 1].y, k.purple, k.dark); ctx.fill();
    if (k.w < 9) continue;
    ctx.save(); ctx.clip();
    // 背光那一侧的一条暗部（硬边）
    // （发束往下垂的时候 R 是画面右边那条边；固定用这一边，头发甩起来也不会忽左忽右）
    const A = R, B = L;
    ctx.beginPath();
    for (let i = 0; i <= M; i++) { if (i) ctx.lineTo(A[i][0], A[i][1]); else ctx.moveTo(A[i][0], A[i][1]); }
    for (let i = M; i >= 0; i--) { const t = 0.36 + 0.1 * Math.sin(i * 0.5 + k.w); ctx.lineTo(lerp(A[i][0], B[i][0], t), lerp(A[i][1], B[i][1], t)); }
    ctx.closePath(); ctx.fillStyle = 'rgba(10,18,84,0.3)'; ctx.fill();
    // 受光那一侧的一道高光（两头尖）
    const hl = (t0, t1, pos, w, col) => {
      const P = []; for (let i = Math.round(M * t0); i <= Math.round(M * t1); i++) P.push({ x: lerp(B[i][0], A[i][0], pos), y: lerp(B[i][1], A[i][1], pos) });
      ctx.beginPath(); ribbonPath(ctx, P, s => w * Math.pow(Math.sin(Math.PI * clamp(s, 0.001, 0.999)), 0.7), 20); ctx.fillStyle = col; ctx.fill();
    };
    hl(0.26, 0.74, 0.2, 1.5, 'rgba(176,214,255,0.62)');
    if (k.w > 14) hl(0.5, 0.86, 0.36, 0.9, 'rgba(200,228,255,0.5)');
    ctx.restore();
  }
}
function drawLocksFillFlat(ctx, locks) {
  for (const k of locks) {
    const c = k.chain, n = c.length;
    ctx.beginPath(); lockPath(ctx, c, k.w, k.curl, k.rt);
    ctx.fillStyle = hairGrad(ctx, c[0].x, c[0].y, c[n - 1].x, c[n - 1].y, k.purple, k.dark); ctx.fill();
  }
  // 每束头发里一条浅色发丝
  for (const k of locks) {
    if (k.w < 14) continue;
    const { cl } = ribbonPts(k.chain, s => 0, 24);
    const { L, R } = ribbonPts(k.chain, s => k.w * lockProfile(s) * 0.38, 24);
    const side = k.curl > 0 ? L : R;
    ctx.beginPath();
    for (let i = 7; i <= 17; i++) { if (i === 7) ctx.moveTo(side[i][0], side[i][1]); else ctx.lineTo(side[i][0], side[i][1]); }
    ctx.lineWidth = 1.5; ctx.strokeStyle = 'rgba(140,190,255,0.5)'; ctx.lineCap = 'round'; ctx.stroke();
  }
  for (const k of locks) {
    if (!k.seam) continue;
    const { L, R } = ribbonPts(k.chain, s => k.w * lockProfile(s) * 0.9, 24);
    const side = k.seam > 0 ? R : L;
    ctx.beginPath();
    for (let i = 4; i <= 14; i++) { if (i === 4) ctx.moveTo(side[i][0], side[i][1]); else ctx.lineTo(side[i][0], side[i][1]); }
    ctx.lineWidth = 1.3; ctx.strokeStyle = 'rgba(20,34,96,0.6)'; ctx.lineCap = 'round'; ctx.stroke();
  }
}
function locksOf(st, g, defs) { return st.groups[g].map((ch, i) => ({ chain: ch, w: defs[i].w, curl: defs[i].curl, purple: defs[i].purple, seam: defs[i].seam, dark: i % 2 === 1, rt: defs[i].rt })); }

function withXf(ctx, m, fn) { ctx.save(); ctx.transform(m.a, m.b, m.c, m.d, m.tx, m.ty); fn(); ctx.restore(); }

// part：导出给游戏用。'below' 只画头盔下面那些层，'above' 只画头盔上面那些层（拉头盔的那只手），两种都不画头盔和弹簧
// （游戏里头盔、弹簧用原版自己的图，夹在这两层中间）。不传就全画。
// 外轮廓加粗：原版人物最外面那一圈墨线比里面的线粗，而且朝下、背光的一侧更粗一点。
// 做法：先把她自己（不带道具、头盔）画到一张临时画布上，染成墨色，往四周各挪一点垫在底下。
const OUTLINE = { r: 1.5, dx: 0.5, dy: 0.7 };     // 角色单位：四周加粗多少、再往背光一侧偏多少
// part：只给这一层描（导出给游戏时头盔上、下两层各描各的）。
// minus：描出来的边里，落在 minus 这一层身上的部分去掉。头盔上面那层（拉头盔的小臂和手）用：
// 小臂在胳膊肘那儿是接在下面那层的上臂上的，不去掉的话上臂上会横着多出一道黑边。
const OUTCVS = [];
function outCanvas(i, cv) {
  if (!OUTCVS[i]) OUTCVS[i] = document.createElement('canvas');
  const c = OUTCVS[i];
  if (c.width !== cv.width || c.height !== cv.height) { c.width = cv.width; c.height = cv.height; }
  const o = c.getContext('2d');
  o.setTransform(1, 0, 0, 1, 0, 0); o.globalCompositeOperation = 'source-over'; o.clearRect(0, 0, cv.width, cv.height);
  return o;
}
function drawOutline(ctx, sk, st, gi, part, minus) {
  const cv = ctx.canvas, m = ctx.getTransform();
  const o = outCanvas(0, cv);
  o.setTransform(m); drawCharacter(o, sk, st, gi, part, true);
  o.setTransform(1, 0, 0, 1, 0, 0); o.globalCompositeOperation = 'source-in'; o.fillStyle = C.ink; o.fillRect(0, 0, cv.width, cv.height);
  const k = Math.sqrt(Math.abs(m.a * m.d - m.b * m.c)), r = OUTLINE.r * k;
  // 偏的方向跟着镜像走
  const bx = (m.a * OUTLINE.dx + m.c * OUTLINE.dy), by = (m.b * OUTLINE.dx + m.d * OUTLINE.dy);
  const stamp = t => { for (let i = 0; i < 12; i++) { const a = i / 12 * Math.PI * 2; t.drawImage(OUTCVS[0], bx + Math.cos(a) * r, by + Math.sin(a) * r); } };
  ctx.save(); ctx.setTransform(1, 0, 0, 1, 0, 0);
  if (minus) {
    const t = outCanvas(1, cv); stamp(t);
    const b = outCanvas(2, cv); b.setTransform(m); drawCharacter(b, sk, st, gi, minus, true);
    t.globalCompositeOperation = 'destination-out'; t.drawImage(OUTCVS[2], 0, 0);
    ctx.drawImage(OUTCVS[1], 0, 0);
  } else stamp(ctx);
  ctx.restore();
}
function drawCharacter(ctx, sk, st, gi, part, maskOnly) {
  // 有头盔的帧分两层描边（和导出给游戏的两层一致）：下面那层在最开头描，上面那层等画到它的时候再描
  const outline = SHADE && !maskOnly;
  if (outline && part !== 'above') drawOutline(ctx, sk, st, gi, part || (sk.helmet ? 'below' : undefined));
  let aboveOutlined = false;
  CHAR_M = ctx.getTransform();
  const hx = headXf(sk, st.yaw), back = sk.back, hk = sk.hk;
  // 正面的头按朝右画，朝左时镜像；转身那一两帧略收窄
  const tn = headTurn(st.yaw);
  const hxm = back ? hx : { a: hx.a * tn.m, b: hx.b * tn.m, c: hx.c, d: hx.d, tx: hx.tx, ty: hx.ty };
  const worn = !!sk.helmet && hk >= 1;
  // 头盔罩下来以后，头在面罩中线以上的部分一律不画（都在头盔里面，也免得头饰从头盔边上露出来）
  let hm = null;
  if (sk.helmet) { hm = Object.assign({}, sk.helmet); hm.tx += sk.headShift.x; hm.ty += HELMET_DROP * hk + sk.headShift.y; }
  const underHelmet = fn => {
    if (!hm) return fn();
    ctx.save(); ctx.beginPath();
    const q = [[-600, 2], [600, 2], [600, 900], [-600, 900]].map(p => ap(hm, p[0], p[1]));
    ctx.moveTo(q[0].x, q[0].y); for (let i = 1; i < 4; i++) ctx.lineTo(q[i].x, q[i].y); ctx.closePath(); ctx.clip();
    fn(); ctx.restore();
  };
  const dressO = { sL: sk.sL, sR: sk.sR, neck: sk.neckL, yaw: back ? 0 : 0.36 + st.yaw * 0.5, sway: st.sway, lift: st.lift };
  const arms = sk.arms;
  // 手臂弯曲方向
  for (const a of arms) {
    const mid = { x: (a.S.x + a.E.x) / 2, y: (a.S.y + a.E.y) / 2 };
    const cr = (a.E.x - a.S.x) * (sk.head.P.y - 70 - mid.y) - (a.E.y - a.S.y) * (sk.head.P.x - mid.x);
    a.bowSide = cr > 0 ? -1 : 1;
  }
  const roles = [];
  for (const e of sk.els) {
    if (e.sym === 'arm_upper') roles.push({ r: 'upper', arm: arms.find(a => a.uIdx === e.idx) });
    else if (e.sym === 'arm_lower') roles.push({ r: 'fore', arm: arms.find(a => a.lIdx === e.idx) });
    else if (e.sym === 'hand_paint') roles.push({ r: 'hand', arm: arms.find(a => a.hIdx === e.idx) });
    else if (e.sym === 'leg') roles.push({ r: 'leg', leg: sk.legs.find(l => l.idx === e.idx) });
    else if (e.sym === 'skirt') roles.push({ r: 'dress' });
    else if (e.sym === 'neck') roles.push({ r: 'neck' });
    else if (e.sym === 'snapto_headshape') roles.push({ r: 'head' });
    else if (e.sym === 'helmet_int') roles.push({ r: 'helmet', e });
    else if (e.sym === 'spring2') roles.push({ r: 'spring', e });
  }
  roles.reverse();
  const backHead = () => {
    hairGroup(ctx, () => withXfPath(ctx, hx, () => spline(ctx, backCapPts(), true)), locksOf(st, 'long', BACK_LOCKS));
    withXf(ctx, hx, () => drawHeadBack(ctx, { ahoge: st.ahoge }));
  };
  if (!back && part !== 'above') underHelmet(() => {
    // 长发发束先统一描边，再画后面那团头发，最后给发束填色：发束和头发接在一起，中间没有线
    const locks = locksOf(st, 'long', FRONT_LOCKS);
    ctx.lineJoin = 'round'; ctx.beginPath(); for (const k of locks) lockPath(ctx, k.chain, k.w, k.curl, k.rt);
    ctx.lineWidth = LW * 2; ctx.strokeStyle = C.ink; ctx.stroke();
    withXf(ctx, hxm, () => { ctx.translate(TUCK_CX, 0); ctx.scale(1 - TUCK * (st.tuck || 0), 1); ctx.translate(-TUCK_CX, 0); drawHairBack(ctx); });
    drawLocksFill(ctx, locks);
  });
  let hairDone = false, zone = 0; const seen = new Set();
  for (const it of roles) {
    if (it.r === 'helmet' || it.r === 'spring') { zone = 1; if (part) continue; }
    if (part && (it.r === 'fore' || it.r === 'hand') && !seen.has(it.arm)) { seen.add(it.arm); continue; }
    if ((part === 'below' && zone === 1) || (part === 'above' && zone === 0)) continue;
    if (outline && zone === 1 && it.r !== 'helmet' && it.r !== 'spring' && !aboveOutlined) { aboveOutlined = true; drawOutline(ctx, sk, st, gi, 'above', 'below'); }
    switch (it.r) {
      case 'upper': drawUpperArm(ctx, it.arm, back); break;
      // 小臂和手一起画，放在两者里靠前的那一层：整只手 → 小臂 → 手上的肤色
      case 'fore': case 'hand':
        if (!seen.has(it.arm)) { seen.add(it.arm); break; }
        // 夹在两只手中间的东西（比如两只手捧着的米团）：画在这只手和小臂的下面
        if (sk.props && !maskOnly) for (const p of sk.props) if (p.layer === 'prehand' && sk.lr[p.arm] === it.arm) p.draw(ctx);
        drawHand(ctx, it.arm); drawForearm(ctx, it.arm); drawHand(ctx, it.arm, true);
        // 拿在这只手里的东西：紧跟着这只手画（手在后面，东西在前面）
        if (sk.props && !maskOnly) for (const p of sk.props) if (p.layer === 'hand' && sk.lr[p.arm] === it.arm) p.draw(ctx);
        break;
      case 'leg': drawLeg(ctx, it.leg); break;
      case 'dress': withXf(ctx, sk.torso, () => back ? drawDressBack(ctx, dressO) : drawDressFront(ctx, dressO)); break;
      case 'neck':
        if (back) break;
        {
          const g = dressGeom(dressO);
          const a = ap(sk.torso, dressO.neck.x, g.top + 6), b = ap(hx, st.yaw * 2, -9);
          drawNeck(ctx, a, b);
          withXf(ctx, sk.torso, () => drawCollar(ctx, dressO));
        }
        break;
      case 'head':
        if (back) { withXf(ctx, hx, () => drawCheekBack(ctx)); break; }
        {
          const ex = sk.expr ? Object.assign({ eyes: 'open', mouth: 'smile', blink: 0 }, sk.expr) : expression(sk, gi);
          const sw = sideSway(st, sk, tn.sgn);
          underHelmet(() => withXf(ctx, hxm, () => drawHeadFront(ctx, { eyes: ex.eyes, mouth: ex.mouth, blink: ex.blink, ahoge: st.ahoge * tn.sgn, ahogeK: 1, worn, bare: !!sk.helmet, swN: sw.n, swF: sw.f, blush: ex.blush, gaze: ex.gaze, wink: ex.wink, puff: ex.puff, shine: ex.shine })));
          if (sk.props && !maskOnly) for (const p of sk.props) if (p.layer === 'mid') p.draw(ctx);
        }
        break;
      case 'helmet': {
        if (maskOnly) break;
        drawSprite(ctx, IMG.helmet, hm, HELMET_META); break;
      }
      case 'spring': {
        if (maskOnly) break;
        const m = Object.assign({}, it.e); const ext = HELMET_DROP * hk + sk.headShift.y;
        m.d = m.d * (1 + ext / (119 * m.d)); m.ty += ext / 2;
        drawSprite(ctx, IMG.spring, m, SPRING_META); break;
      }
    }
  }
  if (part === 'above') return;
  if (back && !hairDone) backHead();
  if (sk.props && !maskOnly) for (const p of sk.props) if (p.layer !== 'mid' && p.layer !== 'hand' && p.layer !== 'prehand') p.draw(ctx);
}
// 两侧鬓发的摆动量：用两条看不见的弹簧链算出发梢落后了多少（头的局部坐标，已按朝向换算）
function sideSway(st, sk, sgn) {
  const g = st.groups.side;
  if (!g || !g.prevT) return { n: 0, f: 0 };
  const c = Math.cos(sk.head.tilt), s = Math.sin(sk.head.tilt);
  const dev = i => { const p = g[i][N - 1], t = g.prevT[i][N - 1]; return clamp(((p.x - t.x) * c + (p.y - t.y) * s) / sk.head.sx * sgn, -13, 13); };
  return sgn > 0 ? { n: dev(0), f: dev(1) } : { n: dev(1), f: dev(0) };
}
function withXfPath(ctx, m, fn) {
  // 在变换下往当前路径里加子路径（不 beginPath）
  ctx.save(); ctx.transform(m.a, m.b, m.c, m.d, m.tx, m.ty); fn(); ctx.restore();
}

// view: {K, W, H, ox, oy, bg}；画布像素 = (ox + x/2*K, oy + y/2*K)
// 这一帧建筑的样子：bg = working（屏幕和灯亮着）/ off；rail = 她站在台子上（栏杆画在她前面）
function sceneOf(sk, e) {
  if (sk.scene) return sk.scene;
  const { clip, f } = e;
  return { bg: (clip === 'working_pre' && f < 8) || (clip === 'working_pst' && f > 64) ? 'off' : 'working',
    rail: (clip === 'working_pre' && f >= 35) || (clip === 'working_pst' && f < 36) || clip.includes('loop') };
}
function applyXf(ctx, xf) { if (xf) { ctx.translate(xf.x, xf.y); ctx.scale(xf.sx, xf.sy); ctx.translate(-xf.x, -xf.y); } }
function drawFrame(canvas, gi, st, view) {
  const sk = frameSk(gi), sc = sceneOf(sk, SEQ[gi]);
  const ctx = canvas.getContext('2d');
  const K = view.K;
  ctx.setTransform(1, 0, 0, 1, 0, 0);
  ctx.clearRect(0, 0, canvas.width, canvas.height);
  if (view.bgColor) { ctx.fillStyle = view.bgColor; ctx.fillRect(0, 0, canvas.width, canvas.height); }
  const bx = view.ox - 164 * K, by = view.oy - 293 * K;
  const img = n => { ctx.imageSmoothingEnabled = true; ctx.imageSmoothingQuality = 'high'; ctx.drawImage(IMG[n], bx, by, 294 * K, 307 * K); };
  const charXf = () => ctx.setTransform(K / 2, 0, 0, K / 2, view.ox, view.oy);
  if (view.bg) {
    img(sc.bg === 'working' ? 'back_working' : 'back');
    if (sc.mon) { ctx.setTransform(K, 0, 0, K, bx, by); drawMonitor(ctx, sc.mon); ctx.setTransform(1, 0, 0, 1, 0, 0); }
    if (sk.none || !sk.helmet) img('bld_helmet');
  }
  // 导出给游戏：不画控制器，只画她自己（和屏幕上那层小鲸鱼）；view.part 见 drawCharacter
  const part = view.game ? (view.part || 'below') : undefined;
  if (view.game && part === 'below' && sc.mon) { ctx.setTransform(K, 0, 0, K, bx, by); drawMonitor(ctx, sc.mon); ctx.setTransform(1, 0, 0, 1, 0, 0); }
  if (sc.under && (!view.game || part === 'below')) { charXf(); sc.under(ctx); ctx.setTransform(1, 0, 0, 1, 0, 0); }
  if (!sk.none) {
    if (sk.fx) { if (part !== 'above') drawCharFx(ctx, canvas, view, sk, st, gi); }
    else { charXf(); applyXf(ctx, sk.xf); drawCharacter(ctx, sk, st, gi, part); }
  }
  if (part !== 'above') {
    if (sc.over) { charXf(); sc.over(ctx); }
    ctx.setTransform(1, 0, 0, 1, 0, 0);
    if (view.bg && sc.rail) img('front');
    if (sc.top) { charXf(); sc.top(ctx); }
  }
  ctx.setTransform(1, 0, 0, 1, 0, 0);
  return sk;
}

// 从头按顺序推进到第 gi 帧（保证摆动状态连续）
let ST = null, STI = -1;
function advance(gi) {
  if (ST && gi === STI) return ST;     // 同一帧画第二遍（导出时分两层）：状态不动
  if (!ST || gi < STI) { ST = newState(); STI = -1; ST.fresh = true; }
  let from = STI + 1;
  if (gi - from > 45) { from = gi - 45; ST.fresh = true; }
  for (let i = from; i <= gi; i++) {
    const sk = frameSk(i);
    if (sk.none) ST.fresh = true; else { stepSim(ST, sk, ST.fresh); ST.fresh = false; }
    STI = i;
  }
  return ST;
}
function renderFrame(gi, view) {
  const cv = document.getElementById('cv');
  if (cv.width !== view.W || cv.height !== view.H) { cv.width = view.W; cv.height = view.H; }
  const st = advance(gi);
  drawFrame(cv, gi, st, view);
  return cv.toDataURL('image/png');
}

// ---- 导出给游戏 ----
// 这一帧在游戏里要用到的东西：属于哪一段（tag）、头盔和弹簧的变换（原版符号的帧号 + 2×3 矩阵，和 drawCharacter 里画的位置一致）
function gameInfo(gi) {
  const e = SEQ[gi], sk = frameSk(gi), o = { tag: e.tag || '', none: !!sk.none };
  if (!sk.none && sk.helmet) {
    const hk = sk.hk, m6 = m => [m.a, m.b, m.c, m.d, m.tx, m.ty];
    const hm = Object.assign({}, sk.helmet); hm.tx += sk.headShift.x; hm.ty += HELMET_DROP * hk + sk.headShift.y;
    o.helmet = { frame: sk.helmet.frame, m: m6(hm) };
    if (sk.spring) { const m = Object.assign({}, sk.spring), ext = HELMET_DROP * hk + sk.headShift.y; m.d = m.d * (1 + ext / (119 * m.d)); m.ty += ext / 2; o.spring = { frame: sk.spring.frame, m: m6(m) }; }
  }
  return o;
}
// 画一帧（透明底），裁到有内容的范围。返回 {x, y, w, h, url}（x、y 是裁出来那块的左上角在画布上的位置），整帧是空的返回 null
function renderGame(gi, view) {
  const cv = document.getElementById('cv');
  if (cv.width !== view.W || cv.height !== view.H) { cv.width = view.W; cv.height = view.H; }
  const st = advance(gi);
  drawFrame(cv, gi, st, view);
  const d = cv.getContext('2d').getImageData(0, 0, view.W, view.H).data;
  let x0 = view.W, y0 = view.H, x1 = -1, y1 = -1;
  for (let y = 0; y < view.H; y++) for (let x = 0, p = y * view.W * 4 + 3; x < view.W; x++, p += 4) if (d[p] > 2) { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; }
  if (x1 < 0) return null;
  x0 = Math.max(0, x0 - 1); y0 = Math.max(0, y0 - 1); x1 = Math.min(view.W - 1, x1 + 1); y1 = Math.min(view.H - 1, y1 + 1);
  if (!renderGame.cv) renderGame.cv = document.createElement('canvas');
  const c2 = renderGame.cv; c2.width = x1 - x0 + 1; c2.height = y1 - y0 + 1;
  c2.getContext('2d').drawImage(cv, x0, y0, c2.width, c2.height, 0, 0, c2.width, c2.height);
  return { x: x0, y: y0, w: c2.width, h: c2.height, url: c2.toDataURL('image/png') };
}
