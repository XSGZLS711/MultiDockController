# 把预览里套好的部件导出成 scml（给 kanimal-SE 转成 rcplus_whale_parts_kanim），游戏里人偶用符号替换换上。
#
# 符号（rcw_ + 原版符号名），帧号和原版一样，这样替换后原版动画引用的帧号直接对得上：
#   rcw_snapto_headshape  0 = 四分之三侧面整颗头，1 = 背面
#   rcw_headhelmet        0 = 头盔落下时的头（去掉上半截），1 = 背面
#   rcw_neck / rcw_torso / rcw_pelvis / rcw_skirt / rcw_arm_upper / rcw_arm_sleeve / rcw_arm_lower / rcw_hand_paint / rcw_leg / rcw_foot
#   rcw_pelvis            0/1/2 = 正面时的长发（衬裙那层在身体最后面）；20/22 = 空
#   rcw_belt              20/22 = 背影时盖在背上的长发 + 后脑（腰带那层在背的前面）；0/1/2 = 空
#
# 长发不另做跟着头走的特效（同一层里两个物体谁前谁后没法不开游戏确认），而是借原版的绘制顺序：
# 衬裙（pelvis）在正面时是身体最后面一层，腰带（belt）在背影时盖在背上。代价是长发跟着腰走，不跟头：
# 头相对腰的位置取原版动画里的中位数（正面：头在腰上方 101.6、转 -12°；背影：右 18、上方 99.7、转 -19°）。
#
# 清晰度：图按 1 像素 = 1 个单位导出（原版部件是 2 个单位 1 像素，所以比原版细一倍）。
# kanimal 会把 scml 的 1 像素当成 2 个单位，转完用 patch_build.py 把 build 里的尺寸、位置减半。
import os, sys, json
import xml.etree.ElementTree as ET
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import preview as P

OUTDIR = sys.argv[1] if len(sys.argv) > 1 else 'parts/scml'
NAME = 'rcplus_whale_parts'
os.makedirs(OUTDIR, exist_ok=True)

BODY = ['neck', 'torso', 'skirt', 'arm_upper', 'arm_sleeve', 'arm_lower', 'hand_paint', 'leg', 'foot']


def tight(fr):
    """裁掉透明边，返回 (图, 中心 x, 中心 y)，单位是 kanim 单位，y 向下。"""
    im = fr['img']
    if im.width <= 2:
        return im, fr['x'], fr['y']
    bb = im.getchannel('A').point(lambda a: 255 if a > 8 else 0).getbbox()
    if not bb:
        return None
    x0, y0, x1, y1 = bb
    cx = fr['x'] + ((x0 + x1) / 2 - im.width / 2)
    cy = fr['y'] + ((y0 + y1) / 2 - im.height / 2)
    return im.crop(bb), cx, cy


def over_frame():
    """背影：后脑那颗头 + 长发合成一张（都在头部局部坐标里）。"""
    parts = [P.merged['her_back_low'][0], P.merged['snapto_headshape'][1]]   # 先画长发，再盖后脑
    boxes = []
    for f in parts:
        boxes.append((f['x'] - f['w'] / 2, f['y'] - f['h'] / 2, f['x'] + f['w'] / 2, f['y'] + f['h'] / 2))
    X0, Y0 = min(b[0] for b in boxes), min(b[1] for b in boxes)
    X1, Y1 = max(b[2] for b in boxes), max(b[3] for b in boxes)
    c = Image.new('RGBA', (round(X1 - X0), round(Y1 - Y0)))
    for f, b in zip(parts, boxes):
        c.alpha_composite(f['img'], (round(b[0] - X0), round(b[1] - Y0)))
    return dict(x=(X0 + X1) / 2, y=(Y0 + Y1) / 2, w=c.width, h=c.height, img=c)


frames = {}   # 符号 → [(帧号, 帧)]
frames['rcw_snapto_headshape'] = [(f['fn'], f) for f in P.merged['snapto_headshape']]
frames['rcw_headhelmet'] = [(0, P.merged['her_head_helmet'][0]), (1, P.merged['snapto_headshape'][1])]
for sym in BODY:
    frames['rcw_' + sym] = [(f['fn'], f) for f in P.merged[sym]]
import math
import numpy as np


def to_body(fr, tx, ty, deg):
    """头部局部坐标的一帧 → 腰（pelvis / belt）局部坐标：先绕头的原点转 deg，再平移 (tx, ty)。"""
    im = fr['img']
    # 图中心在头部坐标里是 (x, y)；旋转后图中心的新位置
    r = math.radians(deg)
    cx = math.cos(r) * fr['x'] - math.sin(r) * fr['y'] + tx
    cy = math.sin(r) * fr['x'] + math.cos(r) * fr['y'] + ty
    # 图像坐标 y 向下，正角度（顺时针）对应 PIL 的负角度
    rot = im.rotate(-deg, resample=Image.BICUBIC, expand=True)
    return dict(x=cx, y=cy, w=rot.width, h=rot.height, img=rot)


