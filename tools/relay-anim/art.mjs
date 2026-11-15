// 信号中转站（信标塔，霓虹炭黑）的全部部件，用代码画成 SVG。
// 坐标：建筑占 2×3 格，1 格 = 100；x 0..200，y 0..300，地面 y = 300，中线 x = 100。
// 每个部件（symbol）有若干帧，游戏里靠「部件 + 仿射变换 + 透明度 + 换帧」动起来，和原版建筑动画一个做法。

export const INK = '#08080a';
const r2 = (n) => Math.round(n * 100) / 100;

export const DEFS = `
<filter id="wob" filterUnits="userSpaceOnUse" x="-150" y="-200" width="500" height="700"><feTurbulence type="fractalNoise" baseFrequency="0.03" numOctaves="2" seed="4" result="n"/><feDisplacementMap in="SourceGraphic" in2="n" scale="2.6" xChannelSelector="R" yChannelSelector="G"/></filter>
<filter id="g2" filterUnits="userSpaceOnUse" x="-150" y="-200" width="500" height="700"><feGaussianBlur stdDeviation="2"/></filter>
<filter id="g4" filterUnits="userSpaceOnUse" x="-150" y="-200" width="500" height="700"><feGaussianBlur stdDeviation="4"/></filter>
<filter id="g8" filterUnits="userSpaceOnUse" x="-150" y="-200" width="500" height="700"><feGaussianBlur stdDeviation="8"/></filter>
<linearGradient id="bodyG" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#404248"/><stop offset="1" stop-color="#222226"/></linearGradient>
<linearGradient id="plateG" x1="0" y1="0" x2="1" y2="1"><stop offset="0" stop-color="#585b63"/><stop offset="1" stop-color="#303136"/></linearGradient>
<linearGradient id="mastG" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="#4a4c54"/><stop offset=".55" stop-color="#383a40"/><stop offset="1" stop-color="#2c2d32"/></linearGradient>
<linearGradient id="stripG" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#a6eaff"/><stop offset="1" stop-color="#2aa9f2"/></linearGradient>
<radialGradient id="orbOff" cx=".38" cy=".32" r=".75"><stop offset="0" stop-color="#7d6c84"/><stop offset=".5" stop-color="#43344a"/><stop offset="1" stop-color="#231a28"/></radialGradient>
<radialGradient id="orbMag" cx=".4" cy=".36" r=".75"><stop offset="0" stop-color="#ffffff"/><stop offset=".4" stop-color="#fbc4fd"/><stop offset=".85" stop-color="#ea5cee"/><stop offset="1" stop-color="#c537cc"/></radialGradient>
<radialGradient id="orbRed" cx=".4" cy=".36" r=".75"><stop offset="0" stop-color="#ffffff"/><stop offset=".4" stop-color="#ffc4b0"/><stop offset=".85" stop-color="#f4553a"/><stop offset="1" stop-color="#c22c18"/></radialGradient>
<radialGradient id="haloMag"><stop offset="0" stop-color="#f47af6" stop-opacity=".95"/><stop offset=".38" stop-color="#e44ae6" stop-opacity=".5"/><stop offset="1" stop-color="#e44ae6" stop-opacity="0"/></radialGradient>
<radialGradient id="haloRed"><stop offset="0" stop-color="#ff7a5c" stop-opacity=".85"/><stop offset=".35" stop-color="#f4553a" stop-opacity=".42"/><stop offset="1" stop-color="#f4553a" stop-opacity="0"/></radialGradient>
<radialGradient id="poolMag"><stop offset="0" stop-color="#e44ae6" stop-opacity=".0"/><stop offset=".62" stop-color="#e44ae6" stop-opacity=".0"/><stop offset=".86" stop-color="#e44ae6" stop-opacity=".34"/><stop offset="1" stop-color="#e44ae6" stop-opacity="0"/></radialGradient>
`;

