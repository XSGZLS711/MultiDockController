'use strict';
// 啾啾的头。正面用的是四分之三侧脸（按朝画面右来画，朝左时整体镜像），另有一个斜背面。
// 正面的形状是从设计稿 G13 上逐块描出来的（head_g13.js，由 trace.py 生成）；
// 头的局部坐标：原点 = 脖子根，y 向上为负。
// 朝向：sgn = 朝右 +1 / 朝左 -1；t = 转过去了多少；m = 画的时候 x 方向的缩放（转身那一两帧略收窄）
function headTurn(yaw) {
  const sgn = yaw >= 0 ? 1 : -1, t = clamp(Math.abs(yaw) / 0.85, 0, 1);
  return { sgn, t, m: sgn * lerp(0.62, 1, smooth(t)) };
}

// 两头收尖的墨线（发丝、眉毛用）。w = 最粗处的半宽；a/b = 起点、终点相对最粗处的比例
function taper(ctx, pts, w, a = 1, b = 0.12, color = C.ink) {
  const P = pts.map(p => Array.isArray(p) ? { x: p[0], y: p[1] } : p);
  ctx.beginPath();
  ribbonPath(ctx, P, s => w * lerp(a, b, Math.pow(s, 2.2)) * Math.min(1, (1 - s) * 9 + 0.12), 30);
  ctx.fillStyle = color; ctx.fill();
}
// 让一圈点都按同一个方向绕（几块形状放进同一条路径里一起填色时，方向相反的重叠处会被挖空）
function cw(pts) {
  let a = 0;
  for (let i = 0; i < pts.length; i++) { const p = pts[i], q = pts[(i + 1) % pts.length]; a += p[0] * q[1] - q[0] * p[1]; }
  return a < 0 ? pts.slice().reverse() : pts;
}

// ---------------- 从设计稿描出来的头（head_g13.js）----------------
// 每一块 = 若干层 {c: 颜色, p: [多边形...]}，按顺序叠着填色；墨线也是一层填色，所以线的粗细和设计稿一样。
const G13_COL = { ink: () => C.ink, hair: () => C.hair, skin: () => C.skin };
function g13(ctx, name, warp) {
  for (const it of G13.P[name]) {
    ctx.beginPath();
    for (const poly of it.p) {
      for (let i = 0; i < poly.length; i++) {
        let x = poly[i][0], y = poly[i][1];
        if (warp) { const q = warp(x, y); x = q[0]; y = q[1]; }
        if (i) ctx.lineTo(x, y); else ctx.moveTo(x, y);
      }
      ctx.closePath();
    }
    ctx.fillStyle = G13_COL[it.c] ? G13_COL[it.c]() : it.c;
    ctx.fill('evenodd');
  }
}
function g13Path(ctx, name, layer) {
  for (const poly of G13.P[name][layer].p) { poly.forEach((p, i) => i ? ctx.lineTo(p[0], p[1]) : ctx.moveTo(p[0], p[1])); ctx.closePath(); }
}
const EYE_N = { x: -2, y: -51 }, EYE_F = { x: 45.9, y: -52 }, MOUTH = { x: 24.2, y: -23.2 }, AHOGE_ROOT = { x: -0.7, y: -155 };

