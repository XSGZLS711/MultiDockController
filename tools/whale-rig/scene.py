"""Preview scene: Remote Controller sprite split into back / helmet / front-railing layers."""
import numpy as np
from PIL import Image, ImageDraw

S = 4  # preview scale: building px -> preview px
CTRL = Image.open('../look/oni-remote-controller.png').convert('RGBA')
W, H = CTRL.size
BG = (60, 64, 74, 255)

HELMET_BOX = (146, 36, 266, 113)
# front railing: near arc of the ring, front bar and the posts in front of the platform
FG_POLYS = [
    [(96, 178), (112, 176), (118, 186), (120, 198), (108, 202), (98, 194)],      # left hook of the ring
    [(172, 192), (292, 176), (294, 190), (176, 207)],                            # front bar
    [(103, 198), (118, 198), (120, 252), (106, 252)],                            # left post
    [(190, 200), (206, 200), (210, 270), (196, 270)],                            # middle post
    [(268, 188), (288, 186), (282, 262), (266, 262)],                            # right post
]

def _mask(polys, box=None):
    m = Image.new('L', (W, H), 0)
    d = ImageDraw.Draw(m)
    for p in polys:
        d.polygon(p, fill=255)
    if box:
        d.rectangle(box, fill=255)
    return m

def layers():
    a = np.asarray(CTRL).copy()
    hm = np.asarray(_mask([], HELMET_BOX)) > 0
    fm = np.asarray(_mask(FG_POLYS)) > 0
    helmet = a.copy(); helmet[~hm] = 0
    front = a.copy(); front[~fm] = 0
    back = a.copy(); back[hm] = 0
    up = lambda arr: Image.fromarray(arr, 'RGBA').resize((W * S, H * S), Image.LANCZOS)
    hel = Image.fromarray(helmet, 'RGBA').crop(HELMET_BOX)
    hel = hel.resize((hel.width * S, hel.height * S), Image.LANCZOS)
    return up(back), hel, up(front)

def spring(img, x, y0, y1, coils=7, w=7):
    """Simple coil from the ceiling mount down to the helmet top (preview stand-in for the vanilla spring)."""
    d = ImageDraw.Draw(img)
    pts = []
    n = coils * 2
    for i in range(n + 1):
        t = i / n
        pts.append((x + (w if i % 2 else -w) * S * (0 if i in (0, n) else 1), y0 + (y1 - y0) * t))
    d.line(pts, fill=(20, 20, 24, 255), width=int(1.6 * S), joint='curve')
