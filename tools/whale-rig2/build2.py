"""Cut puppet parts from the keyed front/back art. Each part: RGBA image + affine A (image px -> symbol-local kanim units)."""
import numpy as np, json, os
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage as ndi

def load(n): return np.asarray(Image.open(f'k/{n}.png').convert('RGBA')).astype(np.float32)
def img(a): return Image.fromarray(a.clip(0, 255).astype(np.uint8), 'RGBA')
def ramp(h, w, y0, y1):
    """1 above y0, 0 below y1 (vertical fade)."""
    y = np.arange(h, dtype=np.float32)[:, None]
    return np.clip((y1 - y) / max(y1 - y0, 1), 0, 1) * np.ones((1, w), np.float32)

U = 151 / 1101.0            # units per master px for the FRONT body (neck 870 -> soles 1971)
CX, HIP_Y, CHIN_Y = 1035, 1512, 850
parts = {}
def put(name, a, box, A):
    x0, y0, x1, y1 = box
    im = img(a[y0:y1, x0:x1])
    A = np.array(A, float) @ np.array([[1, 0, x0], [0, 1, y0], [0, 0, 1.0]])
    im.save(f'p/{name}.png'); parts[name] = A.tolist()
def aff(sx, sy, ox, oy, tx=0.0, ty=0.0):
    """master px (x,y) -> ((x-ox)*sx + tx, (y-oy)*sy + ty)"""
    return [[sx, 0, -ox * sx + tx], [0, sy, -oy * sy + ty], [0, 0, 1]]
os.makedirs('p', exist_ok=True)

# ---------- front ----------
R1, R2, R3, R4 = load('R1-front'), load('R2-front-noarms'), load('R3-front-body'), load('R4-front-headhair')
H, W = R3.shape[:2]
# legs: everything of R3 below the skirt hem; hem found per column as the last frill pixel -> use a fixed cut with skin test
r, g, b, al = [R3[..., i] for i in range(4)]
skin = (r > 225) & (g > 185) & (g < 240) & (b > 150) & (b < 225) & (r - b > 25) & (al > 128)
yy, xx = np.mgrid[0:H, 0:W]
legzone = (yy > 1500) & (((xx > 840) & (xx < 1010)) | ((xx > 1060) & (xx < 1230)))
below = yy > 1578
legmask = (below | (skin & legzone)) & (al > 0)
legmask = ndi.binary_dilation(skin & legzone & ~below, iterations=3) & (yy > 1520) & legzone | (below & (al > 0))
body = R3.copy(); body[..., 3] = np.where(legmask, 0, body[..., 3])
put('body_f', body, (680, 840, 1390, 1600), aff(U, U, CX, HIP_Y))
SKIN = (253, 228, 208); LINE = (40, 22, 30)
def leg(name, x0, x1, flip=False):
    a = R3.copy(); a[..., 3] = np.where(legmask & (xx >= x0) & (xx < x1), a[..., 3], 0)
    # thigh extension up under the skirt
    m = a[..., 3] > 128
    row = 1590; xs = np.where(m[row])[0]; lx, rx = xs.min(), xs.max()
    ext = Image.new('RGBA', (W, H), (0, 0, 0, 0)); d = ImageDraw.Draw(ext)
    d.rectangle([lx, 1400, rx, row + 2], fill=LINE + (255,)); d.rectangle([lx + 7, 1400, rx - 7, row + 2], fill=SKIN + (255,))
    e = np.asarray(ext).astype(np.float32)
    keep = a[..., 3:4] / 255.0
    out = a * keep + e * (1 - keep); out[..., 3] = np.maximum(a[..., 3], e[..., 3])
    xc = (lx + rx) / 2
    put(name, out, (x0, 1390, x1, 1990), aff(U, U, xc, HIP_Y, tx=3.0))
leg('leg_l', 830, 1035); leg('leg_r', 1035, 1240)

HEAD_K = float(os.environ.get('HEAD_K', '1.6'))
head = R4.copy(); head[..., 3] *= ramp(H, W, 985, 1075)
put('head_f', head, (440, 40, 1640, 1090), aff(U * HEAD_K, U * HEAD_K, CX, CHIN_Y, tx=-5.0, ty=4.0))
worn = head.copy(); worn[..., 3] *= 1 - ramp(H, W, 300, 330)       # under the helmet: no ahoge, no headband top
put('head_f_worn', worn, (440, 40, 1640, 1090), aff(U * HEAD_K, U * HEAD_K, CX, CHIN_Y, tx=-5.0, ty=4.0))
hairb = R4.copy()
put('hairback_f', hairb, (440, 40, 1640, 1990), aff(U * HEAD_K * 0.9, 148.0 / (1966 - CHIN_Y), CX, CHIN_Y, tx=-5.0, ty=4.0))

