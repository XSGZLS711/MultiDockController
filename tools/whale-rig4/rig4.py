"""Whale girl on the vanilla duplicant rig, part for part (plan A). Offline preview only; vanilla files stay local."""
import sys, os, json, math
import numpy as np
from PIL import Image, ImageDraw
SP = '/private/tmp/claude-501/-Users-lucian-Projects-Large-Projects-desk-fish/5676120c-b500-4cea-a766-6af9a1096ad9/scratchpad/'
sys.path.insert(0, os.path.expanduser('~/Projects/Large_Projects/desk-fish/tools/clips/work/rcplus/repo/tools/build-kanim/skin'))
from kanim_render import build, anim, render
V = os.path.expanduser('~/Projects/Large_Projects/desk-fish/tools/clips/work/rcplus/vanilla/')
db = build(V + 'body_comp_default_build.txt')
ib = build(V + 'anim_interacts_remote_terminal_build.prefab'); iatlas = Image.open(V + 'anim_interacts_remote_terminal_0.png').convert('RGBA')
ia = anim(V + 'anim_interacts_remote_terminal_anim.prefab')
K4 = SP + 'work/rig2/k4/'
SH = {n: Image.open(K4 + n + '.png').convert('RGBA') for n in ('G7-hands', 'G8-body-arms', 'G9-legs-feet', 'G10-head', 'G11-head34', 'G12-legs-ankle', 'G13-body34', 'G14-shoes')}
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
    return im, f['w'] + 2 * pad, f['h'] + 2 * pad, f
SLV = cut('G8-body-arms', (109,427,225,540))            # puff sleeve (top of her upper-arm drawing)
for n in [0, 1, 2, 3, 4]:
    JOINT_R.update(r=0)
    im, w, h, f = limb('arm_upper', n, par('arm_grow', 1.5), par('arm_line', 2.2))
    # puff sleeve over the shoulder end (the symbol origin is the shoulder joint)
    k = im.width / w; ox, oy = (w / 2 - f['x']) * k, (h / 2 - f['y']) * k
    sw = par('sleeve_w', 34) * k; sl = SLV.resize((round(sw), round(sw * SLV.height / SLV.width)), Image.LANCZOS)
    big = Image.new('RGBA', (im.width + 2 * sl.width, im.height + 2 * sl.height), (0, 0, 0, 0)); big.alpha_composite(im, (sl.width, sl.height))
    big.alpha_composite(sl, (round(sl.width + ox - sl.width / 2 + par('sleeve_dx', 0) * k), round(sl.height + oy - sl.height * par('sleeve_up', 0.45))))
    add('arm_upper', n, big, w + 2 * sl.width / k, h + 2 * sl.height / k, f['x'], f['y'])
for n in [0, 1]:
    JOINT_R.update(r=par('fore_r', 9) if n == 0 else 0)
    im, w, h, f = limb('arm_lower', n, par('fore_grow', 0.0), par('arm_line', 2.2))
    add('arm_lower', n, im, w, h, f['x'], f['y'])
LB = [(193,133,427,613),(696,162,972,619),(1194,179,1514,619),(1759,137,1975,613)]
for n, b in zip([0, 1, 2, 3], LB):
    f = vf('leg', n); im = cut('G12-legs-ankle', b); k = f['h'] * par('leg', 1.08) / im.height
    trim = int(im.height * par('leg_trim', 0.10)); a_ = np.asarray(im).copy(); a_[im.height - trim:] = 0      # the sock ends inside the shoe
    add('leg', n, Image.fromarray(a_), im.width * k, im.height * k, f['x'], f['y'])