// 一只眼睛：眼眶、眼白、虹膜的墨圈和底色都照画不动，只有虹膜里面的几层（两层浅蓝、瞳孔）按 gaze 挪，裁在虹膜里；高光挪一半。
// （以前整个虹膜一起挪：原画里虹膜贴着眼眶的那一侧没有眼眶线，虹膜一挪开，那里露出没有边的眼白和眼眶线的毛边，看着像残留。）
// gaze = {x, y}（头的局部单位，近侧眼睛整量，远侧眼睛乘 k）
function drawEye(ctx, nm, gaze, k) {
  const L = G13.P[nm], gx = gaze ? (gaze.x || 0) * k : 0, gy = gaze ? (gaze.y || 0) * k : 0;
  const path = it => { for (const poly of it.p) { poly.forEach((p, i) => i ? ctx.lineTo(p[0], p[1]) : ctx.moveTo(p[0], p[1])); ctx.closePath(); } };
  const one = it => { ctx.beginPath(); path(it); ctx.fillStyle = G13_COL[it.c] ? G13_COL[it.c]() : it.c; ctx.fill('evenodd'); };
  const wi = L.findIndex(it => it.c === '#ffffff'), last = L.length - 1, base = wi + 2;
  for (let i = 0; i <= wi; i++) one(L[i]);
  // 上眼睑在眼白上压出的一道影子
  if (SHADE) {
    const c = nm === 'eyeN' ? EYE_N : EYE_F, hw = nm === 'eyeN' ? 26 : 18;
    ctx.save(); ctx.beginPath(); path(L[wi]); ctx.clip('evenodd');
    blob(ctx, [[c.x - hw, c.y - 34, 1], [c.x + hw, c.y - 34, 1], [c.x + hw, c.y - 7, 1], [c.x, c.y - 12.5], [c.x - hw, c.y - 7, 1]], '#cfd9f1');
    ctx.restore();
  }
  if (!gx && !gy) { for (let i = wi + 1; i <= last; i++) one(L[i]); return; }
  for (let i = wi + 1; i <= base; i++) one(L[i]);
  ctx.save(); ctx.beginPath(); path(L[base]); ctx.clip('nonzero');
  ctx.save(); ctx.translate(gx, gy); for (let i = base + 1; i < last - 1; i++) one(L[i]); ctx.restore();
  ctx.translate(gx * 0.5, gy * 0.5); one(L[last - 1]);
  ctx.restore();
  one(L[last]);
}

