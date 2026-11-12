"""Cut puppet parts from the ChatGPT sheets (docs/art-preview/rig3 G1..G4, keyed into k3/).
Each part: RGBA image + affine A (image px -> symbol-local kanim units), same part names as build2.py."""
import numpy as np, json, os
from PIL import Image
from scipy import ndimage as ndi

def load(n): return np.asarray(Image.open(f'k3/{n}.png').convert('RGBA')).astype(np.float32)
def img(a): return Image.fromarray(a.clip(0, 255).astype(np.uint8), 'RGBA')
def ramp(h, w, y0, y1):
    y = np.arange(h, dtype=np.float32)[:, None]
    return np.clip((y1 - y) / max(y1 - y0, 1), 0, 1) * np.ones((1, w), np.float32)
def aff(sx, sy, ox, oy, tx=0.0, ty=0.0):
    return [[sx, 0, -ox * sx + tx], [0, sy, -oy * sy + ty], [0, 0, 1]]

E = lambda k, d: float(os.environ.get(k, d))
U = 151 / 665.0                 # units per G1 px (neck 540 -> soles 1205 = 151 units, as the vanilla body)
HEAD_K = E('HEAD_K', 1.6)       # head enlargement relative to the body
BODY_S = E('BODY_S', 1.10)      # G3 body/leg/arm pieces are drawn this much larger than in G1
HAND_K = E('HAND_K', 1.5)
os.makedirs('p', exist_ok=True)
parts = {}
def put(name, a, box, A, pad=4):
    x0, y0, x1, y1 = box; x0 -= pad; y0 -= pad; x1 += pad; y1 += pad
    im = img(a[y0:y1, x0:x1])
    A = np.array(A, float) @ np.array([[1, 0, x0], [0, 1, y0], [0, 0, 1.0]])
    im.save(f'p/{name}.png'); parts[name] = A.tolist()
def piece(a, box):
    """keep only the connected component(s) inside box"""
    x0, y0, x1, y1 = box; o = np.zeros_like(a); o[y0:y1, x0:x1] = a[y0:y1, x0:x1]; return o

G3, G4 = load('G3-parts-front'), load('G4-parts-back')
H, W = G3.shape[:2]
# ---------- front ----------
ub = U / BODY_S
body = piece(G3, (93, 701, 558, 1158))
put('body_f', body, (93, 701, 558, 1158), aff(ub, ub, E('BODY_CX', 327), E('BODY_HIP', 1161)))
leg = piece(G3, (996, 746, 1111, 1168))
LEG_HIP = 1168 - 277 * BODY_S
put('leg_r', leg, (996, 746, 1111, 1168), aff(ub, ub, 1050, LEG_HIP, tx=3.0))
put('leg_l', leg[:, ::-1], (W - 1111, 746, W - 996, 1168), aff(ub, ub, W - 1050, LEG_HIP, tx=3.0))
uh = U * HEAD_K * E('HEAD_S', 1.0)
HCX, CHIN = E('HEAD_CX', 343), E('CHIN', 548)
head = piece(G3, (50, 36, 635, 617))
put('head_f', head, (50, 36, 635, 617), aff(uh, uh, HCX, CHIN, tx=-5.0, ty=4.0))
worn = head.copy(); worn[..., 3] *= 1 - ramp(H, W, E('WORN_Y0', 150), E('WORN_Y1', 175))
put('head_f_worn', worn, (50, 36, 635, 617), aff(uh, uh, HCX, CHIN, tx=-5.0, ty=4.0))
hair = piece(G3, (655, 34, 1201, 694))
HAIR_S = E('HAIR_S', 1.27); HAIR_CHIN = 34 + 378 / HAIR_S
put('hairback_f', hair, (655, 34, 1201, 694), aff(U * HEAD_K * 0.9 * HAIR_S, E('HAIR_LEN', 148.0) / (694 - HAIR_CHIN), 928, HAIR_CHIN, tx=-5.0, ty=4.0))
# hands: bottom of the arm pieces, wrist at origin, fingers along +y
k = ub * HAND_K
arm = piece(G3, (609, 777, 715, 1120)); hand = arm.copy(); hand[..., 3] *= 1 - ramp(H, W, 990, 1012)
put('hand', hand, (609, 985, 715, 1120), aff(k, k, 661, 1012))
farm = piece(G3, (796, 777, 886, 1094)); fist = farm.copy(); fist[..., 3] *= 1 - ramp(H, W, 990, 1012)
put('fist', fist, (796, 985, 886, 1094), aff(k, k, 841, 1012))
# whole arm (shoulder at origin, pointing +y) for reference / kanim
put('arm_f', arm, (609, 777, 715, 1120), aff(ub, ub, 661, 800))

# ---------- back ----------
BH_S = E('BH_S', 1.23)          # G4 head+hair piece is drawn this much smaller than in G2
kb = U * HEAD_K * BH_S
CXB, CHINB = E('BH_CX', 418), 105 + 413 / BH_S
hb = piece(G4, (143, 20, 692, 828))
headb = hb.copy(); headb[..., 3] *= ramp(H, W, CHINB + 40, CHINB + 110)
put('head_b', headb, (143, 20, 692, 828), aff(kb, kb, CXB, CHINB, tx=-5.0, ty=4.0))
hairb = hb.copy(); hairb[..., 3] *= 1 - ramp(H, W, CHINB - 40, CHINB - 20)
put('hairback_b', hairb, (143, 20, 692, 828), aff(kb, kb, CXB, CHINB, tx=-5.0, ty=4.0))
bodyb = piece(G4, (713, 204, 1152, 660))
BB_S = E('BB_S', 1.10)
put('body_b', bodyb, (713, 204, 1152, 660), aff(U / BB_S, U / BB_S, 932, 663))
legb = piece(G4, (930, 743, 1045, 1170))
LEGB_HIP = 1170 - 277 * BODY_S
put('legb_r', legb, (930, 743, 1045, 1170), aff(ub, ub, 987, LEGB_HIP, tx=3.0))
put('legb_l', legb[:, ::-1], (W - 1045, 743, W - 930, 1170), aff(ub, ub, W - 987, LEGB_HIP, tx=3.0))
handb = piece(G4, (719, 773, 822, 1123)); handb[..., 3] *= 1 - ramp(H, W, 995, 1017)
put('hand_b', handb, (719, 990, 822, 1123), aff(k, k, 770, 1017))
# ---------- hand shapes (G5): wrist stub at the top, fingers pointing +y ----------
G5 = load('G5-hands'); HK = E('HANDS_K', 0.19)
HANDS = {'h_palm': (101, 219, 289, 553, 207), 'h_back': (399, 219, 592, 553, 494), 'h_side_curled': (705, 219, 834, 546, 780), 'h_side_flat': (1002, 219, 1107, 552, 1056),
         'h_fist_front': (117, 732, 292, 991, 205), 'h_fist_side': (403, 732, 567, 989, 497), 'h_point': (686, 732, 856, 1036, 772), 'h_grip': (975, 732, 1141, 1011, 1059)}
for n, (x0, y0, x1, y1, wx) in HANDS.items():
    a = piece(G5, (x0, y0, x1, y1)); a[..., 3] *= 1 - ramp(H, W, y0 + 55, y0 + 75)      # drop most of the wrist stub
    put(n, a, (x0, y0 + 50, x1, y1), aff(HK, HK, wx, y0 + 88))
json.dump(parts, open('p/parts.json', 'w'), indent=1)
print({n: Image.open(f'p/{n}.png').size for n in parts})