function P(d, o = {}) {
  const { fill = 'none', stroke = 'none', sw = 0, op = 1, extra = '' } = o;
  return `<path d="${d}" fill="${fill}" stroke="${stroke}" stroke-width="${sw}" stroke-linejoin="round" stroke-linecap="round"${op !== 1 ? ` opacity="${op}"` : ''} ${extra}/>`;
}
// 原版那种不均匀的粗墨线：一条主线，再叠一条往右下偏一点的细一些的线
const ink = (d, w = 3.4) => P(d, { stroke: INK, sw: w }) + P(d, { stroke: INK, sw: w * 0.72, extra: 'transform="translate(0.8,1.1)"' });
const thin = (d, w = 1.2, c = INK, op = 0.8) => P(d, { stroke: c, sw: w, op });
const dot = (x, y, r = 1.5, c = INK) => `<circle cx="${r2(x)}" cy="${r2(y)}" r="${r}" fill="${c}"/>`;
const ell = (cx, cy, rx, ry) => `M${cx - rx} ${cy} A${rx} ${ry} 0 1 0 ${cx + rx} ${cy} A${rx} ${ry} 0 1 0 ${cx - rx} ${cy} Z`;

// ───────── 底座 ─────────
export const PLATE = { cx: 100, cy: 262, rx: 64, ry: 14 };
function cables() {
  const c = (d, col) => P(d, { stroke: INK, sw: 6.4 }) + P(d, { stroke: col, sw: 3.2 }) + P(d, { stroke: '#fff', sw: 0.9, op: 0.28, extra: 'transform="translate(-0.7,-0.8)"' });
  return c('M44 280 C28 275 17 280 14 291 C13 296 12.5 300 12.5 303', '#c2241f') + c('M44 287 C35 285 27 289 25 296 C24.4 299 24 301 24 303', '#2c6fe6');
}
function base() {
  const { cx, cy, rx, ry } = PLATE; const o = [];
  const body = `M${cx - rx} ${cy} L${cx - rx + 5} 290 Q${cx - rx + 6} 295 ${cx - rx + 16} 296.5 Q${cx} 303 ${cx + rx - 16} 296.5 Q${cx + rx - 6} 295 ${cx + rx - 5} 290 L${cx + rx} ${cy} Z`;
  o.push(P(body, { fill: 'url(#bodyG)' }));
  // 右侧暗部（硬边）
  o.push(`<clipPath id="cBase"><path d="${body}"/></clipPath><g clip-path="url(#cBase)"><path d="M128 258 Q132 284 124 304 L170 304 L170 258 Z" fill="#000" opacity=".28"/><path d="M30 286 Q100 300 170 286 L170 304 L30 304 Z" fill="#000" opacity=".22"/></g>`);
  // 裙边的缝
  o.push(thin(`M${cx - rx + 4.5} 284 Q${cx} 298 ${cx + rx - 4.5} 284`, 1.5, INK, 0.85));
  // 插线口
  o.push(P('M40 276 L47 277.5 L47 291 L41.5 289.5 Z', { fill: '#1b1b1f', stroke: INK, sw: 1.8 }));
  // 信号格的小窗
  o.push(`<g transform="rotate(4.5 70 284)">${P('M49 268 L92 268 L92 291.5 L49 291.5 Z', { fill: '#0c1216', stroke: INK, sw: 2 })}${thin('M51 270 L90 270', 1, '#3a4a55', 0.8)}</g>`);
  // 散热槽
  o.push(`<g transform="rotate(-4.5 131 284)">${P('M113 272 L150 272 L150 289 L113 289 Z', { fill: '#2b2c31', stroke: INK, sw: 1.8 })}${[276.2, 280.5, 284.8].map((y) => thin(`M117 ${y} L146 ${y}`, 1.7, INK, 0.9)).join('')}</g>`);
  o.push(thin('M100 280 L100.6 297', 1.4, INK, 0.7));
  // 没亮的灯条（底座上沿一圈）
  o.push(P(`M${cx - rx + 2} ${cy + 5.5} A${rx - 1.5} ${ry} 0 0 0 ${cx + rx - 2} ${cy + 5.5}`, { stroke: '#50325a', sw: 2.3, extra: 'stroke-dasharray="9 6.5"' }));
  o.push(thin(`M${cx - rx + 2.5} ${cy + 4} L${cx - rx + 7} 289`, 1.3, '#6a6d75', 0.9));
  o.push(ink(body, 3.6));
  // 台面
  const top = ell(cx, cy, rx, ry);
  o.push(P(top, { fill: 'url(#plateG)' }));
  o.push(P(ell(cx, cy + 0.5, 52, 10.6), { stroke: INK, sw: 1.3, op: 0.55 }));
  o.push(P(`M${cx - 50} ${cy - 5} A56 11 0 0 1 ${cx + 6} ${cy - 12.4}`, { stroke: '#8a8d96', sw: 1.3, op: 0.8 }));
  o.push(P(`M${cx + 30} ${cy + 9} A52 10.6 0 0 0 ${cx + 51} ${cy + 2}`, { stroke: '#000', sw: 3, op: 0.25 }));
  for (const a of [200, 250, 290, 340, 20, 160]) { const t = a * Math.PI / 180; o.push(dot(cx + 58 * Math.cos(t), cy + 12.3 * Math.sin(t), 1.25)); }
  o.push(ink(top, 3.3));
  return o.join('');
}
function rimLit() {
  const { cx, cy, rx, ry } = PLATE; const d = `M${cx - rx + 2} ${cy + 5.5} A${rx - 1.5} ${ry} 0 0 0 ${cx + rx - 2} ${cy + 5.5}`;
  return P(d, { stroke: '#e44ae6', sw: 6, op: 0.75, extra: 'filter="url(#g4)" stroke-dasharray="9 6.5"' }) + P(d, { stroke: '#e44ae6', sw: 2.6, extra: 'stroke-dasharray="9 6.5"' })
    + P(d, { stroke: '#fbd0fd', sw: 1, op: 0.9, extra: 'stroke-dasharray="9 6.5"' })
    + `<ellipse cx="${cx}" cy="${cy}" rx="${rx - 3}" ry="${ry - 1.5}" fill="url(#poolMag)"/>`;
}
const BAR = [[53.5, 8], [65.5, 12.5], [77.5, 17]];
function bars(n, red = false) {
  const o = ['<g transform="rotate(4.5 70 284)">'];
  BAR.forEach(([x, h], i) => {
    const d = `M${x} 289 L${x + 0.6} ${289 - h} L${x + 9.6} ${289 - h - 0.6} L${x + 9.4} 289 Z`;
    const on = red || i < n; const col = red ? '#ff5a3c' : '#4fc6ff';
    if (on) o.push(P(d, { fill: col, op: 0.85, extra: 'filter="url(#g2)"' }));
    o.push(P(d, { fill: on ? col : '#16303b', stroke: INK, sw: 1.5 }));
    if (on) o.push(thin(`M${x + 2} ${289 - h + 1.8} L${x + 1.8} 287.2`, 1.1, '#fff', 0.6));
  });
  o.push('</g>');
  return o.join('');
}

