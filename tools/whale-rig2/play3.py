"""Play the vanilla duplicant motion with the whale girl's own parts (offline preview)."""
import json, math, sys, os
import numpy as np
from PIL import Image, ImageDraw
import vdata as V

S = 4                                   # canvas px per building sprite px
PX = np.array([[0.5 * S, 0, 164 * S], [0, 0.5 * S, 293 * S], [0, 0, 1.0]])   # anim units -> canvas px
SYM = V.HERE + '/../vm/scratch/vanilla-motion/symbols/'
def _bld(n): 
    im = Image.open(SYM + n).convert('RGBA'); return im.resize((im.width * S, im.height * S), Image.LANCZOS)
BLD = {k: _bld(k + '.png') for k in ('bld_back', 'bld_back_working', 'bld_helmet', 'bld_front')}
CW, CH = BLD['bld_back'].size
PRE = 3                                 # parts are pre-shrunk by this factor
PARTS = {}
def load_parts():
    meta = json.load(open(V.HERE + '/p/parts.json'))
    for n, A in meta.items():
        im = Image.open(f'{V.HERE}/p/{n}.png').convert('RGBA')
        sm = im.resize((max(1, im.width // PRE), max(1, im.height // PRE)), Image.LANCZOS)
        sx, sy = im.width / sm.width, im.height / sm.height
        PARTS[n] = (sm, np.array(A) @ np.diag([sx, sy, 1.0]))
    sj = json.load(open(SYM + 'symbols.json'))
    for n, key in (('helmet', 'helmet_int_2.png'), ('spring', 'spring2_1.png')):
        im = Image.open(SYM + key).convert('RGBA'); o = sj[key]['origin_in_image_px']; u = sj[key]['units_per_pixel']
        big = im.resize((im.width * 2, im.height * 2), Image.LANCZOS)
        PARTS[n] = (big, np.array([[u / 2, 0, -o[0] * u], [0, u / 2, -o[1] * u], [0, 0, 1.0]]))
load_parts()

def T(x, y): return np.array([[1, 0, x], [0, 1, y], [0, 0, 1.0]])
def Rz(deg):
    c, s = math.cos(math.radians(deg)), math.sin(math.radians(deg)); return np.array([[c, -s, 0], [s, c, 0], [0, 0, 1.0]])
def Sc(x, y): return np.diag([x, y, 1.0])
def blit(canvas, name, M, alpha=1.0):
    im, A = PARTS[name]
    full = PX @ M @ A
    inv = np.linalg.inv(full)
    layer = im.transform(canvas.size, Image.AFFINE, (inv[0, 0], inv[0, 1], inv[0, 2], inv[1, 0], inv[1, 1], inv[1, 2]), Image.BICUBIC)
    if alpha < 1: layer.putalpha(layer.getchannel('A').point(lambda v: int(v * alpha)))
    canvas.alpha_composite(layer)

SKIN = (253, 228, 208, 255); LINE = (40, 22, 30, 255)
E = lambda k, d: float(os.environ.get(k, d))
ARM_W = E('ARM_W', 19.0); LINE_W = 1.9
BODY_K = E('BODY_K', 1.13); LIFT = E('LIFT', 8.0); HEAD_UP = E('HEAD_UP', 19.0)
ARM_L0 = E('ARM_L0', 46.0); ARM_C = E('ARM_C', 0.28); BONE = E('BONE', 27.0); HOP = E('HOP', 12.0)
def arm_len(d):
    """her arms are much shorter than a duplicant's: reach beyond L0 is compressed"""
    return d if d <= ARM_L0 else ARM_L0 + ARM_C * (d - ARM_L0)
def smooth(t):
    t = min(1.0, max(0.0, t)); return t * t * (3 - 2 * t)
def joint(canvas, p, w, q=None):
    """erase the outline inside an elbow: skin disc at p, and the skin core of the segment p-q"""
    d = ImageDraw.Draw(canvas); a = (PX @ np.array([p[0], p[1], 1.0]))[:2]; ww = (w - 2 * LINE_W) * 0.5 * S; r = ww / 2
    d.ellipse([a[0] - r, a[1] - r, a[0] + r, a[1] + r], fill=SKIN)
    if q is not None:
        v = np.array(q, float) - np.array(p, float); n = np.linalg.norm(v)
        if n > 1e-6:
            m = np.array(p, float) + v * min(1.0, (w * 0.6) / n)
            b = (PX @ np.array([m[0], m[1], 1.0]))[:2]
            d.line([tuple(a), tuple(b)], fill=SKIN, width=int(round(ww)))
def capsule(canvas, p0, p1, w=ARM_W):
    d = ImageDraw.Draw(canvas)
    a = (PX @ np.array([p0[0], p0[1], 1.0]))[:2]; b = (PX @ np.array([p1[0], p1[1], 1.0]))[:2]
    k = 0.5 * S
    for col, ww in ((LINE, w), (SKIN, w - 2 * LINE_W)):
        r = ww * k / 2
        d.line([tuple(a), tuple(b)], fill=col, width=int(round(ww * k)))
        for p in (a, b): d.ellipse([p[0] - r, p[1] - r, p[0] + r, p[1] + r], fill=col)

SOCKET = (E('SOCK_X', 27.0), E('SOCK_Y', -65.0))        # her sleeve opening in body-local units (mirrored for the other side)
HELMET_DROP = E('HELMET_DROP', 10)            # how much lower than on a duplicant the helmet sits on her (eyes inside)
LEG_EXT = {0: 1.0, 1: 0.80, 2: 0.68, 3: 1.03}

_POSE = {}
def pose(anim, f):
    """hop, torso matrix and the two retargeted arms of one vanilla frame"""
    if (anim, f) in _POSE: return _POSE[(anim, f)]
    fr = V.DUPE[anim][f]
    torso = find(fr, 'torso')[0]
    # a small hop when both hands reach far above the shoulders (grabbing / letting go of the helmet)
    hy = sorted(h['ty'] for h in find(fr, 'hand_paint'))
    hop = HOP * smooth((torso['ty'] - 65 - hy[-1] - 110) / 60.0) if len(hy) >= 2 else 0.0
    Mt = T(0, -LIFT - hop) @ V.mat(torso) @ Sc(BODY_K, BODY_K); Mti = np.linalg.inv(Mt)
    ups, lows, hands = find(fr, 'arm_upper'), find(fr, 'arm_lower'), find(fr, 'hand_paint')
    arms = []
    for j in range(2):
        Sv = np.array([ups[j]['tx'], ups[j]['ty'], 1.0]); Ev = np.array([lows[j]['tx'], lows[j]['ty'], 1.0]); Wv = np.array([hands[j]['tx'], hands[j]['ty'], 1.0])
        side = 1.0 if (Mti @ Sv)[0] > 0 else -1.0
        So = (Mt @ np.array([side * SOCKET[0], SOCKET[1], 1.0]))[:2]
        v = Wv[:2] - So; d = np.linalg.norm(v); u = v / d if d > 1e-6 else np.array([0.0, 1.0])
        L = arm_len(d); Wn = So + u * L
        b = max(BONE, L / 2 + 0.01); hgt = math.sqrt(max(b * b - (L / 2) ** 2, 0.0))
        nrm = np.array([-u[1], u[0]]); sgn = 1.0 if np.dot(Ev[:2] - Sv[:2], nrm) >= 0 else -1.0
        # how bent the vanilla arm is (0 straight .. 1 folded) scales the elbow offset, so straight arms stay straight
        vb = np.linalg.norm(Ev[:2] - Sv[:2]) + np.linalg.norm(Wv[:2] - Ev[:2]); bend = 1.0 - min(1.0, np.linalg.norm(Wv[:2] - Sv[:2]) / max(vb, 1e-6))
        En = So + u * (L / 2) + nrm * sgn * hgt * min(1.0, 0.35 + 2.0 * bend)
        arms.append((So, En, Wn, hands[j], side, Wn - Wv[:2]))
    _POSE[(anim, f)] = (hop, Mt, arms)
    return _POSE[(anim, f)]

FIST = (2, 10, 11, 12); POINT = (52, 61)
def fore_ang(arm):
    """forearm direction in degrees from straight down (0 = hanging, 180 = straight up)"""
    d = arm[2] - arm[1]; return abs(math.degrees(math.atan2(d[0], d[1])))
def hand_variant(seq, i, j, back):
    anim, f = seq[i]; e = pose(anim, f)[2][j][3]
    if (anim == 'working_pre' and 51 <= f <= 66) or (anim == 'working_pst' and 5 <= f <= 21): return 'h_grip'
    if (anim == 'working_pre' and 17 <= f <= 40) or (anim == 'working_pst' and 32 <= f <= 54): return 'h_fist_front' if back else 'h_fist_side'
    if e['frame'] in POINT: return 'h_point'
    if e['frame'] in FIST: return 'h_fist_front'
    # open hand: pick the view from where the forearm points (median over neighbouring frames, so it does not flicker)
    a = sorted(fore_ang(pose(*seq[min(len(seq) - 1, max(0, k))])[2][j]) for k in range(i - 3, i + 4))[3]
    if a < 50: return 'h_side_curled'       # arm hanging: relaxed hand seen from the side
    return 'h_palm'                          # arm out or up: open hand towards the viewer

def sequence(names):
    out = []
    for n in names: out += [(n, i) for i in range(len(V.DUPE[n]))]
    return out

def find(fr, sym): return [e for e in fr if e['symbol'] == sym]
def ang(e):
    det = e['a'] * e['d'] - e['b'] * e['c']
    return math.degrees(math.atan2(e['b'], e['a'])) if det >= 0 else math.degrees(math.atan2(-e['b'], -e['a']))

def helmet_k(anim, f):
    """0 = hanging position (as the building draws it), 1 = fully worn."""
    if anim == 'working_pre': return min(1.0, max(0.0, (f - 55) / 8.0))
    if anim == 'working_pst': return min(1.0, max(0.0, (17 - f) / 8.0))
    return 1.0

def render(seq, i, debug=False):
    anim, f = seq[i]; fr = V.DUPE[anim][f]
    working = not ((anim == 'working_pre' and f < 8) or (anim == 'working_pst' and f > 64))
    im = Image.new('RGBA', (CW, CH), (50, 54, 66, 255))
    im.alpha_composite(BLD['bld_back_working' if working else 'bld_back'])
    has_helmet = bool(find(fr, 'helmet_int'))
    if not has_helmet: im.alpha_composite(BLD['bld_helmet'])
    torso = find(fr, 'torso')[0]; head = find(fr, 'snapto_headshape')[0]
    hop, Mt, arms = pose(anim, f)
    UPc = T(0, -LIFT - hop); Mh = T(0, -HEAD_UP - hop) @ V.mat(head)
    back = head['frame'] == 1
    sfx = '_b' if back else '_f'
    # hair lag from the head's recent motion
    def hd(j):
        j = max(0, j); a2, f2 = seq[j]; h = find(V.DUPE[a2][f2], 'snapto_headshape')[0]; return h['tx'], ang(h)
    x0, a0 = hd(i); x3, a3 = hd(i - 3); x5, a5 = hd(i - 5)
    hair_ang = 0.4 * a3 + max(-12, min(12, 0.2 * (x5 - x0)))
    Mhair = T(head['tx'], head['ty'] - HEAD_UP - hop) @ Rz(hair_ang)
    ups, lows, hands = find(fr, 'arm_upper'), find(fr, 'arm_lower'), find(fr, 'hand_paint')
    Mti = np.linalg.inv(Mt); drawn = set()
    idx = {id(e): k for k, e in enumerate(ups)}; idx.update({id(e): k for k, e in enumerate(lows)}); idx.update({id(e): k for k, e in enumerate(hands)})
    legs = find(fr, 'leg'); legidx = {id(e): k for k, e in enumerate(legs)}
    if not back: blit(im, 'hairback_f', Mhair)
    hk = helmet_k(anim, f)
    for e in reversed(fr):
        s = e['symbol']
        if s == 'leg':
            if 'legs' in drawn: continue
            drawn.add('legs')            # her skirt is part of the body piece: both legs go behind it
            for e2 in legs:
                sidel = (Mti @ np.array([e2['tx'], e2['ty'], 1.0]))[0] < 0
                name = ('legb_' if back else 'leg_') + ('l' if sidel else 'r')
                blit(im, name, UPc @ V.mat(e2) @ Sc(BODY_K, BODY_K * LEG_EXT.get(e2['frame'], 1.0)))
        elif s == 'torso':
            blit(im, 'body' + sfx, Mt)
        elif s == 'arm_upper':
            j = idx[id(e)]
            capsule(im, arms[j][0], arms[j][1]); drawn.add(('u', j))
            if ('l', j) in drawn: joint(im, arms[j][1], ARM_W, arms[j][2])
        elif s == 'arm_lower':
            j = idx[id(e)]; capsule(im, arms[j][1], arms[j][2], ARM_W); drawn.add(('l', j))
            if ('u', j) in drawn: joint(im, arms[j][1], ARM_W, arms[j][0])
        elif s == 'hand_paint':
            j = idx[id(e)]; u = arms[j][2] - arms[j][1]; n = np.linalg.norm(u); u = u / n if n > 1e-6 else np.array([0.0, 1.0])
            R = np.array([[u[1], u[0], 0], [-u[0], u[1], 0], [0, 0, 1.0]])        # hand art points +y: turn it along the forearm
            blit(im, hand_variant(seq, i, j, back), T(arms[j][2][0], arms[j][2][1]) @ R @ Sc(-arms[j][4], 1.0))
        elif s == 'snapto_headshape' and not back:
            blit(im, 'head_f_worn' if (has_helmet and hk > 0.15) else 'head_f', Mh)
        elif s == 'helmet_int':
            blit(im, 'helmet', T(0, (HELMET_DROP - HEAD_UP - hop) * hk) @ V.mat(e))
        elif s == 'spring2':
            blit(im, 'spring', V.mat(e) @ T(0, 0))
    if back:
        blit(im, 'hairback_b', Mhair @ np.linalg.inv(T(head['tx'], head['ty'] - HEAD_UP - hop)) @ Mh); blit(im, 'head_b', Mh)
    if (anim == 'working_pre' and f >= 35) or (anim == 'working_pst' and f < 36) or 'loop' in anim: im.alpha_composite(BLD['bld_front'])
    return im

def sheet(seq, idxs, out, cols=6, scale=0.5, crop=None):
    tiles = []
    for i in idxs:
        t = render(seq, i)
        if crop: t = t.crop(tuple(int(v * S) for v in crop))
        d = ImageDraw.Draw(t); d.text((8, 8), f'{seq[i][0]} {seq[i][1]}', fill='white'); tiles.append(t)
    w, h = tiles[0].size; rows = (len(tiles) + cols - 1) // cols
    s = Image.new('RGB', (w * cols, h * rows))
    for k, t in enumerate(tiles): s.paste(t.convert('RGB'), ((k % cols) * w, (k // cols) * h))
    s = s.resize((int(s.width * scale), int(s.height * scale)), Image.LANCZOS); s.save(out); print(out, s.size)

if __name__ == '__main__':
    seq = sequence(sys.argv[2].split(','))
    out = sys.argv[1]; os.makedirs(out, exist_ok=True)
    for i in range(len(seq)):
        render(seq, i).convert('RGB').save(f'{out}/f{i:04d}.png')
    print(len(seq), 'frames')
