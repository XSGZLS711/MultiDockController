"""Cut the rig parts out of the Seedream layers (master coordinates, 2048 px)."""
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as ndi
import seg

W1B = Image.open('w1b_rgba.png'); L2 = Image.open('src/L2-body_rgba.png'); L3 = Image.open('src/L3-headhair_rgba.png')
L5 = Image.open('src/L5-blink_rgba.png')
w = np.asarray(W1B).copy(); l2 = np.asarray(L2).copy(); l3 = np.asarray(L3).copy(); l5 = np.asarray(L5).copy()
lum = lambda a: 0.299 * a[..., 0] + 0.587 * a[..., 1] + 0.114 * a[..., 2]

def with_outline(src, mask, grow=9, dark=40):
    """mask plus the dark outline pixels within `grow` px of it."""
    near = ndi.binary_dilation(mask, iterations=grow)
    line = (lum(src.astype(np.float32)) < dark) & (src[..., 3] > 128)
    return mask | (near & line) | ndi.binary_dilation(mask, iterations=2)

def sprite(src, mask, feather=1.0):
    out = src.copy()
    a = ndi.gaussian_filter(mask.astype(np.float32), feather) if feather else mask.astype(np.float32)
    a = np.clip((a - 0.25) / 0.5, 0, 1)
    out[..., 3] = (out[..., 3] * a).astype(np.uint8)
    return Image.fromarray(out, 'RGBA')

def poly_mask(poly):
    m = Image.new('L', (2048, 2048), 0); ImageDraw.Draw(m).polygon(poly, fill=255); return np.asarray(m) > 0

parts = {}

# ---- arms from the original keyframe ----
lw = np.load('w1b_lab.npy')
SKIN = np.array([252, 226, 205, 255], np.uint8); SKIN_SH = np.array([240, 196, 170, 255], np.uint8); LINE = np.array([22, 16, 20, 255], np.uint8)

def inked(src, region, ring=6):
    """region pixels from src, re-inked with a clean dark outline `ring` px wide (also closes thin inner lines)."""
    grown = ndi.binary_dilation(region, iterations=ring)
    out = src.copy()
    out[grown & ~region] = LINE
    return out, grown

def arm(region_id, ext_poly, name, smooth_box=None):
    region = lw == region_id
    src = w.copy()
    if ext_poly:
        ext = poly_mask(ext_poly)
        src[ext & ~region] = SKIN
        region = ndi.binary_closing(region | ext, iterations=3)
    if smooth_box:
        # blend the painted-in part with the drawn arm: masked blur of the interior colours
        x0, y0, x1, y1 = smooth_box
        zone = np.zeros_like(region); zone[y0:y1, x0:x1] = True; zone &= region
        f = src[..., :3].astype(np.float32) * region[..., None]
        num = np.dstack([ndi.gaussian_filter(f[..., c], 14) for c in range(3)])
        den = ndi.gaussian_filter(region.astype(np.float32), 14)[..., None] + 1e-6
        blur = num / den
        ramp = np.clip((np.arange(2048)[None, :] - x0) / 60.0, 0, 1)[..., None]  # fade in from the left edge
        mix = src[..., :3] * (1 - ramp) + blur * ramp
        src[..., :3][zone] = mix[zone].astype(np.uint8)
        src[..., 3][zone] = 255
    out, grown = inked(src, region)
    parts[name] = sprite(out, grown)

# far arm: the part hidden under the near hand, continued into the left sleeve
arm(1880, [(700, 1056), (740, 1064), (900, 1068), (900, 1128), (700, 1138)], 'arm_far', smooth_box=(660, 1040, 905, 1150))
# near arm: root continues under the right sleeve
arm(1913, [(1100, 1062), (1215, 1058), (1215, 1124), (1100, 1134)], 'arm_near', smooth_box=(1060, 1050, 1220, 1150))

# ---- body: L2 plus the neck taken from the keyframe ----
neck_box = np.zeros((2048, 2048), bool); neck_box[893:962, 985:1088] = True
neck = (lw == 695) & neck_box & (l2[..., 3] < 128)
body = l2.copy()
body[neck] = w[neck]
parts['body'] = Image.fromarray(body, 'RGBA')

# ---- sleeve overlays from L2 (drawn above the arms) ----
l2lab = np.load('l2_lab.npy')
def sleeve(ids, name):
    m = np.zeros((2048, 2048), bool)
    for i in ids:
        m |= l2lab == i
    m = ndi.binary_closing(m, iterations=14)
    m = ndi.binary_fill_holes(m)
    m = with_outline(l2, m, grow=8)
    parts[name] = sprite(l2, m)
sleeve([81, 301], 'sleeve_r')
sleeve([87, 297], 'sleeve_l')

# ---- head + hair, split so the long hair and the ahoge can lag behind the head ----
yy = np.arange(2048, dtype=np.float32)[:, None]
h = l3.copy().astype(np.float32)
# ahoge: everything above the headband around its root
ah = np.zeros((2048, 2048), bool); ah[40:200, 820:1110] = True
hl = lum(h); ah &= (h[..., 3] > 128) & ~((h[..., 0] > 170) & (h[..., 1] > 170) & (h[..., 2] > 170))   # not the white headband
ah = ndi.binary_opening(ah, iterations=2)
labs, nn = ndi.label(ah)
if nn:
    big = 1 + int(np.argmax(ndi.sum(ah, labs, range(1, nn + 1)))); ah = labs == big
ah = ndi.binary_dilation(ah, iterations=3) & (h[..., 3] > 0) & (yy < 196)
ahoge = l3.copy(); ahoge[~ah] = 0
parts['ahoge'] = Image.fromarray(ahoge, 'RGBA')
head = h.copy()
head[..., 3] *= np.clip((1015 - yy) / 85.0, 0, 1)          # fades out below the chin
white = (h[..., 0] > 170) & (h[..., 1] > 170) & (h[..., 2] > 170)
head[..., 3][ndi.binary_dilation(ah, iterations=6) & (yy < 190) & ~white] = 0      # ahoge is its own part
parts['hair'] = Image.fromarray(head.astype(np.uint8), 'RGBA')
low = h.copy(); low[..., 3] *= np.clip((yy - 880) / 40.0, 0, 1)
parts['hair_low'] = Image.fromarray(low.astype(np.uint8), 'RGBA')
# blink patch: where the closed-eye version differs around the eyes
eyes = np.zeros((2048, 2048), bool); eyes[620:870, 800:1130] = True
d = np.abs(l5[..., :3].astype(int) - w[..., :3].astype(int)).sum(-1)
bm = ndi.binary_dilation(ndi.binary_opening((d > 40) & eyes, iterations=2), iterations=14) & eyes
parts['blink'] = sprite(l5, bm, feather=3.0)

for k, im in parts.items():
    bb = im.getbbox(); print(k, bb)
    im.save(f'parts_{k}.png')
