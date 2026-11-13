# 把切好的啾啾部件套到原版复制人骨架上，离线渲染在远程控制器里看效果。
# 原版部件只用来量尺寸、位置、角度（本机 vanilla/ 目录），不进仓库。
import sys, json, math, os
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kanim_render import build, anim, render

HERE = os.path.dirname(os.path.abspath(__file__))
# 原版素材（游戏文件里解出来的，只在本机）：RCPLUS_VANILLA 指过去
V = os.environ.get('RCPLUS_VANILLA', os.path.join(os.getcwd(), 'vanilla'))
CUT = os.environ.get('RCPLUS_CUT', os.path.join(os.getcwd(), 'parts', 'cut'))
OUT = os.environ.get('RCPLUS_OUT', os.path.join(os.getcwd(), 'parts', 'out'))
os.makedirs(OUT, exist_ok=True)

OUTLINE = (16, 14, 20, 255)   # 和控制器、原版复制人的描边一样深
SKIN = np.array([253, 235, 219])   # 设定图 A1 的肤色


def load(n):
    return Image.open(os.path.join(CUT, n)).convert('RGBA')


def trim(im):
    bb = im.getchannel('A').point(lambda a: 255 if a > 20 else 0).getbbox()
    return im.crop(bb) if bb else im


def add_outline(im, px=4):
    a = np.asarray(im.getchannel('A')) > 20
    big = Image.fromarray((a * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(px * 2 + 1))
    ring = Image.new('RGBA', im.size, OUTLINE)
    base = Image.new('RGBA', im.size, (0, 0, 0, 0))
    base.paste(ring, (0, 0), big)
    base.alpha_composite(im)
    return base


def reskin(im):
    """肤色统一成 A1 的白皙肤色：亮部换成 SKIN，暗部按原来的明暗比例跟着变。"""
    a = np.asarray(im).astype(float).copy()
    r, g, b, al = a[..., 0], a[..., 1], a[..., 2], a[..., 3]
    skin = (al > 20) & (r > 150) & (r - b > 18) & (r - b < 110) & (r >= g) & (g >= b - 5)
    lum = (0.3 * r + 0.59 * g + 0.11 * b)
    ref = np.percentile(lum[skin], 80) if skin.any() else 1
    k = np.clip(lum / ref, 0.6, 1.05)[..., None]
    a[..., :3] = np.where(skin[..., None], np.clip(SKIN * k, 0, 255), a[..., :3])
    return Image.fromarray(a.astype(np.uint8))


def body_part(im):
    return add_outline(pad(reskin(trim(im))))


def pad(im, p=8):
    c = Image.new('RGBA', (im.width + 2 * p, im.height + 2 * p))
    c.alpha_composite(im, (p, p))
    return c


def flatten_hair(im, tips=True):
    """头发压成纯色：深蓝 + 一层暗部；发尾亮蓝单独一块纯色。描边、白色头饰、鳍不动。"""
    a = np.asarray(im).astype(int).copy()
    r, g, b, al = a[..., 0], a[..., 1], a[..., 2], a[..., 3]
    blue = (b > r + 35) & (al > 20)
    lum = 0.3 * r + 0.59 * g + 0.11 * b
    bright = blue & (g > 95) & (b > 170)
    dark = blue & ~bright & (lum > 38)
    shade = dark & (lum < 52)
    a[dark & ~shade, :3] = (34, 58, 130)
    a[shade, :3] = (24, 40, 96)
    if tips:
        a[bright, :3] = (58, 140, 232)
    else:
        a[bright, :3] = (34, 58, 130)
    return Image.fromarray(a.astype(np.uint8))


def pair(l, r, gap=0.35):
    l, r = trim(l), trim(r)
    g = int(max(l.width, r.width) * gap)
    h = max(l.height, r.height)
    c = Image.new('RGBA', (l.width + r.width + g, h))
    c.alpha_composite(l, (0, (h - l.height) // 2))
    c.alpha_composite(r, (l.width + g, (h - r.height) // 2))
    return c


# ---- 她的部件 ----
def torso_front():
    im = load('s3_03.png')
    a = np.asarray(im).copy()
    H, W = a.shape[:2]
    a[int(H * 0.545):] = 0          # 腰带以下（裙子）不要
    a[:, :int(W * 0.225)] = 0       # 两边袖子
    a[:, int(W * 0.78):] = 0
    a[:int(H * 0.045)] = 0          # 领口里的假人脖子
    return add_outline(pad(trim(Image.fromarray(a))))


def torso_side():
    im = load('s3_02.png')
    a = np.asarray(im).copy()
    H, W = a.shape[:2]
    a[int(H * 0.545):] = 0
    a[:, int(W * 0.70):] = 0
    a[:int(H * 0.045)] = 0
    return add_outline(pad(trim(Image.fromarray(a))))


def torso_back():
    """背面：把正面的白围裙、蝴蝶结涂成裙子的深蓝，只留领口和描边。"""
    a = np.asarray(torso_front()).astype(int).copy()
    r, g, b, al = a[..., 0], a[..., 1], a[..., 2], a[..., 3]
    H = a.shape[0]
    rows = np.arange(H)[:, None] > H * 0.16
    white = (r > 170) & (g > 170) & (b > 170) & (al > 20) & rows
    light_blue = (b > 150) & (r < 160) & (g > 120) & (al > 20)
    bow = (b > r + 40) & (al > 20) & ~rows
    a[white | light_blue, :3] = (30, 50, 112)
    return Image.fromarray(a.astype(np.uint8))


def sleeve(side):
    im = load('s2_21.png')
    W = im.width
    box = (0, 0, int(W * 0.29), im.height) if side == 'l' else (int(W * 0.68), 0, W, im.height)
    return trim(im.crop(box))


def neck():
    c = Image.new('RGBA', (60, 40))
    d = ImageDraw.Draw(c)
    d.rounded_rectangle((3, 3, 56, 37), 10, fill=(247, 222, 190, 255), outline=OUTLINE, width=4)
    return c


def pelvis():
    c = Image.new('RGBA', (110, 90))
    d = ImageDraw.Draw(c)
    d.ellipse((4, 4, 105, 85), fill=(28, 46, 104, 255), outline=OUTLINE, width=5)
    return c


PARTS = {
    'head_f': body_part(load('s2_00.png')), 'head_s': body_part(load('s2_01.png')),
    'hair_f': add_outline(pad(flatten_hair(trim(load('s3_00.png'))))), 'hair_s': add_outline(pad(flatten_hair(trim(load('s3_01.png'))))),
    'hair_back': add_outline(pad(flatten_hair(trim(load('s3_04.png'))))),
    'eyes_open': pair(load('s1_05.png'), load('s1_06.png')),
    'eyes_side': pair(load('s1_07.png'), load('s1_08.png')),
    'eyes_closed': pair(load('s1_10.png'), load('s1_11.png')),
    'mouth_smile': trim(load('s2_14.png')), 'mouth_open': trim(load('s1_12.png')),
    'mouth_o': trim(load('s1_13.png')), 'mouth_flat': trim(load('s1_15.png')),
    'hair_back_full': None, 'hair_back_low': None,
    'torso_f': torso_front(), 'torso_s': torso_side(), 'torso_b': torso_back(),
    'skirt_f': add_outline(pad(trim(load('s3_05.png')))), 'skirt_s': add_outline(pad(trim(load('s3_06.png')))),
    'sleeve': add_outline(pad(trim(sleeve('l')))),
    'arm_up': body_part(load('s2_22.png')), 'arm_low': body_part(load('s2_23.png')),
    'hand_open': body_part(load('s2_27.png')), 'hand_fist': body_part(load('s2_29.png')), 'hand_point': body_part(load('s2_28.png')),
    'leg': body_part(load('s2_30.png')), 'foot': add_outline(pad(trim(load('s2_32.png')))),
    'neck': neck(), 'pelvis': pelvis(),
}
del PARTS['hair_back_full'], PARTS['hair_back_low']


def split_s4():
    """sheet-4 第一排的正面和四分之三侧面两个头的鳍挨在一起，被切成了一块，按列分开。"""
    im = load('s4_00.png')
    return trim(im.crop((0, 0, 600, im.height))), trim(im.crop((600, 0, im.width, im.height)))


_front, _threeq = split_s4()
# 整颗头（第三轮）：脸、眼睛、嘴、前发、头饰、呆毛、鳍画在一起
PARTS.update({
    'whead_front': add_outline(pad(reskin(_front)), 3),
    'whead_34': add_outline(pad(reskin(_threeq)), 3),
    'whead_side': add_outline(pad(reskin(trim(load('s4_01.png')))), 3),
    'whead_back': add_outline(pad(trim(load('s4_02.png'))), 3),
    'whead_blink': add_outline(pad(reskin(trim(load('s4_03.png')))), 3),
    'whead_open': add_outline(pad(reskin(trim(load('s4_04.png')))), 3),
})

# 每个符号的每个原版帧号 → (部件, 对位方式, 额外参数)
HAND = {0: 'hand_open', 1: 'hand_open', 20: 'hand_open', 22: 'hand_open', 2: 'hand_fist', 10: 'hand_fist', 11: 'hand_fist', 12: 'hand_fist', 52: 'hand_point', 61: 'hand_point'}
MAP = {
    'snapto_headshape': {0: ('head_f', 'box', 1.1), 1: ('head_f', 'box', 1.1)},
    'snapto_eyes': {0: ('eyes_open', 'box', 0.85), 3: ('eyes_open', 'box', 0.85), 7: ('eyes_side', 'box', 0.85), 22: ('eyes_closed', 'box', 0.8)},
    'snapto_mouth': {0: ('mouth_smile', 'box', 0.55), 2: ('mouth_o', 'box', 0.35), 8: ('mouth_open', 'box', 0.55), 37: ('mouth_flat', 'box', 0.45)},
    'neck': {0: ('neck', 'box', 0.7), 1: ('neck', 'box', 0.7)},
    'torso': {0: ('torso_f', 'box', 1.15), 1: ('torso_s', 'box', 1.15), 2: ('torso_s', 'box', 1.15), 20: ('torso_b', 'box', 1.15), 22: ('torso_b', 'box', 1.15)},
    'pelvis': {k: ('pelvis', 'box', 0.95) for k in (0, 1, 2, 20, 22)},
    'skirt': {0: ('skirt_f', 'box', 1.12), 1: ('skirt_s', 'box', 1.12), 2: ('skirt_s', 'box', 1.12), 20: ('skirt_s', 'box', 1.12), 22: ('skirt_s', 'box', 1.12)},
    'belt': {},
    'arm_upper': {k: ('arm_up', 'limb', (1.18, 1.25)) for k in range(5)},
    'arm_sleeve': {k: ('sleeve', 'cap', (0.62, 2.0)) for k in range(5)},
    'arm_lower': {k: ('arm_low', 'limb', (1.3, 1.25)) for k in (0, 1)},
    'arm_lower_sleeve': {}, 'cuff': {},
    'hand_paint': {k: (v, 'box', 0.95) for k, v in HAND.items()},
    'leg': {k: ('leg', 'limb', (1.08, 1.15)) for k in range(4)},
    'leg_skin': {},
    'foot': {k: ('foot', 'box', 1.0) for k in range(4)},
}


def alpha_geom(a):
    ys, xs = np.nonzero(a > 40)
    if len(xs) < 5:
        return None
    pts = np.stack([xs, ys], 1).astype(float)
    c = pts.mean(0)
    cov = np.cov((pts - c).T)
    w, v = np.linalg.eigh(cov)
    ax = v[:, 1]
    proj = (pts - c) @ ax
    minor = (pts - c) @ np.array([-ax[1], ax[0]])
    return dict(c=c, ax=ax, major=proj.max() - proj.min(), minor=minor.max() - minor.min(), bbox=(xs.min(), ys.min(), xs.max() + 1, ys.max() + 1), pmin=proj.min(), pmax=proj.max())


def vanilla_frame_img(bld, atlas, sym, fn):
    W, H = atlas.size
    for f in bld[sym]:
        if f['fn'] == fn:
            u1, v1, u2, v2 = f['uv']
            return f, atlas.crop((round(u1 * W), round(v1 * H), round(u2 * W), round(v2 * H))).resize((round(f['w']), round(f['h'])))
    return None, None


def place(part, mode, k, vf, vimg):
    """返回一张和原版帧同中心的大画布，把她的部件按原版帧的位置 / 角度 / 大小放进去。"""
    w, h = round(vf['w']), round(vf['h'])
    S = int(max(w, h) * 3) + 40
    canvas = Image.new('RGBA', (S, S))
    off = ((S - w) / 2, (S - h) / 2)
    g = alpha_geom(np.asarray(vimg.getchannel('A')))
    if g is None:
        return canvas
    if mode == 'box':
        bx0, by0, bx1, by1 = g['bbox']
        bw, bh = bx1 - bx0, by1 - by0
        s = min(bw / part.width, bh / part.height) * k
        im = part.resize((max(1, round(part.width * s)), max(1, round(part.height * s))), Image.LANCZOS)
        cx, cy = (bx0 + bx1) / 2 + off[0], (by0 + by1) / 2 + off[1]
        canvas.alpha_composite(im, (round(cx - im.width / 2), round(cy - im.height / 2)))
        return canvas
    # axis：部件竖着画、上端是靠近关节的一头；原版那头离枢轴近
    pivot = np.array([w / 2 - vf['x'], h / 2 - vf['y']])
    ax = g['ax']
    if np.dot(g['c'] - pivot, ax) < 0:
        ax = -ax
    angle = math.degrees(math.atan2(ax[1], ax[0])) - 90   # 部件的「向下」转到 ax
    if mode in ('limb', 'cap'):
        kl, kw = k
        if mode == 'limb':
            # 长度、粗细分开对：粗细照原版（再粗一点，像复制人），长度两头各多出一截，关节处互相盖住
            L, Wd = g['major'] * kl, max(g['minor'], 22) * kw
            im = part.resize((max(1, round(Wd)), max(1, round(L))), Image.LANCZOS)
            top = g['c'] + ax * (-(L / 2))
        else:
            # 泡泡袖：肩膀那头的一团
            L, Wd = g['major'] * kl, max(g['minor'], 22) * kw
            L = min(L, Wd * 1.1)
            im = part.resize((max(1, round(Wd)), max(1, round(L))), Image.LANCZOS)
            top = g['c'] + ax * (-(g['major'] / 2)) - ax * (L * 0.12)
        D = int(math.hypot(im.width, im.height) * 2) + 4
        tmp = Image.new('RGBA', (D, D))
        tmp.alpha_composite(im, (D // 2 - im.width // 2, D // 2))
        tmp = tmp.rotate(-angle, resample=Image.BICUBIC, center=(D // 2, D // 2))
        sx, sy = top + np.array(off)
        canvas.alpha_composite(tmp, (round(sx - D // 2), round(sy - D // 2)))
        return canvas
    s = g['major'] / part.height
    if mode == 'axis_top':
        s = g['major'] * k / part.height * 1.0
        s = min(s, g['major'] / part.height)
    else:
        s *= k
    im = part.resize((max(1, round(part.width * s)), max(1, round(part.height * s))), Image.LANCZOS)
    # 绕上端中点旋转：先放进方形，再转
    D = int(math.hypot(im.width, im.height) * 2) + 4
    tmp = Image.new('RGBA', (D, D))
    tmp.alpha_composite(im, (D // 2 - im.width // 2, D // 2))      # 上端中点在 tmp 中心
    tmp = tmp.rotate(-angle, resample=Image.BICUBIC, center=(D // 2, D // 2))
    # 上端中点对准原版主轴的近端
    start = g['c'] + ax * (-(g['major'] / 2))
    sx, sy = start + np.array(off)
    canvas.alpha_composite(tmp, (round(sx - D // 2), round(sy - D // 2)))
    return canvas


def make_skin():
    db = build(os.path.join(V, 'body_comp_default_build.txt'))
    datlas = Image.open(os.path.join(V, 'body_comp_default_0.png'))
    skin = {}
    for sym, m in MAP.items():
        frames = []
        for f in db[sym]:
            if f['fn'] in m:
                pname, mode, k = m[f['fn']]
                vf, vimg = vanilla_frame_img(db, datlas, sym, f['fn'])
                can = place(PARTS[pname], mode, k, vf, vimg)
                frames.append(dict(fn=f['fn'], dur=f['dur'], x=f['x'], y=f['y'], w=can.width, h=can.height, img=can))
        skin[sym] = frames
    return skin, db, datlas


if __name__ == '__main__':
    skin, db, datlas = make_skin()
    # 部件一览
    names = list(PARTS)
    ims = [PARTS[n] for n in names]
    cols = 7
    cw, ch = 260, 300
    sheet = Image.new('RGBA', (cols * cw, ((len(ims) + cols - 1) // cols) * ch), (235, 235, 240, 255))
    for i, im in enumerate(ims):
        s = min((cw - 20) / im.width, (ch - 20) / im.height, 1)
        t = im.resize((max(1, int(im.width * s)), max(1, int(im.height * s))))
        sheet.alpha_composite(t, ((i % cols) * cw + (cw - t.width) // 2, (i // cols) * ch + (ch - t.height) // 2))
    sheet.save(os.path.join(OUT, 'parts-cut.png'))
    for n, im in PARTS.items():
        im.save(os.path.join(OUT, f'{n}.png'))
    print('ok', {k: len(v) for k, v in skin.items()})