// ───────── 塔身 ─────────
// 正面：左下(75,262) 右下(117,266) 右上(108.5,81.5) 左上(90,80)；侧面在右边一窄条
const FL = (y) => 75 + (262 - y) * (15 / 182), FR = (y) => 117 - (266 - y) * (8.5 / 184.5);
const SK = 0.09;   // 正面横线往右下斜
export const SEG_Y0 = 252, SEG_Y1 = 92, NSEG = 6;
function stripX(y) { const l = FL(y), r = FR(y), c = (l + r) / 2, hw = (r - l) * 0.165; return [c - hw, c + hw]; }
function quad(ya, yb, inset = 0) {   // ya 下边 yb 上边
  const [a0, a1] = stripX(ya), [b0, b1] = stripX(yb);
  const k = (x, c) => (x - c) * SK;
  const ca = (a0 + a1) / 2, cb = (b0 + b1) / 2;
  return `M${r2(a0 + inset)} ${r2(ya + k(a0, ca))} L${r2(b0 + inset)} ${r2(yb + k(b0, cb))} L${r2(b1 - inset)} ${r2(yb + k(b1, cb))} L${r2(a1 - inset)} ${r2(ya + k(a1, ca))} Z`;
}
const segY = (i) => SEG_Y0 - i * (SEG_Y0 - SEG_Y1) / NSEG;
function mast() {
  const o = [];
  // 底部法兰
  const flF = 'M70 257.5 L119 262 L119 271 L70 266.5 Z', flS = 'M119 262 L132 256.5 L132 265 L119 271 Z';
  const front = 'M75 262 L90 80 L108.5 81.5 L117 266 Z', side = 'M117 266 L108.5 81.5 L112.5 79.8 L128 261 Z';
  const capF = 'M90 80 L95.5 63 L104.6 63.6 L108.5 81.5 Z', capS = 'M108.5 81.5 L104.6 63.6 L106.6 62.8 L112.5 79.8 Z';
  o.push(P(front, { fill: 'url(#mastG)' })); o.push(P(side, { fill: '#1d1d21' }));
  o.push(P(capF, { fill: '#565962' })); o.push(P(capS, { fill: '#26272b' }));
  // 正面的硬边暗部
  o.push(`<clipPath id="cMast"><path d="${front}"/></clipPath><g clip-path="url(#cMast)"><path d="M104 70 L112 70 L120 270 L109 270 Z" fill="#000" opacity=".22"/><path d="M70 236 L120 240 L120 270 L70 270 Z" fill="#000" opacity=".2"/></g>`);
  // 板缝
  for (const y of [140, 204]) { o.push(thin(`M${r2(FL(y))} ${y} L${r2(FR(y + 3.6))} ${y + 3.6} L${r2(FR(y + 3.6) + 4 + (266 - y) * 0.03)} ${y + 1.4}`, 1.5, INK, 0.85)); o.push(thin(`M${r2(FL(y) + 1.5)} ${y + 2} L${r2(FR(y + 5) - 1)} ${y + 5.4}`, 1, '#70737c', 0.5)); }
  // 铆钉
  for (const y of [100, 124, 156, 180, 220, 244]) { o.push(dot(FL(y) + 4.2, y, 1.35)); o.push(dot(FR(y) - 3.6, y + 2.4, 1.35)); }
  // 左缘受光
  o.push(thin(`M${r2(FL(250) + 2.6)} 250 L${r2(FL(90) + 2.4)} 90`, 1.3, '#7b7e88', 0.9));
  o.push(thin('M93.6 78 L97.2 65.5', 1.1, '#9a9da6', 0.9));
  // 侧面排线
  for (const y of [112, 168, 228]) o.push(thin(`M${r2(FR(y) + 1.5)} ${y} L${r2(FR(y) + 4.8 + (266 - y) * 0.012)} ${y - 5}`, 1, '#000', 0.6));
  o.push(ink(front, 3.4)); o.push(P(side, { stroke: INK, sw: 3.2 })); o.push(P(capF, { stroke: INK, sw: 3 })); o.push(P(capS, { stroke: INK, sw: 2.8 }));
  // 法兰压在塔脚前面
  o.push(P(flF, { fill: '#2f3035' })); o.push(P(flS, { fill: '#19191c' }));
  o.push(thin('M71.5 259.6 L118 263.9', 1.2, '#7b7e88', 0.85));
  for (const x of [77, 94, 111]) o.push(dot(x, 262.6 + (x - 70) * 0.092, 1.5));
  o.push(dot(125.5, 263.6, 1.4));
  o.push(ink(flF, 3)); o.push(P(flS, { stroke: INK, sw: 2.8 }));
  return o.join('');
}
function strip(n) {
  const o = [];
  const ch = quad(SEG_Y0 + 2.5, SEG_Y1 - 2.5, -1.8);
  o.push(P(ch, { fill: '#071015', stroke: INK, sw: 2.2 }));
  for (let i = 0; i < NSEG; i++) {
    const d = quad(segY(i) - 1.3, segY(i + 1) + 1.3, 0.3);
    if (i < n) { o.push(P(d, { fill: '#39b9f8', op: 0.7, extra: 'filter="url(#g4)"' })); o.push(P(d, { fill: 'url(#stripG)', stroke: '#0b4763', sw: 1 })); const [x0] = stripX(segY(i) - 4); o.push(thin(`M${r2(x0 + 1.8)} ${r2(segY(i) - 4)} L${r2(stripX(segY(i + 1) + 4)[0] + 1.8)} ${r2(segY(i + 1) + 4)}`, 1, '#fff', 0.6)); }
    else { o.push(P(d, { fill: '#12313f', stroke: '#061016', sw: 1 })); const [x0] = stripX(segY(i) - 4); o.push(thin(`M${r2(x0 + 1.8)} ${r2(segY(i) - 4)} L${r2(stripX(segY(i + 1) + 5)[0] + 1.8)} ${r2(segY(i + 1) + 5)}`, 1, '#3f7186', 0.6)); }
  }
  return o.join('');
}
function segHi(i) {
  const d = quad(segY(i) - 1.3, segY(i + 1) + 1.3, 0.3);
  return P(d, { fill: '#8fe6ff', op: 0.9, extra: 'filter="url(#g4)"' }) + P(d, { fill: '#f1fdff', stroke: '#bff2ff', sw: 1.2 });
}