// 闭眼 / 笑眼：一道两头收尖的粗弧。hw = 半宽，dir = 外眼角在哪一侧
function drawEyeClosed(ctx, c, hw, dir, happy) {
  const up = happy ? -1 : 1, y0 = c.y + (happy ? -1 : 7);
  ctx.beginPath();
  ctx.moveTo(c.x - hw, y0 - up * 1.5); ctx.quadraticCurveTo(c.x, y0 + up * 13, c.x + hw, y0 - up * 1.5);
  ctx.quadraticCurveTo(c.x, y0 + up * 6.5, c.x - hw, y0 - up * 1.5); ctx.closePath();
  ctx.fillStyle = C.ink; ctx.fill(); ctx.lineWidth = 2; ctx.lineJoin = 'round'; ctx.strokeStyle = C.ink; ctx.stroke();
  // 外眼角的小翘
  const ex = c.x - dir * hw;
  ctx.beginPath(); ctx.moveTo(ex, y0 - up * 1.5); ctx.lineTo(ex - dir * 5.5, y0 - up * 1.5 + (happy ? -3.5 : 2.5)); ctx.lineWidth = 2.6; ctx.lineCap = 'round'; ctx.stroke();
}
function drawMouth(ctx, x, y, mode) {
  ctx.save(); ctx.translate(x, y);
  ctx.lineCap = 'round'; ctx.lineJoin = 'round';
  if (mode === 'ah') { ctx.translate(0, 1); ctx.scale(0.62, 0.66); mode = 'open'; }   // 咬东西：张得小小的
  if (mode === 'tiny') { ctx.translate(0, 0.5); ctx.scale(0.45, 0.5); mode = 'open'; }  // 哼歌的小口型
  if (mode === 'yawn') {
    // 打哈欠：竖着的大椭圆
    const mp = () => { ctx.beginPath(); ctx.ellipse(0, 5, 7.5, 11, 0, 0, Math.PI * 2); };
    mp(); ctx.fillStyle = '#a23a55'; ctx.fill();
    ctx.save(); ctx.clip(); ctx.beginPath(); ctx.ellipse(0, 15, 6, 5, 0, 0, Math.PI * 2); ctx.fillStyle = '#ff8f9f'; ctx.fill(); ctx.restore();
    mp(); ctx.lineWidth = 2.2; ctx.strokeStyle = C.ink; ctx.stroke();
    ctx.restore(); return;
  }
  if (mode === 'cat') {
    // ω 形的猫嘴（得意、满足）
    ctx.beginPath(); ctx.moveTo(-8, -1.5); ctx.quadraticCurveTo(-4.5, 5, -0.5, 0); ctx.quadraticCurveTo(3.5, 5, 7.5, -1.5);
    ctx.lineWidth = 2.4; ctx.strokeStyle = C.ink; ctx.stroke(); ctx.restore(); return;
  }
  if (mode === 'wavy') {
    // 不好意思的波浪嘴
    ctx.beginPath(); ctx.moveTo(-8, 1); for (let k = 1; k <= 4; k++) ctx.quadraticCurveTo(-8 + (k - 0.5) * 4, k % 2 ? -2.6 : 3.4, -8 + k * 4, 1);
    ctx.lineWidth = 2.2; ctx.strokeStyle = C.ink; ctx.stroke(); ctx.restore(); return;
  }
  if (mode === 'flat') { ctx.beginPath(); ctx.moveTo(-5, 1); ctx.lineTo(5, 1.5); ctx.lineWidth = 2.3; ctx.strokeStyle = C.ink; ctx.stroke(); ctx.restore(); return; }
  if (mode === 'open') {
    const mp = () => { ctx.beginPath(); ctx.moveTo(-9, -3.2); ctx.quadraticCurveTo(0, -0.6, 9, -3.2); ctx.bezierCurveTo(8.6, 7.5, 4.5, 11, 0, 11); ctx.bezierCurveTo(-4.5, 11, -8.6, 7.5, -9, -3.2); ctx.closePath(); };
    mp(); ctx.fillStyle = '#a23a55'; ctx.fill();
    ctx.save(); ctx.clip(); ctx.beginPath(); ctx.ellipse(0.5, 11, 6, 4.6, 0, 0, Math.PI * 2); ctx.fillStyle = '#ff8f9f'; ctx.fill(); ctx.restore();
    mp(); ctx.lineWidth = 2; ctx.strokeStyle = C.ink; ctx.stroke();
  } else if (mode === 'o') {
    ctx.beginPath(); ctx.ellipse(0, 2, 3.8, 4.8, 0, 0, Math.PI * 2); ctx.fillStyle = '#a23a55'; ctx.fill(); ctx.lineWidth = 2; ctx.strokeStyle = C.ink; ctx.stroke();
  } else if (mode === 'chew1' || mode === 'chew2') {
    // 嚼东西：抿着的小嘴，左右来回动
    const k = mode === 'chew1' ? 1 : -1;
    ctx.beginPath(); ctx.moveTo(-5.5 + k, 0.5); ctx.quadraticCurveTo(-2.5 + k, 3.2 + k * 0.6, 0.3 + k, 0.4); ctx.quadraticCurveTo(3 + k, 3.2 - k * 0.6, 5.8 + k, 0.5);
    ctx.lineWidth = 2.3; ctx.strokeStyle = C.ink; ctx.stroke();
  } else {
    // 微笑：两头略翘的小弧
    ctx.beginPath(); ctx.moveTo(-9.4, -2.6); ctx.bezierCurveTo(-6.5, 4.6, 6.5, 4.6, 9.4, -2.6);
    ctx.lineWidth = 2.5; ctx.strokeStyle = C.ink; ctx.stroke();
  }
  ctx.restore();
}