FB = [(182,582,340,781),(565,584,760,767),(969,599,1182,772),(1413,579,1548,786)]
SB = [(160,277,467,522),(657,307,1008,495),(1187,287,1521,517),(1742,269,1981,531)]
for n, b in zip([0, 1, 2, 3], SB):
    sh = cut('G14-shoes', b); f = vf('foot', n)
    k = f['w'] * par('foot', 1.1) / sh.width; w, h = sh.width * k, sh.height * k
    add('foot', n, sh, w, h, f['x'] + par('foot_dx', 0), f['y'] + f['h'] / 2 - h / 2 + par('foot_dy', 0))        # sole on the vanilla foot's bottom edge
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
# neck: a short skin column in the vanilla neck slot (between head and dress collar)
def neck_img():
    K = 8; w, h = par('neck_w', 30), par('neck_h', 46); W_, H_ = int(w * K), int(h * K)
    im = Image.new('RGBA', (W_, H_), (0, 0, 0, 0)); d = ImageDraw.Draw(im); ln = int(3.0 * K)
    d.rounded_rectangle([0, -H_, W_ - 1, H_ - 1], radius=W_ // 2, fill=INK + (255,)); d.rounded_rectangle([ln, -H_, W_ - 1 - ln, H_ - 1 - ln], radius=(W_ - 2 * ln) // 2, fill=SKIN + (255,))
    return im.resize((W_ // 2, H_ // 2), Image.LANCZOS), w, h
for n in (0, 1):
    im, w, h = neck_img(); f = vf('neck', n)
    add('neck', n, im, w, h, f['x'] + par('neck_dx', 0), f['y'] + par('neck_dy', -6))
# three-quarter head (G11): left = with eyes, right = eyeless (under the helmet)
H34 = [(144, 55, 833, 828), (942, 55, 1631, 828)]
k34 = h0['h'] * par('head34', 0.9) / 550.0
def addhead34(key, im, worn=False):
    n = len(HEADS); HEADS[key] = n
    if worn:
        a = np.asarray(im).copy(); yy, xx = np.mgrid[0:a.shape[0], 0:a.shape[1]]; a[yy < par('worn34', 430) - 0.12 * np.abs(xx - 380)] = 0; im = Image.fromarray(a)
    cx, cy = im.width / 2, im.height / 2
    add('w_head', n, im, im.width * k34, im.height * k34, h0['x'] + (cx - par('chin34_x', 420)) * k34 + par('head_dx', 0), h0['y'] + h0['h'] / 2 + (cy - par('chin34_y', 728)) * k34 + par('head_dy', 0))
addhead34('f', SH['G11-head34'].crop(H34[0])); addhead34('w', SH['G11-head34'].crop(H34[1]), True)
def addhead(key, im, hx, hy):
    n = len(HEADS); HEADS[key] = n
    add('w_head', n, im, im.width * hs, im.height * hs, h0['x'] + (HC.C['W'] / 2 - hx) * hs, h0['y'] + (HC.C['H'] / 2 - hy) * hs)
G4 = Image.open(SP + 'work/rig2/k3/G4-parts-back.png').convert('RGBA')
BB4 = (140, 17, 695, 831); kb = h0['h'] * par('headb', 0.86) / (398.0 / 1.23)
imb = G4.crop(BB4); HEADS['b'] = len(HEADS)
CH4 = (418, 105 + 413 / 1.23)
add('w_head', HEADS['b'], imb, imb.width * kb, imb.height * kb * par('hairb_len', 0.9), h0['x'] + ((BB4[0] + BB4[2]) / 2 - CH4[0]) * kb, h0['y'] + h0['h'] / 2 + ((BB4[1] + BB4[3]) / 2 * par('hairb_len', 0.9) + BB4[1] * (1 - par('hairb_len', 0.9)) - CH4[1]) * kb)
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
    legs = [e for e in src if e['sym'] in ('leg', 'foot')]
    out = []; pend = []
    for e in src:
        if e['sym'] in ('snapto_eyes', 'snapto_mouth', 'leg', 'foot'): continue
        if e['sym'] == 'snapto_headshape': out.append(dict(head, sym='w_head', fr=HEADS[key]))
        elif e['sym'] == 'torso': out.append(e); out.extend(legs)          # her skirt is part of the dress: both legs go behind it
        elif e['sym'] == 'arm_lower':
            out.append(e)
            if pend: out.append(dict(pend.pop(0), sym='w_hando'))
        elif e['sym'] == 'hand_paint': out.append(e); pend.append(e)
        elif e['sym'] in ('helmet_int', 'spring2'):
            k = helmet_k(name, f); m = list(e['m']); m[5] += par('helmet_drop', 40) * k * (1.0 if e['sym'] == 'helmet_int' else 0.5); out.append(dict(e, m=m))
        else: out.append(e)
    if back:
        hd = [e for e in out if e['sym'] == 'w_head'][0]; out.remove(hd); out.insert(0, hd)   # her hair hangs over her back and over both arms
    else: out.append(dict(head, sym='w_long', fr=0))                                           # long hair behind everything
    return reach(out)
def smooth(t):
    t = min(1.0, max(0.0, t)); return t * t * (3 - 2 * t)
def reach(out):
    """the vanilla arms stretch to twice their length to grab the helmet; keep hers shorter and let her hop instead"""
    ups = [e for e in out if e['sym'] == 'arm_upper']; lows = [e for e in out if e['sym'] == 'arm_lower']
    hands = [e for e in out if e['sym'] == 'hand_paint']; handso = [e for e in out if e['sym'] == 'w_hando']
    torso = [e for e in out if e['sym'] == 'torso'][0]
    if len(ups) != 2 or len(hands) != 2: return out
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
def frame(name, f, bg=True):
    els = elements(name, f)
    working = not ((name == 'working_pre' and f < 8) or (name == 'working_pst' and f > 64))
    im = Image.new('RGBA', (CW, CH), (50, 54, 66, 255) if bg else (0, 0, 0, 0))
    if bg:
        im.alpha_composite(BLD['bld_back_working' if working else 'bld_back'])
        if not any(e['sym'] == 'helmet_int' for e in els): im.alpha_composite(BLD['bld_helmet'])
    render(im, [(skin, None, els)], scale=0.5 * S, origin=(164 * S, 293 * S))
    if bg and ((name == 'working_pre' and f >= 35) or (name == 'working_pst' and f < 36) or 'loop' in name): im.alpha_composite(BLD['bld_front'])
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