// ───────── 塔尖：套筒、伸缩杆、灯球 ─────────
export const ORB = { x: 100.4, y: 33.5, r: 9.6, retract: 12 };
function collar() {
  const d = 'M94.2 57 L94.4 64.2 Q100.4 67.6 106.8 64.6 L106.8 57.2 Q100.4 54.2 94.2 57 Z';
  return P(d, { fill: '#4d4f57' }) + P('M103 55.6 L106.8 57.2 L106.8 64.6 L103 66 Z', { fill: '#000', op: 0.3 }) + thin('M95.8 58.6 L95.9 63.6', 1.1, '#9a9da6', 0.9)
    + ink(d, 2.6) + P(ell(100.5, 57.2, 6.1, 2.3), { fill: '#141417', stroke: INK, sw: 1.6 });
}
function orb(kind) {
  const { x, y, r } = ORB; const o = [];
  const rod = `M${x - 1.7} ${y + 7} L${x - 1.7} ${y + 28} L${x + 1.7} ${y + 28} L${x + 1.7} ${y + 7} Z`;
  o.push(P(rod, { fill: '#8d9099', stroke: INK, sw: 2 })); o.push(thin(`M${x - 0.6} ${y + 11} L${x - 0.6} ${y + 27}`, 0.9, '#d9dbe2', 0.8));
  // 灯座
  o.push(P(`M${x - 5} ${y + 7.6} Q${x} ${y + 10.8} ${x + 5} ${y + 7.6} L${x + 3.6} ${y + 11.6} Q${x} ${y + 13.2} ${x - 3.6} ${y + 11.6} Z`, { fill: '#3a3b41', stroke: INK, sw: 1.8 }));
  const c = ell(x, y, r, r);
  o.push(P(c, { fill: `url(#${{ off: 'orbOff', mag: 'orbMag', red: 'orbRed' }[kind]})` }));
  if (kind === 'off') o.push(P(`M${x - 6.6} ${y + 3.4} A8.4 8.4 0 0 0 ${x + 6.4} ${y + 4.2}`, { stroke: '#000', sw: 2.4, op: 0.3 }));
  o.push(ink(c, 2.5));
  o.push(`<ellipse cx="${x - 3.4}" cy="${y - 3.9}" rx="2.9" ry="2" fill="#fff" opacity="${kind === 'off' ? 0.45 : 0.95}" transform="rotate(-35 ${x - 3.4} ${y - 3.9})"/>`);
  return o.join('');
}
const halo = (id) => `<circle cx="${ORB.x}" cy="${ORB.y}" r="40" fill="url(#${id})"/>`;

