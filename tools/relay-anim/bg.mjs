// 预览用的布景（不进游戏）：星空、远处一颗会回应的小行星、地砖，还有「看不见太空」时盖在头顶的一排砖。
export const VIEW = { x: -160, y: -150, w: 520, h: 496 };
export const FAR = { x: -104, y: 20 };
const INK = '#08080a';
function rng(seed) { let s = seed; return () => { s = (s * 1664525 + 1013904223) >>> 0; return s / 4294967296; }; }
function tile(x, y) {
  return `<rect x="${x}" y="${y}" width="100" height="100" fill="#485061"/><rect x="${x}" y="${y}" width="100" height="12" fill="#6a748b"/><rect x="${x}" y="${y + 88}" width="100" height="12" fill="#343a47"/>`
    + `<rect x="${x + 10}" y="${y + 23}" width="80" height="54" rx="5" fill="#3f4655" stroke="#2c313c" stroke-width="2.2"/><path d="M${x + 16} ${y + 30} L${x + 60} ${y + 30}" stroke="#596277" stroke-width="1.6" stroke-linecap="round"/>`
    + [[8, 8], [92, 8], [8, 92], [92, 92]].map(([a, b]) => `<circle cx="${x + a}" cy="${y + b}" r="2.2" fill="#262a33"/>`).join('')
    + `<rect x="${x}" y="${y}" width="100" height="100" fill="none" stroke="${INK}" stroke-width="3.2"/>`;
}
export function bgSvg() {
  const r = rng(711), o = [];
  const { x, y, w, h } = VIEW;
  o.push(`<svg xmlns="http://www.w3.org/2000/svg" viewBox="${x} ${y} ${w} ${h}" preserveAspectRatio="xMidYMid slice" aria-hidden="true"><defs>
<linearGradient id="sky" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#070817"/><stop offset=".55" stop-color="#12142c"/><stop offset="1" stop-color="#231f48"/></linearGradient>
<filter id="bgblur" x="-50%" y="-50%" width="200%" height="200%"><feGaussianBlur stdDeviation="30"/></filter>
<filter id="bgwob" filterUnits="userSpaceOnUse" x="-320" y="-220" width="840" height="640"><feTurbulence type="fractalNoise" baseFrequency="0.03" numOctaves="2" seed="9" result="n"/><feDisplacementMap in="SourceGraphic" in2="n" scale="2.4" xChannelSelector="R" yChannelSelector="G"/></filter>
<radialGradient id="rock" cx=".36" cy=".3" r=".8"><stop offset="0" stop-color="#666c92"/><stop offset=".55" stop-color="#434868"/><stop offset="1" stop-color="#2a2d47"/></radialGradient>
<linearGradient id="vig" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#000" stop-opacity=".35"/><stop offset=".3" stop-color="#000" stop-opacity="0"/></linearGradient></defs>`);
  o.push(`<rect x="${x}" y="${y}" width="${w}" height="${h}" fill="url(#sky)"/>`);
  o.push(`<g filter="url(#bgblur)" opacity=".5"><ellipse cx="250" cy="60" rx="150" ry="70" fill="#5a2a86"/><ellipse cx="-90" cy="210" rx="130" ry="60" fill="#1d4a7a"/><ellipse cx="120" cy="-150" rx="170" ry="40" fill="#3a2a70"/></g>`);
  for (let i = 0; i < 150; i++) {
    const sx = x + r() * w, sy = y + r() * (h - 100), rad = 0.5 + r() * r() * 1.5, a = 0.25 + r() * 0.7, c = ['#ffffff', '#cfe4ff', '#ffd9fb', '#bfeaff'][Math.floor(r() * 4)];
    o.push(`<circle cx="${sx.toFixed(1)}" cy="${sy.toFixed(1)}" r="${rad.toFixed(2)}" fill="${c}" opacity="${a.toFixed(2)}"/>`);
  }
  for (const [sx, sy, q] of [[-130, -110, 5], [325, -40, 4], [300, 190, 3.4], [-40, -90, 3.2], [230, -128, 3.6]]) o.push(`<path d="M${sx} ${sy - q} L${sx + q * 0.22} ${sy - q * 0.22} L${sx + q} ${sy} L${sx + q * 0.22} ${sy + q * 0.22} L${sx} ${sy + q} L${sx - q * 0.22} ${sy + q * 0.22} L${sx - q} ${sy} L${sx - q * 0.22} ${sy - q * 0.22} Z" fill="#fff" opacity=".85"/>`);
  // 带环的远星
  o.push(`<g transform="translate(300 -96) rotate(-18)" opacity=".9"><ellipse rx="34" ry="8" fill="none" stroke="#8a7fc0" stroke-width="2.2" opacity=".7"/><circle r="17" fill="#6b5aa8"/><path d="M-17 0 A17 17 0 0 0 17 0 A17 9 0 0 1 -17 0 Z" fill="#000" opacity=".28"/><path d="M-34 0 A34 8 0 0 0 34 0" fill="none" stroke="#b9aee6" stroke-width="2.2"/></g>`);
  // 会回应的小行星
  const ax = FAR.x, ay = FAR.y + 37;
  o.push(`<g filter="url(#bgwob)"><circle cx="${ax}" cy="${ay}" r="25" fill="url(#rock)" stroke="${INK}" stroke-width="2.2"/>`
    + `<ellipse cx="${ax - 8}" cy="${ay - 6}" rx="5.4" ry="3.6" fill="#2d3050" opacity=".8"/><ellipse cx="${ax + 9}" cy="${ay + 8}" rx="4" ry="2.7" fill="#2d3050" opacity=".8"/><ellipse cx="${ax - 3}" cy="${ay + 14}" rx="2.8" ry="1.8" fill="#2d3050" opacity=".7"/>`
    + `<path d="M${ax - 4} ${ay - 24} L${ax - 1.6} ${ay - 34} L${ax + 1.6} ${ay - 34} L${ax + 4} ${ay - 24} Z" fill="#2b2c32" stroke="${INK}" stroke-width="1.6"/><circle cx="${FAR.x}" cy="${FAR.y}" r="2.6" fill="#7d4a82" stroke="${INK}" stroke-width="1.3"/></g>`);
  o.push(`<rect x="${x}" y="${y}" width="${w}" height="${h}" fill="url(#vig)"/>`);
  // 头顶的砖
  o.push('<g id="ceil" opacity="0" transform="translate(0 -170)"><g filter="url(#bgwob)">');
  for (let tx = -300; tx < 420; tx += 100) o.push(tile(tx, -100));
  o.push(`<rect x="-300" y="0" width="720" height="14" fill="#000" opacity=".28"/></g></g>`);
  // 地面
  o.push('<g filter="url(#bgwob)">');
  for (let tx = -300; tx < 420; tx += 100) o.push(tile(tx, 300));
  o.push(`<rect x="-300" y="300" width="720" height="5" fill="#000" opacity=".25"/><ellipse cx="100" cy="302" rx="78" ry="5" fill="#000" opacity=".45"/></g>`);
  o.push('</svg>');
  return o.join('');
}
