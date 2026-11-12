"""Whale girl on the vanilla duplicant rig, part for part (plan A). Offline preview only; vanilla files stay local."""
import sys, os, json, math
import numpy as np
from PIL import Image, ImageDraw
SP = '/Users/lucian/Projects/Large_Projects/desk-fish/tools/clips/work/rcplus/rig4work/'
sys.path.insert(0, os.path.expanduser('~/Projects/Large_Projects/desk-fish/tools/clips/work/rcplus/repo/tools/build-kanim/skin'))
from kanim_render import build, anim, render
V = os.path.expanduser('~/Projects/Large_Projects/desk-fish/tools/clips/work/rcplus/vanilla/')
db = build(V + 'body_comp_default_build.txt')
ib = build(V + 'anim_interacts_remote_terminal_build.prefab'); iatlas = Image.open(V + 'anim_interacts_remote_terminal_0.png').convert('RGBA')
ia = anim(V + 'anim_interacts_remote_terminal_anim.prefab')
K4 = SP + 'work/rig2/k4/'
SH = {n: Image.open(K4 + n + '.png').convert('RGBA') for n in ('G7-hands', 'G8-body-arms', 'G9-legs-feet', 'G10-head', 'G11-head34', 'G12-legs-ankle', 'G13-body34', 'G14-shoes', 'G15-legs-whole', 'G16-collar-backhead', 'G17-arms')}
def cut(sheet, box, pad=3):
    x0, y0, x1, y1 = box; im = SH[sheet].crop((x0 - pad, y0 - pad, x1 + pad, y1 + pad))
    # keep only what is inside (other pieces never reach into the padded box)
    return im
def vf(sym, n):
    c = [x for x in db[sym] if x['fn'] <= n < x['fn'] + max(1, x['dur'])] or [x for x in db[sym] if x['fn'] == n]
    return c[0]
P = json.load(open('params.json')) if os.path.exists('params.json') else {}
def par(k, d): return P.get(k, d)
skin = {}
def add(sym, n, im, w, h, x, y):
    skin.setdefault(sym, []).append(dict(fn=n, dur=1, x=x, y=y, w=w, h=h, img=im))
def fit(sym, n, im, ks=1.0, mode='h', dx=0.0, dy=0.0, valign='c', out=None):
    f = vf(sym, n)
    if mode == 'h': s = f['h'] * ks / im.height
    elif mode == 'w': s = f['w'] * ks / im.width
    else: s = math.sqrt(f['w'] * f['h'] / (im.width * im.height)) * ks
    w, h = im.width * s, im.height * s
    y = f['y'] + dy
    if valign == 't': y = f['y'] - f['h'] / 2 + h / 2 + dy
    add(out or sym, n, im, w, h, f['x'] + dx, y)
    return s
# hands
HB = [(105,137,305,295),(508,143,641,302),(852,136,1006,304),(1213,158,1363,282),(1579,154,1740,286),(130,565,287,703),(473,573,673,710),(838,582,1029,692),(1200,525,1392,723),(1575,538,1746,730)]
def open_at(fr, r):
    """turn the outline into skin within r units of the symbol origin (the joint)"""
    im = fr['img']; a = np.asarray(im).copy(); kx, ky = im.width / fr['w'], im.height / fr['h']
    ox, oy = (fr['w'] / 2 - fr['x']) * kx, (fr['h'] / 2 - fr['y']) * ky
    yy, xx = np.mgrid[0:im.height, 0:im.width]
    dark = (a[..., 3] > 60) & (a[..., :3].sum(-1) < 330) & (((xx - ox) / kx) ** 2 + ((yy - oy) / ky) ** 2 < r * r)
    a[dark] = SKIN_ + (255,); fr['img'] = Image.fromarray(a)
SKIN_ = (253, 228, 208)
for n, b in zip([0, 1, 2, 10, 11, 12, 20, 22, 52, 61], HB):
    fit('hand_paint', n, cut('G7-hands', b), par('hand', 1.25), 'a')
    fr = skin['hand_paint'][-1]; full = fr['img']; skin.setdefault('w_hando', []).append(dict(fr, img=full))      # whole hand: goes behind the forearm
    al = np.asarray(full)[..., 3] > 128; px = max(1, int(round(par('hand_line', 2.6) * full.width / fr['w'])))
    from scipy import ndimage as _nd
    keep = _nd.binary_erosion(al, iterations=px); a = np.asarray(full).copy(); a[..., 3] = np.where(keep, a[..., 3], 0); fr['img'] = Image.fromarray(a)   # skin only: goes in front
# torso (dress incl. skirt replaces torso + belt + pelvis)
TB = [(42,59,304,335),(368,54,627,333),(656,55,912,330),(986,57,1261,333),(1297,67,1548,324)]
TB34 = [(511,416,775,701),(812,419,1057,704),(1095,424,1337,717)]
for n, b in zip([0, 1, 2], TB34): fit('torso', n, cut('G13-body34', b), par('torso', 1.5), 'h', dx=par('torso_dx', 0), dy=par('torso_dy', -6), valign='t')
from scipy import ndimage as ndi
def front_collar(im):
    """the front half of the dress collar (and the bow below it) as its own overlay: everything under the collar
    opening's front rim, in the opening's columns, down to `fc_band` px. Drawn over the neck so the neck comes out from behind it."""
    a = np.asarray(im); H_, W_ = a.shape[:2]; r, g, b = [a[..., i].astype(int) for i in range(3)]
    top = int(H_ * 0.3)
    inner = (a[..., 3] > 200) & (r > 185) & (r < 238) & (b - r > 7); inner[top:] = False
    lab, nl = ndi.label(inner); sizes = ndi.sum(inner, lab, range(1, nl + 1)); inner = lab == (1 + int(np.argmax(sizes)))
    cols = np.nonzero(inner.any(0))[0]; rim = np.full(W_, -1.0)
    for x in cols: rim[x] = np.nonzero(inner[:, x])[0].max() + 1
    rim[cols] = ndi.median_filter(rim[cols], size=5)
    yy = np.arange(H_)[:, None]; band = par('fc_band', 70)
    m = (rim[None, :] >= 0) & (yy >= rim[None, :]) & (yy < rim[None, :] + band)
    m = ndi.gaussian_filter(m.astype(float), 0.7)              # soft 1px edge so the cut never shows a hard step
    out = a.copy(); out[..., 3] = (a[..., 3] * np.clip(m * 1.0, 0, 1)).astype(np.uint8)
    return Image.fromarray(out)