// ───────── 电波 ─────────
function arcPath(R, a0, a1) {
  const p = (a) => `${r2(ORB.x + R * Math.sin(a * Math.PI / 180))} ${r2(ORB.y - R * Math.cos(a * Math.PI / 180))}`;
  return `M${p(a0)} A${R} ${R} 0 0 1 ${p(a1)}`;
}
function wave() {
  const d = arcPath(22, -46, 46);
  return P(d, { stroke: '#e44ae6', sw: 7.5, op: 0.6, extra: 'filter="url(#g4)"' }) + P(d, { stroke: '#f4a2f6', sw: 3.3 }) + P(d, { stroke: '#fff', sw: 1.1, op: 0.85 });
}
function waveRed() {   // 被挡住的电波：断成几截
  const segs = [[-46, -27], [-17, 6], [17, 31], [39, 46]];
  return segs.map(([a, b]) => { const d = arcPath(22, a, b); return P(d, { stroke: '#f4553a', sw: 7.5, op: 0.55, extra: 'filter="url(#g4)"' }) + P(d, { stroke: '#ff9c84', sw: 3.3 }) + P(d, { stroke: '#fff', sw: 1.1, op: 0.8 }); }).join('');
}
function star(R, r, n = 4) {
  const pts = []; for (let i = 0; i < n * 2; i++) { const a = i * Math.PI / n - Math.PI / 2, q = i % 2 ? r : R; pts.push(`${r2(ORB.x + q * Math.cos(a))} ${r2(ORB.y + q * Math.sin(a))}`); }
  return 'M' + pts.join(' L') + ' Z';
}
// 光环照在塔身上的一抹品红
const shine = () => `<ellipse cx="98" cy="112" rx="15" ry="8" fill="#e44ae6" opacity=".8" filter="url(#g4)"/>`;
const spark = () => P(star(15, 3.2), { fill: '#f06af3', op: 0.8, extra: 'filter="url(#g4)"' }) + P(star(14, 2.6), { fill: '#fff' });
const clank = () => P(star(9, 2.2), { fill: '#ffd76a', op: 0.9, extra: 'filter="url(#g2)"' }) + P(star(8, 1.7), { fill: '#fffbe6' });

