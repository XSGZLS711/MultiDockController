'use strict';
// 啾啾的头。正面用的是四分之三侧脸（按朝画面右来画，朝左时整体镜像），另有一个斜背面。
// 形状的坐标直接取自设计稿 G11-head34 上的像素位置，R() 把它换算成头的局部单位
// （原点 = 脖子根，y 向上为负，头发外轮廓大约 x ±88、y -170..0）。
const R = (px, py, sharp) => [(px - 485) / 3.55, -4 - (770 - py) / 3.15, sharp ? 1 : 0];
const RP = (px, py) => { const p = R(px, py); return { x: p[0], y: p[1] }; };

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
const rl = list => list.map(p => R(p[0], p[1], p[2]));
// 让一圈点都按同一个方向绕（几块形状放进同一条路径里一起填色时，方向相反的重叠处会被挖空）
function cw(pts) {
  let a = 0;
  for (let i = 0; i < pts.length; i++) { const p = pts[i], q = pts[(i + 1) % pts.length]; a += p[0] * q[1] - q[0] * p[1]; }
  return a < 0 ? pts.slice().reverse() : pts;
}

// ---------------- 头发的几块形状 ----------------
// 后脑勺的外轮廓（画在身体后面，和长发一起描边）
function capPts() {
  return rl([[335, 730], [262, 708], [222, 678], [203, 638], [194, 598], [172, 548], [165, 500], [178, 450], [212, 405], [262, 350],
    [330, 292], [420, 256], [520, 243], [620, 255], [700, 293], [752, 345], [785, 410], [797, 478], [794, 545], [784, 610], [768, 690],
    [700, 762], [520, 772], [400, 756]]);
}
// 脸
function facePts() {
  return rl([[445, 400], [402, 480], [392, 600], [401, 690], [423, 743], [500, 767], [590, 777], [668, 769], [710, 745], [729, 694],
    [727, 640], [721, 565], [724, 480], [700, 410], [580, 385]]);
}
// 远侧的鬓发：挂在脸后面
function farLockPts(sw) {
  const P = (x, y, s) => { const p = R(x, y, s), w = clamp((y - 600) / 206, 0, 1); p[0] += sw * w * w; return p; };
  return [P(735, 520), P(790, 520), P(792, 570), P(782, 640), P(765, 712), P(738, 768), P(677, 806, 1), P(703, 766), P(722, 720), P(727, 660), P(718, 580)];
}
// 头顶 + 刘海 + 近侧耳朵上方那团头发：一整块
function hairMainPts() {
  return cw(rl([
    [205, 589, 1], [181, 562], [166, 510], [176, 452], [212, 405], [262, 350], [330, 292], [420, 256], [520, 243], [620, 255],
    [700, 293], [752, 345], [785, 410], [797, 478], [795, 540],
    [779, 586, 1], [768, 566, 1], [751, 603], [705, 637, 1],            // 远侧脸边的小发梢
    [717, 605], [721, 565], [715, 515], [690, 468], [668, 437, 1],       // 发谷
    [652, 490], [628, 533], [601, 557, 1],                              // 中间的大发梢（落在两眼之间）
    [587, 541], [578, 530, 1], [565, 543, 1],                            // 旁边分出来的小发梢
    [541, 506], [511, 466], [487, 427, 1],                              // 发谷
    [470, 456], [441, 500], [411, 534], [393, 552, 1],                  // 近侧刘海发梢
    [380, 562], [340, 582], [302, 593], [255, 600],
  ]));
}
// 近侧的长鬓发（盖住耳朵前半边，垂到下巴下面）和它里面的一小撮
function nearLockPts(sw) {
  const P = (x, y, s) => { const p = R(x, y, s), w = clamp((y - 600) / 221, 0, 1); p[0] += sw * w * w; return p; };
  return cw([P(340, 470), P(310, 530), P(302, 590), P(304, 640), P(312, 690), P(331, 736), P(378, 783), P(442, 822, 1),
    P(431, 790), P(418, 742), P(412, 689, 1), P(446, 681, 1), P(419, 640), P(401, 592), P(394, 552), P(430, 500), P(400, 450)]);
}