for fr in list(skin['torso']):
    if fr['fn'] in (0, 1, 2): skin.setdefault('w_tcollar', []).append(dict(fr, img=front_collar(fr['img'])))
for n, b in zip([20, 22], TB[3:]): fit('torso', n, cut('G8-body-arms', b), par('torso', 1.5), 'h', dy=par('torso_dy', -6), valign='t')
from scipy import ndimage as ndi
datlas = Image.open(V + 'body_comp_default_0.png').convert('RGBA')
SKIN = (253, 228, 208); INK = (27, 31, 72)
def origin_px(f, K, pad):
    return (f['w'] / 2 - f['x'] + pad) * K, (f['h'] / 2 - f['y'] + pad) * K
JOINT_R = {}
def joints(f, a, K, pad):
    ox, oy = origin_px(f, K, pad); ys, xs = np.nonzero(a)
    d = (xs - ox) ** 2 + (ys - oy) ** 2; i = d.argmax()
    r = JOINT_R['r']
    return [(ox, oy, r)] if r > 0 else []
def limb(sym, n, grow, line):
    """her bare arm segment: the vanilla segment's silhouette (so joints meet exactly as in the game), skin fill, navy outline"""
    f = vf(sym, n); W_, H_ = datlas.size; u = f['uv']
    src = datlas.crop((round(u[0] * W_), round(u[1] * H_), round(u[2] * W_), round(u[3] * H_)))
    K = 8; pad = 6
    big = src.resize((max(1, round(f['w'] * K)), max(1, round(f['h'] * K))), Image.LANCZOS)
    a = np.zeros((big.height + 2 * pad * K, big.width + 2 * pad * K), bool); a[pad * K:pad * K + big.height, pad * K:pad * K + big.width] = np.asarray(big)[..., 3] > 110
    a = ndi.binary_closing(a, iterations=K)
    if grow > 0: a = ndi.binary_dilation(a, iterations=int(grow * K))
    elif grow < 0: a = ndi.binary_erosion(a, iterations=int(-grow * K))
    inner = ndi.binary_erosion(a, iterations=int(line * K))
    out = np.zeros(a.shape + (4,), np.uint8); out[a] = INK + (255,); out[inner] = SKIN + (255,)
    # open ends: no outline around the joints, so the next piece's skin runs straight into this one
    yy, xx = np.mgrid[0:a.shape[0], 0:a.shape[1]]
    for (jx, jy, r) in joints(f, a, K, pad):
        m = a & ((xx - jx) ** 2 + (yy - jy) ** 2 < (r * K) ** 2); out[m] = SKIN + (255,)
    im = Image.fromarray(out).resize((a.shape[1] // 2, a.shape[0] // 2), Image.LANCZOS)
    mk = np.zeros(a.shape + (4,), np.uint8); mk[a] = (255, 255, 255, 255)
    LIMB_MASK[(sym, n)] = Image.fromarray(mk).resize(im.size, Image.LANCZOS)
    return im, f['w'] + 2 * pad, f['h'] + 2 * pad, f
LIMB_MASK = {}; msk = {}
SLV = cut('G8-body-arms', (109,427,225,540))            # puff sleeve (top of her upper-arm drawing)
for n in [0, 1, 2, 3, 4]:
    JOINT_R.update(r=0)
    im, w, h, f = limb('arm_upper', n, par('arm_grow', 1.5), par('arm_line', 2.2))
    # puff sleeve over the shoulder end (the symbol origin is the shoulder joint)
    k = im.width / w; ox, oy = (w / 2 - f['x']) * k, (h / 2 - f['y']) * k
    sw = par('sleeve_w', 34) * k; sl = SLV.resize((round(sw), round(sw * SLV.height / SLV.width)), Image.LANCZOS)
    big = Image.new('RGBA', (im.width + 2 * sl.width, im.height + 2 * sl.height), (0, 0, 0, 0)); big.alpha_composite(im, (sl.width, sl.height))
    spos = (round(sl.width + ox - sl.width / 2 + par('sleeve_dx', 0) * k), round(sl.height + oy - sl.height * par('sleeve_up', 0.45)))
    big.alpha_composite(sl, spos)
    add('arm_upper', n, big, w + 2 * sl.width / k, h + 2 * sl.height / k, f['x'], f['y'])
    # for the one-piece arm: silhouette only (same box) and sleeve only (same box)
    mb = Image.new('RGBA', big.size, (0, 0, 0, 0)); mb.alpha_composite(LIMB_MASK[('arm_upper', n)], (sl.width, sl.height))
    msk.setdefault('arm_upper', []).append(dict(skin['arm_upper'][-1], img=mb))
    sb = Image.new('RGBA', big.size, (0, 0, 0, 0)); sb.alpha_composite(sl, spos)
    skin.setdefault('w_sleeve', []).append(dict(skin['arm_upper'][-1], img=sb))
for n in [0, 1]:
    JOINT_R.update(r=par('fore_r', 9) if n == 0 else 0)
    im, w, h, f = limb('arm_lower', n, par('fore_grow', 0.0), par('arm_line', 2.2))
    add('arm_lower', n, im, w, h, f['x'], f['y'])
    msk.setdefault('arm_lower', []).append(dict(skin['arm_lower'][-1], img=LIMB_MASK[('arm_lower', n)]))
# drawn puff sleeves (G17, one per vanilla arm_upper frame 0-4, like vanilla's arm_sleeve): fitted to the frame box, only the sleeve kept
G17B = [(82, 144, 253, 500), (380, 146, 548, 523), (686, 149, 852, 508), (969, 144, 1221, 731), (1340, 143, 1577, 756)]
def sleeve_only(im):
    a = np.asarray(im).copy(); H_ = a.shape[0]; r, g, b = [a[..., i].astype(int) for i in range(3)]
    white = (a[..., 3] > 150) & (r > 215) & (g > 215) & (b > 215)
    rows = np.nonzero(white[:int(H_ * 0.5)].any(1))[0]
    cut = int(rows.max()) + int(par('sleeve_cut', 6)) if len(rows) else int(H_ * 0.3)
    a[cut:, 3] = 0
    # per column: nothing below the frill (the largest white blob) -> no stubs of the drawn arm under it
    lab, nl = ndi.label(white)
    fr_ = lab == (1 + int(np.argmax(ndi.sum(white, lab, range(1, nl + 1))))) if nl else white
    fy = np.nonzero(fr_.any(1))[0]; top_frill = int(fy.min()) if len(fy) else cut
    for x in range(a.shape[1]):
        ys = np.nonzero(fr_[:, x])[0]; lim = ys.max() + 2 if len(ys) else top_frill
        a[lim:, x, 3] = 0
    keep = ndi.binary_opening(a[..., 3] > 40, iterations=4)          # drop thin slivers of the drawn arm's outline
    lab, nl = ndi.label(keep)
    if nl: keep = lab == (1 + int(np.argmax(ndi.sum(keep, lab, range(1, nl + 1)))))
    keep = keep | (ndi.binary_dilation(keep, iterations=1) & (a[..., 3] > 200))
    a[..., 3] = np.where(keep, a[..., 3], 0)
    nv = (a[..., 3] > 0) & (b > 90) & (r < 90) & (b > r + 40)          # recolour the sleeve navy to the dress navy
    a[..., :3] = np.where(nv[..., None], (a[..., :3].astype(float) * np.array([34 / 50, 55 / 61, 101 / 127])).clip(0, 255).astype(np.uint8), a[..., :3])
    a[..., :3] = np.where((a[..., 3] == 0)[..., None], np.array([15, 18, 50], np.uint8), a[..., :3])   # no light fringe when resampled
    return Image.fromarray(a)
if par('drawn_sleeve', 0):
    skin['w_sleeve'] = []
    for n, b in enumerate(G17B):
        im = sleeve_only(cut('G17-arms', b)); f = vf('arm_upper', n); k = f['h'] * par('sleeve_k', 1.15) / (b[3] - b[1] + 6)
        w, h = im.width * k * par('sleeve_wk', 1.0), im.height * k
        add('w_sleeve', n, im, w, h, f['x'] + par('sleeve_x', 0), f['y'] - f['h'] / 2 + h / 2 - (f['h'] * (par('sleeve_k', 1.15) - 1)) * 0.3 + par('sleeve_y', 0))
# whole legs (thigh + frilly sock + shoe drawn as ONE piece, G15); the game always moves leg and foot together, so the foot slot stays empty
LW = [(171,122,420,636),(671,143,952,628),(1170,170,1518,576),(1799,122,1963,634)]
for n, b in zip([0, 1, 2, 3], LW):
    l = vf('leg', n); f = vf('foot', n); im = cut('G15-legs-whole', b)
    x0 = min(l['x'] - l['w'] / 2, f['x'] - f['w'] / 2); x1 = max(l['x'] + l['w'] / 2, f['x'] + f['w'] / 2)
    y0 = min(l['y'] - l['h'] / 2, f['y'] - f['h'] / 2); y1 = max(l['y'] + l['h'] / 2, f['y'] + f['h'] / 2)
    k = (y1 - y0) * par('leg', 1.0) / im.height; w, h = im.width * k, im.height * k
    add('leg', n, im, w, h, (x0 + x1) / 2 + par('leg_dx', 0), y0 + h / 2 + par('leg_dy', 0))        # hip end stays where the vanilla hip is
# head: her own drawn head (G3 parts sheet: face, bangs, side locks, headband, ahoge, fins) as ONE piece
import headcomp as HC
h0 = vf('snapto_headshape', 0); HT = h0['y'] - h0['h'] / 2
G3 = Image.open(SP + 'work/rig2/k3/G3-parts-front.png').convert('RGBA')
HB3 = (47, 33, 638, 620); CHIN3 = (343, 548); SKULL3 = 398.0
h3 = h0['h'] * par('head', 1.0) / SKULL3
hs = h0['h'] * 0.97 / 225.0
HEADS = {}
def addhead3(key, im):
    n = len(HEADS); HEADS[key] = n
    cx, cy = (HB3[0] + HB3[2]) / 2, (HB3[1] + HB3[3]) / 2
    add('w_head', n, im, im.width * h3, im.height * h3, h0['x'] + (cx - CHIN3[0]) * h3 + par('head_dx', 0), h0['y'] + h0['h'] / 2 + (cy - CHIN3[1]) * h3 + par('head_dy', 0))
# neck slot = her dress collar (like vanilla: the "neck" symbol is the outfit's collar ring, drawn in front of the torso, behind the head)
# G16 piece 1: front collar + bow + short skin neck stub; piece 2: collar from behind with a tiny nape strip
CB = {0: (56, 388, 329, 624), 1: (415, 410, 670, 545)}
def open_neck(im, row, top, ext):
    """replace the drawn flat top of the neck stub (rows < top) by the stub's own profile (row `row`) carried up `ext` px,
    darker toward the top (shadow under the chin) and fading out, so no cut-off cylinder top ever shows"""
    a = np.asarray(im).astype(np.float32); H_, W_ = a.shape[:2]
    prof = a[row].copy(); sk = (prof[:, 3] > 100) & (prof[:, 0] > 200) & (prof[:, 1] > 150)
    xs = np.nonzero(sk)[0]; x0, x1 = xs.min(), xs.max()
    ol = int(par('neck_line', 7))
    prof[:x0 - ol] = 0; prof[x1 + ol + 1:] = 0
    out = np.zeros((H_ + ext, W_, 4), np.float32); out[ext:] = a
    out[:ext + top, x0 - ol - 2:x1 + ol + 3] = 0
    for y in range(ext + top):
        t = y / (ext + top)                          # 0 at the very top
        r = prof.copy(); shade = 1 - 0.12 * (1 - t) ; r[:, :3] *= np.where(sk[:, None], shade, 1.0)
        r[:, 3] *= min(1.0, t * 3.0)
        out[y] = np.where(out[y][:, 3:4] > 0, out[y], r)
    return Image.fromarray(out.clip(0, 255).astype(np.uint8)), ext
def drop_bow(im):
    """remove the blue bow (and its navy outline) from the collar piece: the dress art already has its own bow"""
    a = np.asarray(im).copy(); r, g, b = [a[..., i].astype(int) for i in range(3)]
    blue = (a[..., 3] > 60) & (b > 150) & (b - r > 60)
    blue = ndi.binary_closing(blue, iterations=4)
    near = ndi.binary_dilation(blue, iterations=int(par('bow_line', 14)))
    dark = (a[..., 3] > 20) & ((r + g + b) < 520)
    a[..., 3] = np.where(blue | (near & dark), 0, a[..., 3]); return Image.fromarray(a)
for n in (0, 1):
    im = cut('G16-collar-backhead', CB[n]); ext = 0
    if n == 0: im, ext = open_neck(im, 31, 22, int(par('neck_ext', 40)))
    if n == 0 and par('collar_nobow', 0): im = drop_bow(im)
    if n == 0 and par('neck_only', 0):              # keep just the skin neck (rows above the collar ring)
        a = np.asarray(im).copy(); a[ext + int(par('neck_only_rows', 40)):] = 0; im = Image.fromarray(a)
    f = vf('neck', n); w = par('collar_w%d' % n, 62); h = w * im.height / im.width
    cy = f['y'] + par('collar_dy%d' % n, 0) - (h * ext / im.height) / 2
    rot = par('collar_rot%d' % n, 0)
    if rot:                                         # counter-clockwise tilt of collar + bow + neck (keeps the scale, grows the box)
        k = w / im.width; im = im.rotate(rot, resample=Image.BICUBIC, expand=True); w, h = im.width * k, im.height * k
    add('neck', n, im, w, h, f['x'] + par('collar_dx%d' % n, 0), cy)
# three-quarter head (G11): left = with eyes, right = eyeless (under the helmet)
H34 = [(144, 55, 833, 828), (942, 55, 1631, 828)]
k34 = h0['h'] * par('head34', 0.9) / 550.0
def addhead34(key, im, worn=False):
    n = len(HEADS); HEADS[key] = n
    if worn:
        a = np.asarray(im).copy(); yy, xx = np.mgrid[0:a.shape[0], 0:a.shape[1]]; a[yy < par('worn34', 430) - 0.12 * np.abs(xx - 380)] = 0; im = Image.fromarray(a)
    cx, cy = im.width / 2, im.height / 2
    add('w_head', n, im, im.width * k34, im.height * k34, h0['x'] + (cx - par('chin34_x', 420)) * k34 + par('head_dx', 0) + par('head34_dx', 0), h0['y'] + h0['h'] / 2 + (cy - par('chin34_y', 728)) * k34 + par('head_dy', 0))
addhead34('f', SH['G11-head34'].crop(H34[0])); addhead34('w', SH['G11-head34'].crop(H34[1]), True)
def addhead(key, im, hx, hy):
    n = len(HEADS); HEADS[key] = n
    add('w_head', n, im, im.width * hs, im.height * hs, h0['x'] + (HC.C['W'] / 2 - hx) * hs, h0['y'] + (HC.C['H'] / 2 - hy) * hs)
# three-quarter BACK head (G16 piece 3): head-cap hair only; the long hair is its own two-segment piece (w_longb)
BH = (757, 114, 1219, 685)
imb = cut('G16-collar-backhead', BH); HEADS['b'] = len(HEADS); kb = k34 * par('headb', 1.0)
add('w_head', HEADS['b'], imb, imb.width * kb, imb.height * kb, h0['x'] + (imb.width / 2 - par('chinb_x', 250)) * kb + par('head_dx', 0), h0['y'] + h0['h'] / 2 + (imb.height / 2 - par('chinb_y', 470)) * kb + par('head_dy', 0) + par('headb_dy', 0))
# long hair from behind (G16 piece 4), cut into an upper and a lower segment; the lower one lags behind her movement
LB = (1289, 221, 1686, 805)
def longb():
    im = cut('G16-collar-backhead', LB); a = np.asarray(im).copy(); H_ = a.shape[0]
    cy = int(H_ * par('lb_cut', 0.42)); ov = int(H_ * 0.06)
    up = a.copy(); up[cy + ov:] = 0
    ramp = np.clip((cy + ov - np.arange(H_)) / (2 * ov), 0, 1)        # upper fades out over the overlap
    up[..., 3] = (up[..., 3] * ramp[:, None]).astype(np.uint8)
    lo = a.copy(); lo[:cy - ov] = 0
    h = par('lb_len', 250); k = h / H_; w = im.width * k * par('lb_w', 1.0)
    x = h0['x'] + par('lb_dx', -10); top = HT + par('lb_top', 40)
    add('w_longb', 0, Image.fromarray(up), w, h, x, top + h / 2)
    add('w_longb', 1, Image.fromarray(lo), w, h, x, top + h / 2)
    return (x + (par('lb_px', 0.5) - 0.5) * w, top + cy * k), (x, top)   # joint, top centre (head-local units)
LB_J, LB_T = longb()
lk = hs * par('long', 1.0)
def longhair(n, sheet, box, top_off, dx):
    im = cut(sheet, box); h = par('long_len', 235); w = h * im.width / im.height * par('long_w', 1.0)
    add('w_long', n, im, w, h, h0['x'] + dx, HT + top_off + h / 2)
longhair(0, 'G13-body34', (1399,243,1737,752), par('long_top', 30), par('long_dx', -22))
# helmet + spring from the interact build
W, H = iatlas.size
for sym, frs in ib.items():
    skin[sym] = [dict(f, img=iatlas.crop((round(f['uv'][0] * W), round(f['uv'][1] * H), round(f['uv'][2] * W), round(f['uv'][3] * H)))) for f in frs]

HIDE = {'snapto_goggles', 'snapto_hat', 'snapto_hat_hair', 'snapto_headfx', 'snapto_chest', 'snapto_pivot', 'snapto_prop', 'snapto_rgthand', 'snapto_neck', 'snapto_cheek',
        'necklace', 'skirt', 'belt', 'pelvis', 'arm_sleeve', 'arm_lower_sleeve', 'cuff', 'leg_skin', 'snapto_hair', 'snapto_hair_always'}
def helmet_k(name, f):
    if name == 'working_pre': return min(1.0, max(0.0, (f - 55) / 7.0))
    if name == 'working_pst': return min(1.0, max(0.0, (17 - f) / 7.0))
    return 1.0
def elements(name, f):
    """vanilla element list (front -> back) with her layers swapped in"""
    src = [e for e in ia[name][f] if e['a'] > 0 and e['sym'] not in HIDE]
    head = [e for e in src if e['sym'] == 'snapto_headshape'][0]
    back = head['fr'] == 1
    helmet = any(e['sym'] == 'helmet_int' for e in src) and helmet_k(name, f) > 0.55     # worn look only once the helmet is down over the eyes
    ey = [e['fr'] for e in src if e['sym'] == 'snapto_eyes']; mo = [e['fr'] for e in src if e['sym'] == 'snapto_mouth']
    def near(v, opts): return min(opts, key=lambda o: abs(o - v))
    m = near(mo[0], (0, 2, 8, 37)) if mo else 0; e_ = near(ey[0], (0, 3, 7, 22)) if ey else 0
    key = 'b' if back else ('w' if helmet else 'f')
    legs = [e for e in src if e['sym'] == 'leg']
    out = []; pend = []; pend_neck = None
    for e in src:
        if e['sym'] in ('snapto_eyes', 'snapto_mouth', 'leg', 'foot'): continue
        if e['sym'] == 'snapto_headshape': out.append(dict(head, sym='w_head', fr=HEADS[key]))
        elif e['sym'] == 'neck' and not back and par('neck_only', 0) and not par('neck_front', 0): pend_neck = e
        elif e['sym'] == 'neck' and not back and par('front_collar', 0):
            tor = [t for t in src if t['sym'] == 'torso'][0]
            if tor['fr'] in (0, 1, 2): out.append(dict(tor, sym='w_tcollar'))      # front collar over the neck (same transform as the dress)
            out.append(e)                    # bare neck goes behind the dress collar
        elif e['sym'] == 'torso':
            out.append(e); out.extend(legs)          # her skirt is part of the dress: both legs go behind it
            if not back and par('neck_only', 0) and pend_neck is not None: out.append(pend_neck)
        elif e['sym'] == 'arm_lower':
            out.append(e)
            if pend: out.append(dict(pend.pop(0), sym='w_hando'))
        elif e['sym'] == 'hand_paint': out.append(e); pend.append(e)
        elif e['sym'] in ('helmet_int', 'spring2'):
            k = helmet_k(name, f); m = list(e['m']); m[5] += par('helmet_drop', 40) * k * (1.0 if e['sym'] == 'helmet_int' else 0.5); out.append(dict(e, m=m))
        else: out.append(e)
    if not back and par('mirror_torso', 0) and head['m'][0] * head['m'][3] - head['m'][1] * head['m'][2] < 0:
        out = [dict(e, m=[-e['m'][0], -e['m'][1]] + list(e['m'][2:])) if e['sym'] in ('torso', 'w_tcollar') else e for e in out]
    if back:
        # front -> back: near arm, head (cap), long hair, torso (+ legs), collar, far arm
        hd = [e for e in out if e['sym'] == 'w_head'][0]; out.remove(hd)
        ti = [i for i, e in enumerate(out) if e['sym'] == 'torso'][0]
        mu = rot_about(head['m'], LB_T, math.radians(par('lb_tilt', 0)))           # whole long hair leans to her trailing side
        up = dict(head, sym='w_longb', fr=0, m=mu); lo = dict(head, sym='w_longb', fr=1, m=sway(name, f, mu))
        out[ti:ti] = [hd, up, lo]
    else: out.append(dict(head, sym='w_long', fr=0))                                           # long hair behind everything
    return reach(out)
def _headx(name, f):
    return [e for e in ia[name][max(0, min(f, len(ia[name]) - 1))] if e['sym'] == 'snapto_headshape'][0]['m'][4]
def sway(name, f, m):
    """lower long-hair segment: rotate about the joint by a lagged amount (EMA of head x) plus a small idle swing"""
    ema = _headx(name, f - 14)
    for g in range(f - 13, f + 1): ema += par('lb_ema', 0.25) * (_headx(name, g) - ema)
    th = math.radians(max(-par('lb_max', 10), min(par('lb_max', 10), par('lb_k', 0.35) * (_headx(name, f) - ema) + 2.0 * math.sin(f * 0.35))))
    return rot_about(m, LB_J, th)
def rot_about(m, j, th):
    """rotate an element matrix by th (screen space) about the point j given in the element's local units"""
    a, b, c, d, tx, ty = m; jx, jy = j
    px, py = a * jx + c * jy + tx, b * jx + d * jy + ty
    R_ = np.array([[math.cos(th), -math.sin(th)], [math.sin(th), math.cos(th)]]); M = R_ @ np.array([[a, c], [b, d]])
    t = R_ @ np.array([tx - px, ty - py]) + np.array([px, py])
    return [M[0, 0], M[1, 0], M[0, 1], M[1, 1], float(t[0]), float(t[1])]
def shoulders(out, ups, lows, hands, handso, torso):
    """the vanilla rig slides the shoulder joints toward the middle of its narrow torso (side-on run, leaning reach);
    her dress has its shoulders at fixed places, so move each whole arm chain until its root is within `sh_tol` of her shoulder"""
    t = torso['m']; M = np.array([[t[0], t[2]], [t[1], t[3]]]); T = np.array(t[4:6])
    loc = [np.linalg.solve(M, np.array(u['m'][4:6]) - T) for u in ups]
    order = sorted(range(2), key=lambda j: loc[j][0])
    anchors = [np.array([par('sh_lx', -24.0), par('sh_y', -80.0)]), np.array([par('sh_rx', 27.0), par('sh_y', -80.0)])]
    res = {}
    for rank, j in enumerate(order):
        d = anchors[rank] - loc[j]; L = np.linalg.norm(d); tol = par('sh_tol', 8.0)
        if L <= tol: continue
        dw = M @ (d * (L - tol) / L)
        for e in (ups[j], lows[j], hands[j]) + ((handso[j],) if len(handso) == 2 else ()):
            m = list(e['m']); m[4] += float(dw[0]); m[5] += float(dw[1]); res[id(e)] = m
    return [dict(e, m=res[id(e)]) if id(e) in res else e for e in out]
def _far(e, sym):
    f = vf(sym, e['fr']); a, b, c, d, tx, ty = e['m']; lx, ly = f['x'], f['y'] + f['h'] / 2 - 6
    return np.array([a * lx + c * ly + tx, b * lx + d * ly + ty])
def arm_chains(out):
    """pair upper arm, forearm and hand by geometry (elbow next to the upper arm's far end, hand next to the forearm's far end).
    The vanilla element list does not keep the two chains in the same order (e.g. when the head is flipped)."""
    ups = [e for e in out if e['sym'] == 'arm_upper']; lows = [e for e in out if e['sym'] == 'arm_lower']
    hands = [e for e in out if e['sym'] == 'hand_paint']; hos = [e for e in out if e['sym'] == 'w_hando']
    if len(ups) != 2 or len(lows) != 2 or len(hands) != 2: return ups, lows, hands, hos
    def best(a_pts, b_list, key):
        d0 = sum(np.linalg.norm(a_pts[i] - key(b_list[i])) for i in range(2)); d1 = sum(np.linalg.norm(a_pts[i] - key(b_list[1 - i])) for i in range(2))
        return b_list if d0 <= d1 else b_list[::-1]
    lows = best([_far(u, 'arm_upper') for u in ups], lows, lambda e: np.array(e['m'][4:6]))
    hands = best([_far(l, 'arm_lower') for l in lows], hands, lambda e: np.array(e['m'][4:6]))
    if len(hos) == 2: hos = best([np.array(h['m'][4:6]) for h in hands], hos, lambda e: np.array(e['m'][4:6]))
    return ups, lows, hands, hos
def smooth(t):
    t = min(1.0, max(0.0, t)); return t * t * (3 - 2 * t)
def reach(out):
    """the vanilla arms stretch to twice their length to grab the helmet; keep hers shorter and let her hop instead"""
    ups, lows, hands, handso = arm_chains(out) if par('chain_pair', 0) else ([e for e in out if e['sym'] == s_] for s_ in ('arm_upper', 'arm_lower', 'hand_paint', 'w_hando'))
    torso = [e for e in out if e['sym'] == 'torso'][0]
    if len(ups) != 2 or len(hands) != 2: return out
    if par('shoulder_fix', 0) and torso['fr'] in (0, 1, 2):
        ids = [[id(e) for e in L] for L in (ups, lows, hands, handso)]
        out = shoulders(out, ups, lows, hands, handso, torso)
        byid = {}
        for e0, e1 in zip([x for x in out], out): pass
        ups, lows, hands, handso = arm_chains(out) if par('chain_pair', 0) else ([e for e in out if e['sym'] == s_] for s_ in ('arm_upper', 'arm_lower', 'hand_paint', 'w_hando'))
    res = {}; kmax = 0.0
    for j in range(2):
        S_ = np.array(ups[j]['m'][4:6]); H_ = np.array(hands[j]['m'][4:6]); d = np.linalg.norm(H_ - S_)
        L0 = par('reach_l0', 100.0)
        k = 1.0 if d <= L0 else (L0 + par('reach_c', 0.35) * (d - L0)) / d
        kmax = max(kmax, 1 - k)
        for e in (ups[j], lows[j], hands[j]) + ((handso[j],) if len(handso) == 2 else ()):
            m = list(e['m']); t = S_ + k * (np.array(m[4:6]) - S_); m[4], m[5] = float(t[0]), float(t[1])
            if e is ups[j]: m[0], m[1], m[2], m[3] = [v * k for v in m[:4]]
            res[id(e)] = m
    hop = par('hop', 26.0) * smooth(kmax / 0.4)
    new = []
    for e in out:
        m = list(res.get(id(e), e['m']))
        if e['sym'] not in ('helmet_int', 'spring2'): m[5] -= hop
        new.append(dict(e, m=m))
    return new
S = 4
BLD = {}
for k in ('bld_back', 'bld_back_working', 'bld_helmet', 'bld_front'):
    im = Image.open(SP + 'work/vm/scratch/vanilla-motion/symbols/' + k + '.png').convert('RGBA'); BLD[k] = im.resize((im.width * S, im.height * S), Image.LANCZOS)
CW, CH = BLD['bld_back'].size
def _rmask(e):
    c = Image.new('RGBA', (CW, CH), (0, 0, 0, 0)); render(c, [(msk, None, [e])], scale=0.5 * S, origin=(164 * S, 293 * S))
    return np.asarray(c)[..., 3] > 127
def _centerline(M, ox, oy, nb=8):
    """polyline through the middle of a segment mask, from its joint (ox, oy) to the far end"""
    ys, xs = np.nonzero(M)
    if not len(xs): return None
    d = np.hypot(xs - ox, ys - oy); k = d.argmax(); fx, fy = xs[k], ys[k]
    ax = np.array([fx - ox, fy - oy], float); L = np.linalg.norm(ax); ax /= max(L, 1e-6)
    t = (xs - ox) * ax[0] + (ys - oy) * ax[1]; pts = [(ox, oy)]
    for i in range(1, nb):
        sel = (t > L * (i - 0.5) / nb) & (t <= L * (i + 0.5) / nb)
        if sel.any(): pts.append((xs[sel].mean(), ys[sel].mean()))
    pts.append((fx - ax[0] * 0, fy - ax[1] * 0)); return np.array(pts, float)
def _capsule(pts, r0, r1, shape):
    """union of round discs along the polyline, radius r0 -> r1"""
    img = Image.new('L', (shape[1], shape[0]), 0); d = ImageDraw.Draw(img)
    seg = np.r_[0, np.cumsum(np.hypot(*np.diff(pts, axis=0).T))]; Ltot = max(seg[-1], 1e-6)
    for i in range(len(pts) - 1):
        n = max(2, int(np.hypot(*(pts[i + 1] - pts[i])) / 2))
        for u in np.linspace(0, 1, n):
            p = pts[i] + u * (pts[i + 1] - pts[i]); s_ = (seg[i] + u * (seg[i + 1] - seg[i])) / Ltot; r = r0 + (r1 - r0) * s_
            d.ellipse([p[0] - r, p[1] - r, p[0] + r, p[1] + r], fill=255)
    return np.asarray(img) > 127
def _even(up, lo, Mu, Ml):
    """constant-thickness arm: rebuild both segments from their centre lines with the same radius"""
    k = 0.5 * S; r = par('arm_r', 9.0) * k
    su = (164 * S + up['m'][4] * k, 293 * S + up['m'][5] * k); sl = (164 * S + lo['m'][4] * k, 293 * S + lo['m'][5] * k)
    pu = _centerline(Mu, *su); pl = _centerline(Ml, *sl)
    if pu is None or pl is None: return Mu, Ml
    pu[-1] = pl[0] if np.hypot(*(pu[-1] - pl[0])) < 6 * r else pu[-1]       # meet exactly at the elbow
    ARM_AXIS[id(up)] = (pu[0], pu[min(2, len(pu) - 1)], r)
    return _capsule(pu, r, r, Mu.shape), _capsule(pl, r, r * par('arm_taper', 0.9), Ml.shape)
ARM_AXIS = {}
def arm_layers(up, lo):
    """upper arm + forearm as ONE outlined shape (no seam or step at the elbow), split back into an upper part and a forearm part
    so each can sit at its own depth"""
    Mu, Ml = _rmask(up), _rmask(lo)
    if par('even_arms', 0): Mu, Ml = _even(up, lo, Mu, Ml)
    U = ndi.binary_closing(Mu | Ml, iterations=4)
    lw = max(1, int(round(par('arm_line_px', 4.5))))
    inner = ndi.binary_erosion(U, iterations=lw)
    bl = par('arm_blur', 0.5)
    A = ndi.gaussian_filter(U.astype(float), bl); I = ndi.gaussian_filter(inner.astype(float), bl)
    rgb = np.array(HAND_INK, float)[None, None] * (1 - I[..., None]) + np.array(HAND_SKIN, float)[None, None] * I[..., None]
    out = np.dstack([rgb, A * 255]).clip(0, 255).astype(np.uint8)
    du = ndi.distance_transform_edt(~Mu); dl = ndi.distance_transform_edt(~Ml); near = ndi.binary_dilation(U, iterations=3)
    ru = near & (du <= dl + 1.5); rl = near & (dl <= du + 1.5)          # split the one outlined shape between the two layers, barely overlapping
    lu = out.copy(); lu[..., 3] = np.where(ru, lu[..., 3], 0); ll = out.copy(); ll[..., 3] = np.where(rl, ll[..., 3], 0)
    ARM_SIDE[id(up)] = du < dl - 2          # where the sleeve may show: the upper-arm side of the elbow only
    return Image.fromarray(lu), Image.fromarray(ll)
ARM_SIDE = {}
HAND_INK = (12, 13, 26); HAND_SKIN = (252, 221, 199)
def snap_hands(els, ups, lows):
    """move each hand (both layers) so its wrist sits centred on the forearm's far end, overlapping it by `wrist_in` units"""
    if par('chain_pair', 0): ups, lows, hands, hos = arm_chains(els)
    else: hands = [e for e in els if e['sym'] == 'hand_paint']; hos = [e for e in els if e['sym'] == 'w_hando']
    k = 0.5 * S; res = {}
    for j, lo in enumerate(lows):
        if j >= len(hands): break
        ml = _rmask(lo); ys, xs = np.nonzero(ml)
        if not len(xs): continue
        ex, ey = 164 * S + lo['m'][4] * k, 293 * S + lo['m'][5] * k
        d = np.hypot(xs - ex, ys - ey); far = d > d.max() - par('wrist_band', 6) * k
        W = np.array([xs[far].mean(), ys[far].mean()]); ax = (W - [ex, ey]) / max(1e-6, np.linalg.norm(W - [ex, ey]))
        h = hos[j] if j < len(hos) else hands[j]
        c = Image.new('RGBA', (CW, CH), (0, 0, 0, 0)); render(c, [(skin, None, [h])], scale=k, origin=(164 * S, 293 * S))
        hy, hx = np.nonzero(np.asarray(c)[..., 3] > 100)
        if not len(hx): continue
        t = (hx - ex) * ax[0] + (hy - ey) * ax[1]; base = t < t.min() + par('wrist_band', 6) * k   # hand pixels nearest the elbow = wrist
        Hb = np.array([hx[base].mean(), hy[base].mean()])
        dv = (W - par('wrist_in', 3) * k * ax - Hb) / k
        for e in (hands[j],) + ((hos[j],) if j < len(hos) else ()):
            m = list(e['m']); m[4] += float(dv[0]); m[5] += float(dv[1]); res[id(e)] = m
    return [dict(e, m=res[id(e)]) if id(e) in res else e for e in els]
def put_sleeve(sc, p0, p1, r):
    """one sleeve drawing (G17 #2, straight) rotated so its frill ring is square to the upper arm, sized to the arm radius"""
    sl = skin['w_sleeve'][1]['img']; bb = sl.getbbox(); sl = sl.crop(bb)
    w = 2 * r * par('sleeve_wr', 1.45); s_ = w / sl.width; sl = sl.resize((max(1, round(sl.width * s_)), max(1, round(sl.height * s_))), Image.LANCZOS)
    v = np.array(p1, float) - np.array(p0, float); ang = math.degrees(math.atan2(v[0], v[1]))     # 0 = arm pointing down
    big = Image.new('RGBA', (sl.width * 3, sl.height * 3), (0, 0, 0, 0)); cx, cy = big.width // 2, big.height // 2
    big.alpha_composite(sl, (cx - sl.width // 2, cy - round(sl.height * par('sleeve_top', 0.35))))   # shoulder joint sits this far down the sleeve
    big = big.rotate(ang, resample=Image.BICUBIC, center=(cx, cy))
    sc.alpha_composite(big, (int(round(p0[0] - cx)), int(round(p0[1] - cy))))
def draw_union(im, els, arms_only=False):
    ups = [e for e in els if e['sym'] == 'arm_upper']; lows = [e for e in els if e['sym'] == 'arm_lower']
    lay = {}
    if par('wrist_snap', 0): els = snap_hands(els, ups, lows)
    if par('chain_pair', 0): ups, lows, _h, _o = arm_chains(els)
    else: ups = [e for e in els if e['sym'] == 'arm_upper']; lows = [e for e in els if e['sym'] == 'arm_lower']
    for u, l in zip(ups, lows):
        lu, ll = arm_layers(u, l); lay[id(u)] = lu; lay[id(l)] = ll
    hand_of = {}
    if par('hand_top', 0) and par('chain_pair', 0):
        _u, _l, hs_, hos_ = arm_chains(els)
        for j in range(min(len(_l), len(hs_), len(hos_))): hand_of[id(hs_[j])] = (hos_[j], lay.get(id(_l[j])))
    late = []
    for e in reversed(els):
        if par('hand_top', 0) and e['sym'] == 'w_hando' and hand_of: continue
        if id(e) in hand_of:
            ho, ll = hand_of[id(e)]
            hc = Image.new('RGBA', (CW, CH), (0, 0, 0, 0)); render(hc, [(skin, None, [ho])], scale=0.5 * S, origin=(164 * S, 293 * S))
            if ll is not None:                      # open the hand's outline only where the forearm's skin runs into it
                L = np.asarray(ll); fin = (L[..., 3] > 200) & (L[..., :3].astype(int).sum(-1) > 500)
                fin = ndi.binary_erosion(fin, iterations=1)
                H = np.asarray(hc).copy(); dk = (H[..., 3] > 0) & ~((H[..., 0] > 235) & (H[..., 1] > 200) & (H[..., 2] > 180) & (H[..., 2] < 225))
                H[..., :3] = np.where((fin & dk)[..., None], np.array(HAND_SKIN, np.uint8), H[..., :3]); hc = Image.fromarray(H)
            im.alpha_composite(hc); continue
        if arms_only and not (id(e) in lay or e['sym'] in ('hand_paint',)): continue
        if id(e) in lay:
            im.alpha_composite(lay[id(e)])
            if e['sym'] == 'arm_upper':
                sc = Image.new('RGBA', (CW, CH), (0, 0, 0, 0))
                if par('even_arms', 0) and id(e) in ARM_AXIS: put_sleeve(sc, *ARM_AXIS[id(e)])
                else: render(sc, [(skin, None, [dict(e, sym='w_sleeve')])], scale=0.5 * S, origin=(164 * S, 293 * S))
                a = np.asarray(sc).copy(); a[..., 3] = np.where(ARM_SIDE.get(id(e), True), a[..., 3], 0); im.alpha_composite(Image.fromarray(a))
        else: render(im, [(skin, None, [e])], scale=0.5 * S, origin=(164 * S, 293 * S))
def frame(name, f, bg=True):
    els = elements(name, f)
    working = not ((name == 'working_pre' and f < 8) or (name == 'working_pst' and f > 64))
    im = Image.new('RGBA', (CW, CH), (50, 54, 66, 255) if bg else (0, 0, 0, 0))
    if bg:
        im.alpha_composite(BLD['bld_back_working' if working else 'bld_back'])
        if not any(e['sym'] == 'helmet_int' for e in els): im.alpha_composite(BLD['bld_helmet'])
    if par('arm_union', 0): draw_union(im, els)
    else: render(im, [(skin, None, els)], scale=0.5 * S, origin=(164 * S, 293 * S))
    if bg and ((name == 'working_pre' and f >= 35) or (name == 'working_pst' and f < 36) or 'loop' in name):
        im.alpha_composite(BLD['bld_front'])
        hd = [e for e in els if e['sym'] == 'w_head']
        if par('arms_over_rail', 0) and par('arm_union', 0) and hd and hd[0]['m'][0] * hd[0]['m'][3] - hd[0]['m'][1] * hd[0]['m'][2] < 0:
            draw_union(im, els, arms_only=True)          # facing left over the console: her arms reach over the front rail
    return im
def sheet(spec, out, cols=4, scale=0.6, crop=(60, 60, 290, 307)):
    tiles = []
    for name, f in spec:
        t = frame(name, f).crop(tuple(int(v * S) for v in crop)); ImageDraw.Draw(t).text((8, 8), f'{name} {f}', fill='white'); tiles.append(t)
    w, h = tiles[0].size; rows = (len(tiles) + cols - 1) // cols
    s = Image.new('RGB', (w * cols, h * rows))
    for k, t in enumerate(tiles): s.paste(t.convert('RGB'), ((k % cols) * w, (k // cols) * h))
    s = s.resize((int(s.width * scale), int(s.height * scale)), Image.LANCZOS); s.save(out); print(out, s.size)
if __name__ == '__main__':
    if sys.argv[1] == 'sheet':
        spec = [(a.split(':')[0], int(a.split(':')[1])) for a in sys.argv[3].split(',')]
        sheet(spec, sys.argv[2], cols=int(sys.argv[4]) if len(sys.argv) > 4 else 4, scale=float(sys.argv[5]) if len(sys.argv) > 5 else 0.6)
    else:
        out = sys.argv[2]; os.makedirs(out, exist_ok=True); i = 0
        for name in sys.argv[3].split(','):
            for f in range(len(ia[name])): frame(name, f).convert('RGB').save(f'{out}/f{i:04d}.png'); i += 1
        print(i, 'frames')