def shorten(fr, cut):
    """长发从下面截掉 cut 个单位（发尾的卷照样画在新的下沿：把整块纵向压短，而不是硬切）。"""
    im = fr['img']
    nh = max(1, round(im.height - cut))
    im2 = im.resize((im.width, nh), Image.LANCZOS)
    top = fr['y'] - im.height / 2
    return dict(fr, img=im2, h=nh, y=top + nh / 2)


# 长发挂在腰上，会盖住后面那条腿：缩到裙摆下沿附近，不再垂到大腿
HAIR_CUT = 60
FRONT_REL = (-2.1, -101.6, -12.0)
BACK_REL = (18.1, -99.7, -19.4)
hair_front = to_body(shorten(P.merged['her_back_low'][0], HAIR_CUT), *FRONT_REL)
hair_back = to_body(shorten(over_frame(), HAIR_CUT), *BACK_REL)
# 背影的后脑已经画在 hair_over 里（跟着腰），头部符号的背面那帧留空，免得一个头画两次、对不齐
# 「空」帧用一张 2×2、几乎全透明的图占位（缺帧时游戏会不会退回别的帧没把握，占位最稳）
_blank_img = Image.new('RGBA', (2, 2), (0, 0, 0, 1))
BLANK = dict(x=0, y=0, w=2, h=2, img=_blank_img)
frames['rcw_snapto_headshape'] = [(fn, (BLANK if fn == 1 else f)) for fn, f in frames['rcw_snapto_headshape']]
frames['rcw_headhelmet'] = [(fn, (BLANK if fn == 1 else f)) for fn, f in frames['rcw_headhelmet']]

frames['rcw_pelvis'] = [(fn, hair_front) for fn in (0, 1, 2)] + [(fn, BLANK) for fn in (20, 22)]
frames['rcw_belt'] = [(fn, BLANK) for fn in (0, 1, 2)] + [(fn, hair_back) for fn in (20, 22)]

root = ET.Element('spriter_data', scml_version='1.0', generator='rcplus-export-parts', generator_version='1')
folder = ET.SubElement(root, 'folder', id='0')
files = []   # (文件 id, 符号, 帧号, 位置)
fid = 0
for sym, lst in frames.items():
    for fn, fr in lst:
        t = tight(fr)
        if t is None:
            continue
        im, cx, cy = t
        im2 = im
        name = f'{sym}_{fn}.png'
        im2.save(os.path.join(OUTDIR, name))
        # 枢轴放在符号原点（0,0）：原点在图里的位置 = 图中心 - (cx, cy)，换成 0–1、y 从底边算
        w, h = im2.width, im2.height
        px = 0.5 - (cx / 2) / w
        py = 0.5 + (cy / 2) / h
        ET.SubElement(folder, 'file', id=str(fid), name=name, width=str(w), height=str(h), pivot_x=f'{px:.5f}', pivot_y=f'{py:.5f}')
        files.append((fid, sym, fn))
        fid += 1

entity = ET.SubElement(root, 'entity', id='0', name=NAME)


def add_anim(aid, name, fids):
    anim = ET.SubElement(entity, 'animation', id=str(aid), name=name, length='33', interval='33')
    ml = ET.SubElement(anim, 'mainline')
    key = ET.SubElement(ml, 'key', id='0', time='0')
    for z, f in enumerate(fids):
        ET.SubElement(key, 'object_ref', id=str(z), timeline=str(z), key='0', z_index=str(len(fids) - z))
    for z, f in enumerate(fids):
        sym = next(s for i, s, n in files if i == f)
        tl = ET.SubElement(anim, 'timeline', id=str(z), name=sym)
        k = ET.SubElement(tl, 'key', id='0', time='0', spin='0')
        ET.SubElement(k, 'object', folder='0', file=str(f), x='0', y='0', angle='0', scale_x='1', scale_y='1', a='1')


# 部件挂一个动画，保证 kanimal 把它们都打进 build（游戏里不播）
add_anim(0, 'parts', [i for i, s, n in files])

ET.indent(root)
ET.ElementTree(root).write(os.path.join(OUTDIR, f'{NAME}.scml'), encoding='utf-8', xml_declaration=True)
json.dump([(s, n) for i, s, n in files], open(os.path.join(OUTDIR, 'files.json'), 'w'))
print(NAME, len(files), 'frames,', len(frames), 'symbols')