// ---------------- 五官 ----------------
// 眼睛。局部坐标按「近侧眼」来写：外眼角在 -x。wf = 横向压窄（远侧眼）；dir = -1 时左右镜像。
function drawEye(ctx, cx, cy, o) {
  const wf = o.wf || 1, dir = o.dir || 1, lid = o.closed || 0;
  const fx = lerp(wf, 1, 0.45);                    // 睫毛小翘不跟着压那么窄
  const M = (x, y, s) => [x * wf * dir, y, s ? 1 : 0];
  ctx.save(); ctx.translate(cx, cy);
  ctx.lineCap = 'round'; ctx.lineJoin = 'round';
  if (o.mode === 'happy' || lid > 0.8) {
    // 闭眼 / 笑眼：一道粗弧
    const up = o.mode === 'happy' ? -1 : 1, y0 = up > 0 ? 6 : 0;
    ctx.beginPath();
    ctx.moveTo(-23 * wf * dir, y0 - up * 1); ctx.quadraticCurveTo(0, y0 + up * 15, 22 * wf * dir, y0 - up * 3);
    ctx.quadraticCurveTo(0, y0 + up * 8.5, -23 * wf * dir, y0 - up * 1); ctx.closePath();
    ctx.fillStyle = C.ink; ctx.fill(); ctx.lineWidth = 2; ctx.strokeStyle = C.ink; ctx.stroke();
    ctx.beginPath(); ctx.moveTo(-22 * wf * dir, y0 - up * 1); ctx.lineTo(-22 * wf * dir - 6.5 * fx * dir, y0 - up * 1 + (up > 0 ? 2.5 : -4)); ctx.lineWidth = 2.4; ctx.stroke();
    ctx.restore(); return;
  }
  if (lid > 0) { ctx.translate(0, 9 * lid); ctx.scale(1, 1 - 0.5 * lid); }
  if (o.mode === 'wide') ctx.scale(1.05, 1.07);
  // 眼白
  const white = [M(-20, -3), M(-18, -14), M(-7, -21), M(8, -21), M(19, -14.5), M(22, -2), M(19.5, 12), M(9, 21), M(-5, 21), M(-15.5, 13)];
  ctx.beginPath(); spline(ctx, white, true); ctx.fillStyle = '#ffffff'; ctx.fill();
  ctx.save(); ctx.clip();
  // 上眼睑在眼白上的淡影
  ctx.beginPath(); ctx.ellipse(0, -21, 27 * wf, 10.5, 0, 0, Math.PI * 2); ctx.fillStyle = 'rgba(126,136,196,0.42)'; ctx.fill();
  // 虹膜
  const ix = (o.irisX || 0) + (o.gaze ? o.gaze.x : 0), iy = 1.5 + (o.gaze ? o.gaze.y : 0);
  const irx = 13.4 * wf, iry = 19.6;
  const g = ctx.createLinearGradient(0, iy - iry, 0, iy + iry);
  g.addColorStop(0, '#06257c'); g.addColorStop(0.38, '#0a4fc0'); g.addColorStop(0.7, '#2591f2'); g.addColorStop(1, '#7adfff');
  ctx.beginPath(); ctx.ellipse(ix, iy, irx, iry, 0, 0, Math.PI * 2); ctx.fillStyle = g; ctx.fill();
  ctx.save(); ctx.clip();
  // 虹膜上半的暗部
  ctx.beginPath(); ctx.ellipse(ix, iy - iry * 1.02, irx * 1.5, iry * 0.72, 0, 0, Math.PI * 2); ctx.fillStyle = 'rgba(3,12,70,0.5)'; ctx.fill();
  // 瞳孔
  ctx.beginPath(); ctx.ellipse(ix - 0.4 * wf, iy + 1.5, irx * 0.4, iry * 0.5, 0, 0, Math.PI * 2); ctx.fillStyle = '#041c62'; ctx.fill();
  // 下缘的亮弧
  ctx.beginPath(); ctx.ellipse(ix, iy + iry * 0.66, irx * 0.66, iry * 0.25, 0, 0, Math.PI * 2); ctx.fillStyle = 'rgba(150,238,255,0.92)'; ctx.fill();
  ctx.restore();
  ctx.beginPath(); ctx.ellipse(ix, iy, irx, iry, 0, 0, Math.PI * 2); ctx.lineWidth = 1.9; ctx.strokeStyle = '#0a1040'; ctx.stroke();
  // 高光
  ctx.fillStyle = '#ffffff';
  ctx.beginPath(); ctx.ellipse(ix + 3.4 * wf, iy - 13.5, 4.9 * lerp(wf, 1, 0.5), 4.9, 0, 0, Math.PI * 2); ctx.fill();
  ctx.beginPath(); ctx.ellipse(ix - 4.6 * wf, iy + 7.5, 1.9 * lerp(wf, 1, 0.5), 1.9, 0, 0, Math.PI * 2); ctx.fill();
  ctx.restore();
  // 下眼线（只在外侧下方有一小段）
  ctx.beginPath(); spline(ctx, [M(-16.5, 11.5), M(-12, 17), M(-4.5, 21.3), M(4, 21.8)], false);
  ctx.lineWidth = 1.35; ctx.strokeStyle = C.ink; ctx.stroke();
  // 上睫毛：两头收尖的粗弧
  ctx.beginPath();
  spline(ctx, [M(-24, -6, 1), M(-21.5, -17), M(-9, -24.6), M(8, -24.6), M(19.5, -18.5), M(24.5, -8.5, 1),
    M(19.5, -13.6), M(9, -19.4), M(-7, -19.4), M(-17, -14.4), M(-20.6, -2.6, 1)], true);
  ctx.fillStyle = C.ink; ctx.fill(); ctx.lineWidth = 1.1; ctx.strokeStyle = C.ink; ctx.stroke();
  // 外眼角的两根小翘
  const F = (x, y) => [(-21 * wf + (x + 21) * fx) * dir, y];
  for (const tri of [[F(-21.5, -14), F(-30, -18.5), F(-22.5, -8.5)], [F(-22.6, -7), F(-29.6, -6), F(-20.4, -1.4)]]) {
    ctx.beginPath(); ctx.moveTo(tri[0][0], tri[0][1]); ctx.quadraticCurveTo(tri[1][0] * 0.55 + tri[0][0] * 0.45, tri[1][1], tri[1][0], tri[1][1]);
    ctx.quadraticCurveTo(tri[1][0] * 0.5 + tri[2][0] * 0.5, tri[2][1] * 0.75 + tri[1][1] * 0.25, tri[2][0], tri[2][1]); ctx.closePath();
    ctx.fillStyle = C.ink; ctx.fill();
  }
  ctx.restore();
}

