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
SH = {n: Image.open(K4 + n + '.png').convert('RGBA') for n in ('G7-hands', 'G8-body-arms', 'G9-legs-feet', 'G10-head')}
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
for n, b in zip([0, 1, 2, 10, 11, 12, 20, 22, 52, 61], HB): fit('hand_paint', n, cut('G7-hands', b), par('hand', 1.25), 'a')
# torso (dress incl. skirt replaces torso + belt + pelvis)
TB = [(42,59,304,335),(368,54,627,333),(656,55,912,330),(986,57,1261,333),(1297,67,1548,324)]
for n, b in zip([0, 1, 2, 20, 22], TB): fit('torso', n, cut('G8-body-arms', b), par('torso', 1.5), 'h', dy=par('torso_dy', -6), valign='t')
UB = [(109,427,225,653),(407,426,521,656),(699,428,838,656),(1004,392,1154,710),(1319,390,1489,721)]
for n, b in zip([0, 1, 2, 3, 4], UB): fit('arm_upper', n, cut('G8-body-arms', b), par('arm_upper', 1.05), 'h')
fit('arm_lower', 0, cut('G8-body-arms', (129,812,193,890), pad=0), par('arm_lower', 1.1), 'h')
fit('arm_lower', 1, cut('G8-body-arms', (437,824,494,880)), par('arm_lower1', 1.0), 'h')
LB = [(193,49,351,429),(575,53,764,420),(975,90,1198,407),(1405,54,1550,437)]
for n, b in zip([0, 1, 2, 3], LB): fit('leg', n, cut('G9-legs-feet', b), par('leg', 1.1), 'h')
FB = [(182,582,340,781),(565,584,760,767),(969,599,1182,772),(1413,579,1548,786)]
for n, b in zip([0, 1, 2, 3], FB): fit('foot', n, cut('G9-legs-feet', b), par('foot', 1.25), 'a')
# head
hs = fit('snapto_headshape', 0, cut('G10-head', (52,168,281,387)), par('head', 1.0), 'h')
fit('snapto_headshape', 1, cut('G10-head', (329,167,549,382)), par('head', 1.0), 'h')
h0 = vf('snapto_headshape', 0)
HT = h0['y'] - h0['h'] / 2                      # head top in head-local units
hk = hs * par('hair', 1.12)
def headpiece(sym, n, box, k, cx_off, top_off):
    im = cut('G10-head', box); w, h = im.width * k, im.height * k
    add(sym, n, im, w, h, h0['x'] + cx_off, HT + top_off + h / 2)
headpiece('w_hair', 0, (591,54,907,401), hk, par('hair_dx', 0), par('hair_top', -62))
headpiece('w_hair', 1, (933,76,1219,399), hk, par('hairb_dx', 0), par('hairb_top', -48))
# worn variant: no ahoge / headband top (hidden inside the helmet)
def worn(box, cuty):
    im = cut('G10-head', box).copy(); a = np.asarray(im).copy(); a[:cuty] = 0; return Image.fromarray(a)
im = worn((591,54,907,401), par('worn_cut', 95)); add('w_hair', 2, im, im.width * hk, im.height * hk, h0['x'] + par('hair_dx', 0), HT + par('hair_top', -62) + im.height * hk / 2)
lk = hs * par('long', 1.0)
def longhair(n, box, top_off):
    im = cut('G10-head', box); w = im.width * lk * par('long_w', 1.15); h = par('long_len', 235)
    add('w_long', n, im, w, h, h0['x'], HT + top_off + h / 2)
longhair(0, (1215,255,1480,668), par('long_top', 40)); longhair(1, (1494,250,1748,669), par('longb_top', 50))
EB = [(48,509,266,583),(337,517,562,582),(632,513,854,581),(917,509,1132,586)]
for n, b in zip([0, 3, 7, 22], EB): fit('snapto_eyes', n, cut('G10-head', b), par('eyes', 1.5), 'w', dx=par('eyes_dx', 0), dy=par('eyes_dy', 4))
MB = [(128,722,192,748),(404,727,489,761),(708,730,767,771),(1005,733,1049,761)]
for n, b in zip([0, 2, 8, 37], MB): fit('snapto_mouth', n, cut('G10-head', b), par('mouth', 0.55), 'w', dx=par('eyes_dx', 0), dy=par('mouth_dy', 6))
# helmet + spring from the interact build
W, H = iatlas.size
for sym, frs in ib.items():
    skin[sym] = [dict(f, img=iatlas.crop((round(f['uv'][0] * W), round(f['uv'][1] * H), round(f['uv'][2] * W), round(f['uv'][3] * H)))) for f in frs]

HIDE = {'snapto_goggles', 'snapto_hat', 'snapto_hat_hair', 'snapto_headfx', 'snapto_chest', 'snapto_pivot', 'snapto_prop', 'snapto_rgthand', 'snapto_neck', 'snapto_cheek',
        'necklace', 'skirt', 'belt', 'pelvis', 'neck', 'arm_sleeve', 'arm_lower_sleeve', 'cuff', 'leg_skin', 'snapto_hair', 'snapto_hair_always'}
def elements(name, f):
    """vanilla element list (front -> back) with her extra layers inserted"""
    src = [e for e in ia[name][f] if e['a'] > 0 and e['sym'] not in HIDE]
    head = [e for e in src if e['sym'] == 'snapto_headshape'][0]
    back = head['fr'] == 1
    helmet = any(e['sym'] == 'helmet_int' for e in src)
    out = []
    for e in src:
        if helmet and e['sym'] == 'snapto_eyes': continue          # eyes are inside the helmet
        if e['sym'] == 'snapto_headshape':
            out.append(dict(head, sym='w_hair', fr=1 if back else (2 if helmet else 0)))   # hair sits in front of the head
            out.append(e)
        else: out.append(e)
    long = dict(head, sym='w_long', fr=1 if back else 0)
    if back:
        # on her back: in front of the dress, behind the near arm
        i = min(k for k, e in enumerate(out) if e['sym'] in ('torso', 'leg', 'foot'))
        out.insert(i, long)
    else: out.append(long)                                           # behind everything
    return out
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