// ---------------- 手绘质感：暗部、高光、发丝 ----------------
// 原版的人物都是「平涂 + 一块硬边的暗部 + 几道墨线」。下面这些都画在描出来的形状里面（先裁到那一块的填色范围），墨线不受影响。
function g13Clip(ctx, name, layer, warp, only) {
  ctx.beginPath();
  G13.P[name][layer].p.forEach((poly, k) => {
    if (only && !only.includes(k)) return;
    poly.forEach((p, i) => { let x = p[0], y = p[1]; if (warp) { const q = warp(x, y); x = q[0]; y = q[1]; } if (i) ctx.lineTo(x, y); else ctx.moveTo(x, y); });
    ctx.closePath();
  });
  ctx.clip('evenodd');
}
// 一块硬边的色块（过点样条，[x, y, 1] 是尖角）
function blob(ctx, pts, color, warp) {
  const P = warp ? pts.map(p => { const q = warp(p[0], p[1]); return [q[0], q[1], p[2]]; }) : pts;
  ctx.beginPath(); spline(ctx, P, true); ctx.fillStyle = color; ctx.fill();
}
// 两头尖的一道（高光用）
function streak(ctx, pts, w, color, warp) {
  const P = pts.map(p => { const q = warp ? warp(p[0], p[1]) : p; return { x: q[0], y: q[1] }; });
  ctx.beginPath(); ribbonPath(ctx, P, s => w * Math.pow(Math.sin(Math.PI * clamp(s, 0.001, 0.999)), 0.8), 18); ctx.fillStyle = color; ctx.fill();
}
// 一根发丝：从 a 端粗、到 b 端收尖的墨线
function strand(ctx, pts, w, warp, color) {
  taper(ctx, warp ? pts.map(p => warp(p[0], p[1])) : pts, w, 1, 0.1, color);
}

// 前面那片头发（头顶 + 刘海 + 鬓发）上的暗部和高光。光从她的后上方来（画面左上），脸那一侧、每一绺的下缘是暗的。
// 每块暗部靠墨线的那条边都画到墨线外面去（反正裁在填色范围里），所以只有朝里的那条边要画准。
function shadeHairFront(ctx, warp) {
  ctx.save(); g13Clip(ctx, 'front', 1, warp);
  const D = C.hairShade, Lc = C.hairStreak;
  // 发箍在头发上压出的一道影子
  blob(ctx, [[-90, -100, 1], [-78, -122], [-52, -140], [-20, -152], [10, -156], [42, -150], [66, -134], [84, -108, 1], [72, -112, 1], [58, -126], [36, -138], [8, -143], [-20, -140], [-46, -129], [-64, -113]], D);
  // 头顶转到远侧的那一面 + 远侧的鬓发
  blob(ctx, [[27, -150, 1], [41, -138], [53, -124], [60, -109], [59.5, -95], [62, -79], [58, -40, 1], [92, -40, 1], [92, -125], [62, -158]], D, warp);
  // 近侧鬓发：挨着耳朵的那条边
  blob(ctx, [[-61, -76, 1], [-54.5, -62], [-51.5, -40], [-45, -18], [-33, -1], [-18, 14, 1], [-50, 10], [-64, -15], [-72, -45], [-70, -72]], D, warp);
  // 刘海三绺的下缘
  blob(ctx, [[-10, -108, 1], [-17, -101], [-27, -88], [-37, -69, 1], [-20, -68], [-4, -96]], D);
  blob(ctx, [[-11.5, -103, 1], [-4, -92.5], [5, -83], [15, -77.5], [26, -74], [39, -70, 1], [42, -56], [0, -60], [-14, -85]], D);
  blob(ctx, [[43.5, -105, 1], [50, -98], [56, -93.5], [62, -84, 1], [64, -70], [42, -84]], D);
  // 高光：头顶下面一圈顺着发流的短道道，只在朝光的这一侧
  const band = [[-60, -93], [-52, -108], [-38, -120], [-21, -127], [-2, -130], [16, -128]];
  const cl = sampleCurve(band.map(p => ({ x: p[0], y: p[1] })), 30), o = { x: -4, y: -170 };
  for (let k = 1; k <= 29; k++) {
    const r = rnd(k), r2 = rnd(k + 50);
    if (r < 0.34) continue;
    const p = cl[k]; let dx = p.x - o.x, dy = p.y - o.y; const l = Math.hypot(dx, dy); dx /= l; dy /= l;
    const a = 3 + 5 * r2, b = 5 + 10 * r;
    streak(ctx, [[p.x - dx * a, p.y - dy * a], [p.x + dx * b, p.y + dy * b]], 1.1 + 1.2 * r2, Lc);
  }
  ctx.restore();
}
// 前面那片头发上多画的几根发丝（墨线，起笔都压在原有的墨线上，往里收尖）
function strandsHairFront(ctx, warp) {
  const w = 1.25;
  strand(ctx, [[-25.5, -80], [-27.5, -91], [-25.5, -104]], w);
  strand(ctx, [[-2, -84], [1.5, -96], [0.5, -110]], w);
  strand(ctx, [[23, -68], [24.5, -81], [21, -97]], w);
  strand(ctx, [[50.5, -90.5], [51.5, -102], [48.5, -114]], w * 0.9);
  strand(ctx, [[-13, -151.5], [-27, -141], [-38, -126]], w);
  strand(ctx, [[-60.5, -124], [-57.5, -110], [-59.5, -96]], w);
  strand(ctx, [[-58, -52], [-53, -32], [-45, -15]], w, warp);
  strand(ctx, [[66, -53], [69.5, -66], [69.5, -82]], w * 0.9, warp);
}