// ───────── 两个磁悬浮光环 ─────────
export const RINGS = { big: { cx: 100, cy: 112, rx: 60, ry: 13.5, n: 16, rest: 258.4 }, small: { cx: 100, cy: 177, rx: 46, ry: 10.4, n: 12, rest: 259.6 } };
export const PHASES = 6;
function ringHalf(R, front) {
  return front ? `M${R.cx - R.rx} ${R.cy} A${R.rx} ${R.ry} 0 0 0 ${R.cx + R.rx} ${R.cy}` : `M${R.cx - R.rx} ${R.cy} A${R.rx} ${R.ry} 0 0 1 ${R.cx + R.rx} ${R.cy}`;
}
function ringTube(R, front) {
  const d = ringHalf(R, front);
  return P(d, { stroke: INK, sw: 10.4 }) + P(d, { stroke: front ? '#3b3c42' : '#2a2b30', sw: 6 })
    + P(d, { stroke: front ? '#6d7079' : '#4a4c54', sw: 1.1, op: 0.9, extra: 'transform="translate(0,-2.1)"' })
    + P(d, { stroke: front ? '#57345c' : '#3d2742', sw: 2.2 });
}
function ringDashes(R, front, phase) {   // 按角度均匀排的霓虹短条，转起来两头会自然变密
  const step = 2 * Math.PI / R.n, duty = 0.58, lo = front ? 0 : Math.PI, hi = lo + Math.PI, segs = [];
  for (let i = -1; i <= R.n; i++) {
    let a = (i + phase) * step, b = a + duty * step;
    for (const off of [0, 2 * Math.PI, -2 * Math.PI]) {
      const s = Math.max(a + off, lo + 0.03), e = Math.min(b + off, hi - 0.03);
      if (e - s < 0.035) continue;
      const pts = []; const k = Math.max(2, Math.ceil((e - s) / 0.05));
      for (let j = 0; j <= k; j++) { const t = s + (e - s) * j / k; pts.push(`${r2(R.cx + R.rx * Math.cos(t))} ${r2(R.cy + R.ry * Math.sin(t))}`); }
      segs.push('M' + pts.join(' L'));
    }
  }
  const d = segs.join(' '), h = ringHalf(R, front);
  return `<g${front ? '' : ' opacity=".8"'}>` + P(h, { stroke: '#e44ae6', sw: 8, op: 0.5, extra: 'filter="url(#g4)"' }) + P(d, { stroke: '#e44ae6', sw: 6, op: 0.9, extra: 'filter="url(#g2)"' })
    + P(d, { stroke: '#ee63f0', sw: 3 }) + P(d, { stroke: '#fde0fe', sw: 1.15, op: 0.95 }) + '</g>';
}