function drawMouth(ctx, x, y, mode) {
  ctx.save(); ctx.translate(x, y);
  ctx.lineCap = 'round'; ctx.lineJoin = 'round';
  if (mode === 'open') {
    const mp = () => { ctx.beginPath(); ctx.moveTo(-9, -3.2); ctx.quadraticCurveTo(0, -0.6, 9, -3.2); ctx.bezierCurveTo(8.6, 7.5, 4.5, 11, 0, 11); ctx.bezierCurveTo(-4.5, 11, -8.6, 7.5, -9, -3.2); ctx.closePath(); };
    mp(); ctx.fillStyle = '#a23a55'; ctx.fill();
    ctx.save(); ctx.clip(); ctx.beginPath(); ctx.ellipse(0.5, 11, 6, 4.6, 0, 0, Math.PI * 2); ctx.fillStyle = '#ff8f9f'; ctx.fill(); ctx.restore();
    mp(); ctx.lineWidth = 2; ctx.strokeStyle = C.ink; ctx.stroke();
  } else if (mode === 'o') {
    ctx.beginPath(); ctx.ellipse(0, 2, 3.8, 4.8, 0, 0, Math.PI * 2); ctx.fillStyle = '#a23a55'; ctx.fill(); ctx.lineWidth = 2; ctx.strokeStyle = C.ink; ctx.stroke();
  } else {
    // 微笑：两头略翘的小弧
    ctx.beginPath(); ctx.moveTo(-9.4, -2.6); ctx.bezierCurveTo(-6.5, 4.6, 6.5, 4.6, 9.4, -2.6);
    ctx.lineWidth = 2.5; ctx.strokeStyle = C.ink; ctx.stroke();
  }
  ctx.restore();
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

// 鲸鳍头饰。局部：原点在鳍根，x 向外，y 向下
function drawFin(ctx) {
  const pts = [[-3, -9], [9, -12], [21, -8.5], [31, -5.5], [38.5, -7.5], [43.6, -8.2], [45.6, -3.2], [41.5, 8], [30, 16.6], [15, 19.6], [3, 15.6], [-5, 4]];
  const g = ctx.createLinearGradient(0, -10, 8, 20);
  g.addColorStop(0, '#2a6bd2'); g.addColorStop(0.55, '#1553b4'); g.addColorStop(1, '#0f3f96');
  shape(ctx, pts, g);
  ctx.save(); ctx.beginPath(); spline(ctx, pts, true); ctx.clip();
  // 白色波浪纹
  line(ctx, [[47, -3], [41, 2.2], [34.5, 6.2], [28, 5.6], [22, 9.2], [15.5, 8.4], [9, 11.2], [2.5, 8.6], [-6, 10]], 4.2, '#ffffff');
  // 上缘一点反光
  line(ctx, [[4, -6], [12, -8], [21, -5]], 1.6, 'rgba(160,205,255,0.7)');
  ctx.restore();
}

// 呆毛：一弯粗月牙。原点在发根，ang 是摆动角
function drawAhoge(ctx, ang, k = 1) {
  if (k <= 0.02) return;
  ctx.save(); ctx.rotate(ang); ctx.scale(k, k);
  const cl = [[0.8, 1.5], [-5.9, -8.6], [-8.7, -18.7], [-8.5, -29.8], [-4.2, -40], [4.2, -47.9], [16.9, -50.5], [27.3, -46.7], [33.6, -39.2], [36.6, -31], [37.2, -26.5]].map(p => ({ x: p[0], y: p[1] }));
  // 两头收尖的粗月牙：发根一个尖，往上很快变粗，到发梢再收尖
  const WT = [[0, 0.3], [0.1, 5.6], [0.21, 7.5], [0.38, 8.3], [0.52, 7.7], [0.66, 6.4], [0.8, 4.3], [0.91, 2], [1, 0.05]];
  const wf = s => { for (let i = 1; i < WT.length; i++) if (s <= WT[i][0]) { const u = (s - WT[i - 1][0]) / (WT[i][0] - WT[i - 1][0]); return lerp(WT[i - 1][1], WT[i][1], smooth(u)); } return 0.25; };
  ctx.beginPath(); ribbonPath(ctx, cl, wf, 48);
  ctx.fillStyle = C.hair; ctx.fill(); ctx.lineWidth = LW; ctx.lineJoin = 'round'; ctx.lineCap = 'round'; ctx.strokeStyle = C.ink; ctx.stroke();
  taper(ctx, [[-1.5, -10], [-3.6, -24], [-0.5, -35.5], [8.5, -42.6], [18, -44.5]], 0.9, 0.5, 0.3, 'rgba(18,26,80,0.55)');
  ctx.restore();
}

// ---------------- 正面（四分之三侧脸）----------------
// o: {eyes, mouth, blink, ahoge, ahogeK, worn（眼睛已在头盔里）, bare（头饰收起）, swN, swF}；调用前 ctx 已经在头的局部坐标里（朝左时已镜像）
function drawHeadFront(ctx, o) {
  const swN = o.swN || 0, swF = o.swF || 0;
  ctx.lineJoin = 'round'; ctx.lineCap = 'round';
  // 后发里侧的几根发丝（耳朵后面）
  taper(ctx, rl([[212, 600], [220, 648], [256, 698]]), 0.8, 1, 0.2, 'rgba(14,18,56,0.75)');
  taper(ctx, rl([[243, 603], [247, 640], [262, 668]]), 0.7, 1, 0.2, 'rgba(14,18,56,0.6)');
  // 远侧鬓发（在脸后面）
  const fl = farLockPts(swF);
  shape(ctx, fl, C.hair);
  taper(ctx, [R(757, 640), R(748, 700), R(722, 762)].map(p => [p[0] + swF * 0.5, p[1]]), 0.7, 1, 0.2, 'rgba(14,18,56,0.6)');
  // 耳朵
  shape(ctx, rl([[306, 586], [270, 590], [250, 622], [254, 664], [278, 690], [312, 693], [330, 660], [330, 610]]), C.skin);
  shape(ctx, rl([[300, 608], [280, 612], [270, 634], [276, 660], [296, 672], [310, 650], [310, 624]]), '#f2b3a6', 0);
  line(ctx, rl([[300, 606], [279, 612], [269, 635], [276, 661]]), 1.5, '#c9796f');
  // 脸
  const fp = facePts();
  shape(ctx, fp, C.skin);
  ctx.save(); ctx.beginPath(); spline(ctx, fp, true); ctx.clip();
  // 腮红
  for (const [bx, by, br] of [[476, 704, 16.5], [704, 674, 13]]) {
    const c = RP(bx, by), g = ctx.createRadialGradient(c.x, c.y, 0, c.x, c.y, br);
    g.addColorStop(0, 'rgba(255,128,128,0.5)'); g.addColorStop(0.55, 'rgba(255,132,132,0.26)'); g.addColorStop(1, 'rgba(255,140,140,0)');
    ctx.save(); ctx.translate(c.x, c.y); ctx.scale(1, 0.72); ctx.translate(-c.x, -c.y);
    ctx.beginPath(); ctx.arc(c.x, c.y, br, 0, Math.PI * 2); ctx.fillStyle = g; ctx.fill(); ctx.restore();
  }
  // 头发投在脸上的影子
  ctx.save(); ctx.translate(1.5, 6.5);
  ctx.beginPath(); spline(ctx, hairMainPts(), true); spline(ctx, nearLockPts(swN), true);
  ctx.fillStyle = 'rgba(212,128,124,0.3)'; ctx.fill(); ctx.restore();
  ctx.restore();
  // 眼睛、嘴
  const eN = RP(501, 592), eF = RP(681, 592), mo = RP(607, 712);
  if (!o.worn) {
    const gz = { x: o.gazeX || 0, y: o.gazeY || 0 };
    drawEye(ctx, eN.x, eN.y, { wf: 1, dir: 1, irisX: 5.6, closed: o.blink || 0, mode: o.eyes || 'open', gaze: gz });
    drawEye(ctx, eF.x, eF.y, { wf: 0.5, dir: -1, irisX: 0.6, closed: o.blink || 0, mode: o.eyes || 'open', gaze: { x: gz.x * 0.5, y: gz.y } });
  }
  drawMouth(ctx, mo.x, mo.y, o.mouth || 'smile');
  // 前面的头发：头顶 + 刘海 + 近侧长鬓发，一起描边
  const hm = hairMainPts(), nl = nearLockPts(swN);
  ctx.beginPath(); spline(ctx, hm, true); spline(ctx, nl, true);
  ctx.lineWidth = LW * 2; ctx.strokeStyle = C.ink; ctx.stroke();
  ctx.beginPath(); spline(ctx, hm, true); spline(ctx, nl, true); ctx.fillStyle = C.hair; ctx.fill();
  ctx.save(); ctx.beginPath(); spline(ctx, hm, true); spline(ctx, nl, true); ctx.clip();
  // 发束底下压着的暗部
  const sh = 'rgba(20,32,92,0.34)';
  shape(ctx, rl([[577, 530], [569, 488], [547, 440], [529, 368], [531, 292], [548, 380], [572, 430], [606, 457], [598, 500], [590, 528]]), sh, 0);
  // 头顶一圈柔和的反光
  const hl = 'rgba(96,140,226,0.36)';
  shape(ctx, rl([[300, 392], [350, 352], [420, 330], [455, 326], [440, 344, 1], [420, 338], [392, 356, 1], [370, 352], [345, 378, 1], [326, 380]]), hl, 0);
  shape(ctx, rl([[548, 318], [600, 316], [650, 330], [700, 356], [742, 396], [722, 388, 1], [704, 372], [684, 372, 1], [662, 352], [636, 350, 1], [612, 334], [584, 336, 1], [566, 324]]), hl, 0);
  ctx.restore();
  // 发丝的墨线（和设计稿上一样，从发旋散开）
  const hw = LW * 0.5;
  taper(ctx, rl([[302, 592], [305, 540], [320, 466], [362, 372], [435, 311], [506, 283]]), hw, 1, 0.15);       // 长鬓发的外缘
  taper(ctx, rl([[393, 552], [396, 490], [412, 420], [452, 342], [513, 287]]), hw, 1, 0.15);                  // 近侧刘海的外缘
  taper(ctx, rl([[487, 427], [491, 388], [503, 330], [523, 285]]), hw, 1, 0.15);
  taper(ctx, rl([[578, 530], [570, 488], [547, 440], [528, 366], [531, 291]]), hw, 1, 0.15);
  taper(ctx, rl([[606, 457], [583, 437], [560, 408], [542, 370]]), hw * 0.9, 1, 0.15);                       // 大发梢里叠着的一小片
  taper(ctx, rl([[606, 457], [588, 452], [566, 438], [552, 420]]), hw * 0.8, 1, 0.15);
  taper(ctx, rl([[668, 437], [656, 390], [632, 322], [586, 283]]), hw, 1, 0.15);
  taper(ctx, rl([[738, 548], [736, 490], [720, 420], [682, 342], [633, 293]]), hw * 0.9, 0.9, 0.15);
  taper(ctx, rl([[713, 505], [702, 452], [678, 404]]), hw * 0.7, 0.9, 0.15);
  taper(ctx, rl([[217, 583], [232, 530], [276, 470]]), hw * 0.8, 1, 0.15);
  taper(ctx, rl([[207, 587], [200, 532], [222, 474], [248, 440]]), hw * 0.7, 1, 0.15);
  taper(ctx, [R(352, 640), R(366, 706), R(404, 772)].map(p => [p[0] + swN * 0.45, p[1]]), hw * 0.75, 0.2, 0.9);
  // 眉毛（画在刘海上面，细细的一道）
  if (!o.worn) {
    const lift = o.eyes === 'wide' ? -3 : o.eyes === 'happy' ? -1.5 : 0;
    ctx.save(); ctx.translate(0, lift);
    taper(ctx, rl([[456, 493], [488, 480], [520, 479], [543, 486]]), 1.25, 0.5, 0.75);
    taper(ctx, rl([[662, 486], [680, 480], [699, 485]]), 1.2, 0.6, 0.7);
    ctx.restore();
  }
  // 发箍、鲸鳍、呆毛（头盔一罩过来就收起来）
  if (o.worn || o.bare) return;
  const fN = RP(300, 388), fF = RP(741, 361);
  ctx.save(); ctx.translate(fF.x, fF.y); ctx.rotate(-0.2); ctx.scale(0.66, 0.84); drawFin(ctx); ctx.restore();
  drawHeadband(ctx, rl([[306, 384], [333, 340], [368, 302], [440, 253], [510, 239], [582, 246], [632, 263], [682, 293], [716, 327], [729, 345]]).map(p => ({ x: p[0], y: p[1] })), { h: 22, k: 9, cx: 6, near: 1.08, far: 0.84 });
  ctx.save(); ctx.translate(fN.x, fN.y); ctx.scale(-1, 1); ctx.rotate(-0.04); drawFin(ctx); ctx.restore();
  const ar = RP(507, 240);
  ctx.save(); ctx.translate(ar.x, ar.y); drawAhoge(ctx, o.ahoge || 0, o.ahogeK == null ? 1 : o.ahogeK); ctx.restore();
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
  ctx.save(); ctx.translate(-76, -110); ctx.scale(-0.5, 0.8); ctx.rotate(-0.1); drawFin(ctx); ctx.restore();
  ctx.save(); ctx.translate(80, -110); ctx.rotate(-0.12); ctx.scale(0.92, 0.95); drawFin(ctx); ctx.restore();
  ctx.save(); ctx.translate(-4, -167); ctx.scale(-1, 1); drawAhoge(ctx, -(o.ahoge || 0), 1); ctx.restore();
}