// ---------------- 头饰 ----------------
// 女仆发箍：沿 base 这条线立着的一圈白色荷叶边。base = [{x,y}]，o.h = 高度，o.k = 褶数
function drawHeadband(ctx, base, o = {}) {
  const n = 132, K = o.k || 9, h0 = o.h || 17;
  const cl = sampleCurve(base, n), C0 = { x: o.cx || 0, y: -84 };
  const nr = cl.map((p, i) => {
    const a = cl[Math.max(i - 1, 0)], b = cl[Math.min(i + 1, n)];
    let nx = -(b.y - a.y), ny = b.x - a.x; const l = Math.hypot(nx, ny) || 1; nx /= l; ny /= l;
    if (nx * (p.x - C0.x) + ny * (p.y - C0.y) < 0) { nx = -nx; ny = -ny; }
    return { x: nx, y: ny };
  });
  const H = s => h0 * pv(s) * (0.66 + 0.34 * Math.pow(Math.sin(Math.PI * clamp(lerp(0.05, 0.95, s), 0, 1)), 0.5));
  const bump = s => 0.7 + 0.3 * Math.pow(Math.abs(Math.sin(Math.PI * K * s)), 0.5);
  const pv = s => lerp(o.near || 1, o.far || 1, s);     // 近大远小
  const at = (i, d) => ({ x: cl[i].x + nr[i].x * d, y: cl[i].y + nr[i].y * d });
  ctx.lineJoin = 'round'; ctx.lineCap = 'round';
  ctx.beginPath();
  const b0 = at(0, -1.6); ctx.moveTo(b0.x, b0.y);
  for (let i = 0; i <= n; i++) { const s = i / n, p = at(i, H(s) * bump(s)); ctx.lineTo(p.x, p.y); }
  for (let i = n; i >= 0; i--) { const p = at(i, -1.6); ctx.lineTo(p.x, p.y); }
  ctx.closePath();
  ctx.fillStyle = C.white; ctx.fill(); ctx.lineWidth = LW; ctx.strokeStyle = C.ink; ctx.stroke();
  // 每个褶里一道淡紫的阴影，褶和褶之间一条细线
  for (let j = 0; j < K; j++) {
    const i = Math.round((j + 0.56) / K * n), s = i / n, a = at(i, 5.6), b = at(i, H(s) * 0.66);
    ctx.beginPath(); ctx.moveTo(a.x, a.y); ctx.lineTo(b.x, b.y); ctx.lineWidth = 3.3; ctx.strokeStyle = '#cfd3ee'; ctx.stroke();
  }
  for (let j = 1; j < K; j++) {
    const i = Math.round(j / K * n), s = i / n, a = at(i, 4.6), b = at(i, H(s) * 0.7 - 1.3);
    ctx.beginPath(); ctx.moveTo(a.x, a.y); ctx.lineTo(b.x, b.y); ctx.lineWidth = 1.15; ctx.strokeStyle = '#9aa3cf'; ctx.stroke();
  }
  // 底下那条发箍本体
  ctx.beginPath(); for (let i = 0; i <= n; i++) { const p = at(i, 3.4); if (i) ctx.lineTo(p.x, p.y); else ctx.moveTo(p.x, p.y); }
  ctx.lineWidth = 1.3; ctx.strokeStyle = '#9aa3cf'; ctx.stroke();
}