# hand: arm pixels = R1 minus R2 (viewer's left arm), wrist onward
d1 = (R1[..., 3] > 128) & (R2[..., 3] < 60)
d1 = ndi.binary_opening(d1, iterations=2)
lab, n = ndi.label(d1)
sizes = ndi.sum(d1, lab, range(1, n + 1)); order = np.argsort(sizes)[::-1]
arms = []
for k in order[:2]:
    m = lab == k + 1; ys, xs = np.where(m); arms.append((xs.mean(), m, (xs.min(), ys.min(), xs.max(), ys.max())))
arms.sort(key=lambda t: t[0]); print('arm boxes', [a[2] for a in arms])
json.dump({'arm_boxes': [list(map(int, a[2])) for a in arms]}, open('p/_dbg.json', 'w'))
la = R1.copy(); la[..., 3] = np.where(ndi.binary_dilation(arms[0][1], iterations=2), R1[..., 3], 0)
img(la[900:1300, 300:900]).save('p/_arm_l_raw.png')

# ---------- back ----------
R6, R7 = load('R6-back-noarms'), load('R7-back-body')
UB = 151 / 1450.0; CXB, HIPB = 1028, 1990 - 63 / UB
rb, gb, bb, ab = [R7[..., i] for i in range(4)]
skinb = (rb > 225) & (gb > 185) & (gb < 240) & (bb > 150) & (bb < 225) & (rb - bb > 25) & (ab > 128)
legzoneb = (yy > 1380) & (((xx > 830) & (xx < 1010)) | ((xx > 1040) & (xx < 1220)))
belowb = yy > 1475
legmaskb = ndi.binary_dilation(skinb & legzoneb & ~belowb, iterations=3) & (yy > 1400) & legzoneb | (belowb & (ab > 0))
bodyb = R7.copy(); bodyb[..., 3] = np.where(legmaskb, 0, bodyb[..., 3])
put('body_b', bodyb, (660, 520, 1400, 1500), aff(UB, UB, CXB, HIPB))
def legb(name, x0, x1):
    a = R7.copy(); a[..., 3] = np.where(legmaskb & (xx >= x0) & (xx < x1), a[..., 3], 0)
    m = a[..., 3] > 128; row = 1490; xs = np.where(m[row])[0]; lx, rx = xs.min(), xs.max()
    ext = Image.new('RGBA', (W, H), (0, 0, 0, 0)); d = ImageDraw.Draw(ext)
    d.rectangle([lx, 1300, rx, row + 2], fill=LINE + (255,)); d.rectangle([lx + 7, 1300, rx - 7, row + 2], fill=SKIN + (255,))
    e = np.asarray(ext).astype(np.float32); keep = a[..., 3:4] / 255.0
    out = a * keep + e * (1 - keep); out[..., 3] = np.maximum(a[..., 3], e[..., 3])
    put(name, out, (x0, 1290, x1, 2010), aff(UB, UB, (lx + rx) / 2, HIPB, tx=3.0))
legb('legb_l', 820, 1028); legb('legb_r', 1028, 1230)
# back head + hair: R6 above the skirt, without the sleeves poking out at the sides
hb = R6.copy()
side = (yy > 690) & (yy < 940) & ((xx < 770) | (xx > 1300))
hb[..., 3] = np.where(side, 0, hb[..., 3]); hb[..., 3] *= ramp(H, W, 1335, 1345)
CHINB = 575; KB = 91 * HEAD_K / (CHINB - 100.0)        # same head height as the front head
headb = hb.copy(); headb[..., 3] *= ramp(H, W, 640, 740)
put('head_b', headb, (300, 20, 1760, 750), aff(KB, KB, CXB, CHINB, tx=-5.0, ty=4.0))
put('hairback_b', hb, (300, 20, 1760, 1350), aff(KB * 0.95, (150.0 / (1340 - CHINB)), CXB, CHINB, tx=-5.0, ty=4.0))
json.dump(parts, open('p/parts.json', 'w'), indent=1)
print({k: Image.open(f'p/{k}.png').size for k in parts})

# ---------- hand (viewer's left hand of R1), canonical: wrist at origin, fingers along +y ----------
import math
hm = arms[0][1] & (xx < 548)
hm = ndi.binary_dilation(hm, iterations=2)
hand = R1.copy(); hand[..., 3] = np.where(hm, R1[..., 3], 0)
# close the cut at the wrist with an outline
HAND_K = 1.7
wr = np.array([540.0, 1130.0]); d = np.array([-190.0, 95.0]); d /= np.linalg.norm(d)
ang = math.atan2(d[1], d[0]); rot = math.pi / 2 - ang        # rotate arm direction onto +y
c, s = math.cos(rot), math.sin(rot); k = U * HAND_K
A = np.array([[c * k, -s * k, 0], [s * k, c * k, 0], [0, 0, 1]]) @ np.array([[1, 0, -wr[0]], [0, 1, -wr[1]], [0, 0, 1.0]])
x0, y0, x1, y1 = 330, 1070, 560, 1250
img(hand[y0:y1, x0:x1]).save('p/hand.png'); parts['hand'] = (A @ np.array([[1, 0, x0], [0, 1, y0], [0, 0, 1.0]])).tolist()
json.dump(parts, open('p/parts.json', 'w'), indent=1)