// ───────── 蓝图形态（放置预览、等待建造时用）─────────
// 原版的 place 画面（对着 remote_work_terminal 的贴图看的）是一张白色线稿：只有线，没有面，面的位置是透明的；
// 线是手绘感的白线，外轮廓粗一点（按 1 格 = 100 算，大约 2.5），里面的细节线细一点，铆钉是小白点；
// 前面的部件会挡住后面部件的线。游戏再给它整体染色（能放是白、不能放是红）。
// 这里不重画一遍，把上面画好的部件换一遍色：墨线 → 白线，面 → 黑，其它细线 → 细一点的白线，
// 粗的彩色线（管子、线缆的芯）→ 黑。黑的地方先留着（好让前面的部件挡住后面的线），
// pack_relay.py 把各部件叠好以后，再把「越黑越透明」算成透明度，最后只剩白线。
const BP_INK = INK.slice(1);
const hex6 = (c) => { let h = c.slice(1).toLowerCase(); if (h.length === 3) h = h.split('').map((x) => x + x).join(''); return h; };
export function blueprint(svg) {
  return svg.replace(/<(path|circle|ellipse)\b[^>]*>/g, (tag) => {
    const dashed = tag.includes('stroke-dasharray');
    return tag
      // 线：墨线变白线并收细；彩色的粗线是管子、线缆的芯，涂黑
      .replace(/stroke="(#[0-9a-fA-F]{3,6})" stroke-width="([\d.]+)"/, (_, c, w) => {
        const ink = hex6(c) === BP_INK, sw = +w;
        if (ink) return `stroke="#fff" stroke-width="${r2(sw <= 4 ? sw * BP_THIN : sw)}"`;
        if (sw >= 2.5) return `stroke="#000" stroke-width="${w}"`;
        // 细线里留下：虚线（灯条）、黑色和近黑色的细节线（排线、灯带每节的边）；其余是高光，去掉
        return dashed || BP_DETAIL.has(hex6(c)) ? `stroke="#fff" stroke-width="${r2(sw * (dashed ? 0.6 : 0.9))}"` : 'stroke="none" stroke-width="0"';
      })
      // 面：一律涂黑（透明），只有墨色的小实心点（铆钉）变成白点
      .replace(/fill="(#[0-9a-fA-F]{3,6}|url\(#\w+\))"/, (_, c) => `fill="${c[0] === '#' && hex6(c) === BP_INK ? '#fff' : '#000'}"`);
  });
}
const BP_THIN = 0.62, BP_DETAIL = new Set(['000000', '061016']);

// 部件表。box 是画的时候留的范围（会自动裁掉透明边）；pivot 只是给动画用的参考点。
const B_ALL = [-40, -80, 280, 400];   // x y 宽 高
export function symbols() {
  const S = [];
  const add = (name, frames, box = B_ALL) => S.push({ name, frames: frames.map((svg) => ({ svg, box })) });
  add('cables', [cables()]);
  add('base', [base()]);
  add('rimlit', [rimLit()]);
  add('bars', [bars(0), bars(1), bars(2), bars(3), bars(0, true)]);
  add('mast', [mast()]);
  add('strip', Array.from({ length: NSEG + 1 }, (_, i) => strip(i)));
  add('seghi', Array.from({ length: NSEG }, (_, i) => segHi(i)));
  add('shine', [shine()]);
  add('collar', [collar()]);
  add('orb', [orb('off'), orb('mag'), orb('red')]);
  add('halo', [halo('haloMag'), halo('haloRed')]);
  add('wave', [wave(), waveRed()]);
  add('spark', [spark(), clank()]);
  for (const k of ['big', 'small']) for (const [side, front] of [['b', false], ['f', true]]) {
    add(`ring_${k}_${side}`, [ringTube(RINGS[k], front)]);
    add(`ringlit_${k}_${side}`, Array.from({ length: PHASES }, (_, p) => ringDashes(RINGS[k], front, p / PHASES)));
  }
  return S;
}