// ---------------- 正面（四分之三侧脸）----------------
// 腮帮子鼓起来的变形：远侧（x > 30）的脸颊往右下方鼓，近侧（x < 0）往左下方鼓，鼓得最多的地方在嘴角高度
function cheekWarp(puff) {
  const pn = typeof puff === 'object' ? puff.n : puff, pf = typeof puff === 'object' ? puff.f : puff;
  return (x, y) => {
    const by = Math.exp(-Math.pow((y + 19) / 12, 2));
    if (x > 24) { const w = smooth(clamp((x - 24) / 22, 0, 1)), d = 6.5 * pf * by * w; return [x + d * 0.94, y + d * 0.34]; }
    if (x < 2) { const w = smooth(clamp((2 - x) / 22, 0, 1)), d = 4.6 * pn * by * w; return [x - d * 0.9, y + d * 0.44]; }
    return [x, y];
  };
}
// 后面那一整团头发（画在身体后面）：整个头的头发轮廓，长发的发束从它下面接出去
function drawHairBack(ctx) {
  g13(ctx, 'back');
  if (!SHADE) return;
  // 后面那几块（脑后、耳朵后面）是里层，整块压暗一档
  ctx.save(); g13Clip(ctx, 'back', 1, null, [0, 1, 2, 3, 4, 5]); ctx.fillStyle = C.hairBack; ctx.fillRect(-140, -170, 280, 200); ctx.restore();
}
// o: {eyes, mouth, blink, ahoge, worn（眼睛已在头盔里）, bare（头饰收起）, swN, swF}；调用前 ctx 已经在头的局部坐标里（朝左时已镜像）
function drawHeadFront(ctx, o) {
  const swN = o.swN || 0, swF = o.swF || 0;
  ctx.lineJoin = 'round'; ctx.lineCap = 'round';
  g13(ctx, 'ear');
  // 鼓起来的腮帮子（嚼东西）：脸下半截的轮廓往外圆出去（整条轮廓一起变形，描边粗细不变），不是另外贴两个圆
  // puff = 数字（两边一样）或 {n, f}（近侧、远侧各鼓多少，嚼的时候两边轮流）
  g13(ctx, 'face', o.puff ? cheekWarp(o.puff) : null);
  // 腮红、痣
  ctx.save(); ctx.beginPath(); g13Path(ctx, 'face', 1); ctx.clip();
  for (const [bx, by, br] of [[-13.5, -27.5, 13], [56, -31, 11]]) {
    const g = ctx.createRadialGradient(bx, by, 0, bx, by, br);
    const bk = 1 + (o.blush || 0);
    g.addColorStop(0, `rgba(250,150,140,${0.5 * bk})`); g.addColorStop(0.6, `rgba(250,154,146,${0.3 * bk})`); g.addColorStop(1, 'rgba(250,160,150,0)');
    ctx.save(); ctx.translate(bx, by); ctx.scale(1, 0.74); ctx.translate(-bx, -by);
    ctx.beginPath(); ctx.arc(bx, by, br, 0, Math.PI * 2); ctx.fillStyle = g; ctx.fill(); ctx.restore();
  }
  ctx.beginPath(); ctx.ellipse(35.1, -42.3, 1.5, 1.25, 0.5, 0, Math.PI * 2); ctx.fillStyle = '#e39486'; ctx.fill();
  // 刘海在额头上投下的影子：把刘海的轮廓往下挪一点，裁在脸里面
  if (SHADE) { ctx.translate(1.2, 6.2); ctx.beginPath(); g13Path(ctx, 'front', 0); ctx.fillStyle = C.skinShade; ctx.fill(); }
  ctx.restore();
  // 眼睛
  if (!o.worn) {
    const lid = o.blink || 0, happy = o.eyes === 'happy';
    for (const [nm, c, hw, dir] of [['eyeN', EYE_N, 19, 1], ['eyeF', EYE_F, 11.5, -1]]) {
      const wink = o.wink && (o.wink === 'both' || (o.wink === 'N') === (nm === 'eyeN'));
      if (happy || wink || lid > 0.8) { drawEyeClosed(ctx, c, hw, dir, happy || wink); continue; }
      ctx.save();
      // 半闭：眼皮从上面盖下来一截（上半截不画，露出脸的肤色），盖到的位置画一道睫毛
      const yl = c.y - 21 + 30 * lid;
      if (lid > 0) { ctx.beginPath(); ctx.rect(c.x - 60, yl, 120, 80); ctx.clip(); }
      ctx.translate(c.x, c.y); if (o.eyes === 'wide') ctx.scale(1.05, 1.07); ctx.translate(-c.x, -c.y);
      drawEye(ctx, nm, o.gaze, nm === 'eyeN' ? 1 : 0.6);
      // 眼睛一亮（「好吃！」）：虹膜里多两颗星星高光
      if (o.shine) {
        const k = nm === 'eyeN' ? 1 : 0.62, gx = o.gaze ? (o.gaze.x || 0) * k : 0, gy = o.gaze ? (o.gaze.y || 0) * k : 0;
        ctx.globalAlpha = o.shine;
        star4(ctx, c.x + gx - 5 * k, c.y + gy - 4, 7.5 * k, '#ffffff');
        star4(ctx, c.x + gx + 5.5 * k, c.y + gy + 8, 4 * k, '#ffffff');
        ctx.globalAlpha = 1;
      }
      ctx.restore();
      if (lid > 0) {
        const x0 = c.x - dir * (hw + 4), x1 = c.x + dir * (hw - 1);
        ctx.beginPath(); ctx.moveTo(x0, yl + 3.5); ctx.quadraticCurveTo(c.x - dir * 2, yl - 7, x1, yl + 2.5);
        ctx.quadraticCurveTo(c.x - dir * 2, yl + 1.5, x0, yl + 3.5); ctx.closePath();
        ctx.fillStyle = C.ink; ctx.fill(); ctx.lineWidth = 2.2; ctx.lineJoin = 'round'; ctx.strokeStyle = C.ink; ctx.stroke();
      }
    }
  }
  drawMouth(ctx, MOUTH.x, MOUTH.y, o.mouth || 'smile');
  // 前面的头发：头顶、刘海、近侧的长鬓发。鬓发下半截跟着摆
  const warp = (swN || swF) ? (x, y) => { const w = clamp((y + 62) / 44, 0, 1.4); return [x + (x < 25 ? swN : swF) * w * w, y]; } : null;
  g13(ctx, 'front', warp);
  if (SHADE) { shadeHairFront(ctx, warp); strandsHairFront(ctx, warp); }
  // 发箍、鲸鳍、呆毛（头盔一罩过来就收起来）
  if (o.worn || o.bare) return;
  g13(ctx, 'finF'); g13(ctx, 'band'); g13(ctx, 'finN');
  ctx.save(); ctx.translate(AHOGE_ROOT.x, AHOGE_ROOT.y); ctx.rotate((o.ahoge || 0) * 0.55); ctx.translate(-AHOGE_ROOT.x, -AHOGE_ROOT.y); g13(ctx, 'ahoge'); shadeAhoge(ctx); ctx.restore();
}
// 呆毛：背光的一侧一道暗的，受光的一侧一道高光
function shadeAhoge(ctx) {
  if (!SHADE) return;
  crescent(ctx, () => g13Path(ctx, 'ahoge', 1), C.hair, C.hairShade, 2.6);
  ctx.save(); ctx.beginPath(); g13Path(ctx, 'ahoge', 1); ctx.clip();
  streak(ctx, [[-17, -177], [-17.5, -190], [-9, -201], [3, -205.5]], 1.25, C.hairStreak);
  ctx.restore();
}

// ---------------- 斜背面（脸朝画面右后方）----------------
function backCapPts() {
  return [[-78, -30], [-88, -62], [-88, -98], [-74, -138], [-40, -163], [0, -169], [40, -163], [72, -140], [84, -104], [80, -70], [66, -40], [40, -16], [0, -6], [-44, -12]];
}
// 背面露出来的一点脸颊和耳朵（画在头发下面）
function drawCheekBack(ctx) {
  shape(ctx, [[50, -14], [70, -19], [84, -34], [87, -52], [84, -66], [70, -78], [50, -70], [44, -40]], C.skin);
  // 耳朵
  shape(ctx, [[72, -72], [86, -76], [95, -64], [95, -48], [87, -38], [76, -40], [70, -56]], C.skin);
  line(ctx, [[79, -68], [88, -66], [90, -54], [85, -45]], 1.4, '#c9796f');
}
// 后脑勺本身和长发一起描边填色，这里只画上面的细节
function drawHeadBack(ctx, o) {
  const cp = backCapPts();
  ctx.save(); ctx.beginPath(); spline(ctx, cp, true); ctx.clip();
  const hl = 'rgba(96,140,226,0.34)';
  shape(ctx, [[-70, -108], [-44, -124], [-18, -130], [-22, -120, 1], [-34, -122], [-46, -110, 1], [-56, -112]], hl, 0);
  shape(ctx, [[6, -130], [36, -126], [62, -110], [48, -112, 1], [38, -120], [24, -116, 1], [14, -124]], hl, 0);
  ctx.restore();
  // 从发旋散开的发丝
  const hw = LW * 0.5, wx = -2, wy = -160;
  taper(ctx, [[wx, wy], [-6, -120], [-12, -62], [-14, -14]], hw * 0.8, 0.3, 1);
  taper(ctx, [[wx - 3, wy + 2], [-34, -124], [-48, -66], [-50, -18]], hw * 0.8, 0.3, 1);
  taper(ctx, [[wx + 3, wy + 1], [26, -128], [36, -70], [32, -20]], hw * 0.8, 0.3, 1);
  taper(ctx, [[wx + 8, wy + 4], [50, -126], [62, -80], [58, -42]], hw * 0.7, 0.3, 1);
  taper(ctx, [[wx - 8, wy + 5], [-56, -128], [-72, -84], [-74, -44]], hw * 0.7, 0.3, 1);
  taper(ctx, [[wx + 1, wy + 6], [10, -110], [12, -70]], hw * 0.6, 0.3, 0.8);
  // 发箍从后面看只露出右上那一段
  drawHeadband(ctx, [{ x: -8, y: -170.5 }, { x: 24, y: -167.5 }, { x: 52, y: -154 }, { x: 73, y: -131 }, { x: 84, y: -104 }], { h: 12.5, k: 6, cx: 0 });
  // 鲸鳍和呆毛用正面描出来的那几块，镜像过来
  ctx.save(); ctx.translate(-18, 2); ctx.scale(-1, 1); g13(ctx, 'finF'); ctx.restore();
  ctx.save(); ctx.translate(14, 0); ctx.scale(-1, 1); g13(ctx, 'finN'); ctx.restore();
  ctx.save(); ctx.translate(-4, -167); ctx.rotate(-(o.ahoge || 0) * 0.55); ctx.scale(-1, 1); ctx.translate(-AHOGE_ROOT.x, -AHOGE_ROOT.y); g13(ctx, 'ahoge'); ctx.restore();
}
