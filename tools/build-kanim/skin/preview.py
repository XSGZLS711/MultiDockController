# 套好部件的啾啾在远程控制器里的离线预览
import sys, os, subprocess
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kanim_render import build, anim, render
import assemble as A

V = A.V
tb = build(os.path.join(V, 'remote_work_terminal_build.bytes'))
ta = anim(os.path.join(V, 'remote_work_terminal_anim.bytes'))
tatlas = Image.open(os.path.join(V, 'remote_work_terminal_0.png'))
ib = build(os.path.join(V, 'anim_interacts_remote_terminal_build.prefab'))
ia = anim(os.path.join(V, 'anim_interacts_remote_terminal_anim.prefab'))
iatlas = Image.open(os.path.join(V, 'anim_interacts_remote_terminal_0.png'))

skin, db, datlas = A.make_skin()
# 控制器操作动画自带的头盔、弹簧也转成图片帧，和她的部件合成一个 build
W, H = iatlas.size
merged = dict(skin)
for sym, frs in ib.items():
    out = []
    for f in frs:
        u1, v1, u2, v2 = f['uv']
        out.append(dict(f, img=iatlas.crop((round(u1 * W), round(v1 * H), round(u2 * W), round(v2 * H))).resize((max(1, round(f['w'])), max(1, round(f['h']))))))
    merged[sym] = out

# 头发：放在头的局部坐标里（和 snapto_headshape 用同一个变换）
hf, _ = A.vanilla_frame_img(db, datlas, 'snapto_headshape', 0)
HX, HY, HW, HH = hf['x'], hf['y'], hf['w'], hf['h']
head_top = HY - HH / 2


# 头部局部坐标（y 向下）：头顶 -140，眼睛上沿 -107.5（x -52..65）；原版前发的局部坐标比头的多 (6.2, -121)
HAIR_OFF = np.array([6.2, -121.0])
EYE_TOP, EYE_X0, EYE_X1 = -107.5, -52, 65


def hair_frame(im, cx, cy, trim_bangs=False):
    im = im.copy()
    if trim_bangs:
        # 刘海剪到眼睛上沿以上，免得挡眼睛；剪口补描边
        a = np.asarray(im).copy()
        ys = cy - im.height / 2 + np.arange(im.height)[:, None]
        xs = cx - im.width / 2 + np.arange(im.width)[None, :]
        cut = (ys > EYE_TOP - 4) & (xs > EYE_X0 - 10) & (xs < EYE_X1 + 10)
        a[cut] = 0
        # 剪完去掉碎渣：先腐蚀再膨胀透明度
        al = Image.fromarray(a[..., 3]).filter(ImageFilter.MinFilter(5)).filter(ImageFilter.MaxFilter(5))
        a[..., 3] = np.minimum(a[..., 3], np.asarray(al))
        im = A.add_outline(Image.fromarray(a), 3)
    return dict(fn=0, dur=1, x=cx, y=cy, w=im.width, h=im.height, img=im)


def scaled(part, width, height=None):
    h = height if height else part.height * width / part.width
    return part.resize((round(width), round(h)), Image.LANCZOS)


# 前发：缩到原版前发的占地（原版 snapto_hair 第 0 帧 178×128，中心在头部坐标 (-24, -130)），宽一点给两边的鳍
vh = [f for f in db['snapto_hair'] if f['fn'] == 0][0]
FX, FY = HX, vh['y'] + HAIR_OFF[1] + 22
FRONT = hair_frame(scaled(A.PARTS['hair_f'], vh['w'] * 1.48), FX, FY, trim_bangs=True)
FRONT_S = hair_frame(scaled(A.PARTS['hair_s'], vh['w'] * 1.2), FX + 6, FY, trim_bangs=True)
# 后发：收窄、缩短到大腿中间；背影用整块（带头顶），正面去掉头顶那截（头饰、鳍、发顶），只露出肩膀以下
BW, BL, BTOP = HW * 0.98, 320, head_top - 22
back_full = scaled(A.PARTS['hair_back'], BW, BL)
CROP = 0.30
back_low = back_full.crop((0, int(BL * CROP), back_full.width, back_full.height))
BACK = dict(fn=0, dur=1, x=HX, y=BTOP + BL / 2, w=back_full.width, h=back_full.height, img=back_full)
BACK_LOW = dict(fn=0, dur=1, x=HX, y=BTOP + BL * CROP + back_low.height / 2, w=back_low.width, h=back_low.height, img=back_low)
# ---- 第三轮：整颗头 ----
def face_box(im):
    a = np.asarray(im).astype(int)
    r, g, b, al = a[..., 0], a[..., 1], a[..., 2], a[..., 3]
    skin = (al > 200) & (r > 235) & (g > 215) & (b > 195) & (r - b > 12)
    ys, xs = np.nonzero(skin)
    return xs.min(), ys.min(), xs.max(), ys.max()


def whole_head(part, face_w=HW * 0.98, dx=0, dy=6, helmet=False):
    x0, y0, x1, y1 = face_box(part)
    s = face_w / (x1 - x0)
    im = part.resize((round(part.width * s), round(part.height * s)), Image.LANCZOS)
    fcx, fcy = (x0 + x1) / 2 * s, (y0 + y1) / 2 * s
    if helmet:
        # 头盔落下：头盔盖住的上半截（头饰、呆毛、鳍、刘海、眼睛）不画，只留脸下半、两边的头发
        a = np.asarray(im).copy()
        a[: int(fcy - 0.05 * (y1 - y0) * s)] = 0
        im = A.add_outline(Image.fromarray(a), 3)
    cx = HX + dx + (im.width / 2 - fcx)
    cy = HY + dy + (im.height / 2 - fcy)
    return dict(fn=0, dur=1, x=cx, y=cy, w=im.width, h=im.height, img=im)


def back_head(part, face_w=HW * 0.98, dy=6):
    # 背面没有脸：宽度按四分之三侧面那颗头的比例
    ref = A.PARTS['whead_34']
    x0, y0, x1, y1 = face_box(ref)
    s = face_w / (x1 - x0) * ref.width / part.width * 0.92
    im = part.resize((round(part.width * s), round(part.height * s)), Image.LANCZOS)
    return dict(fn=1, dur=1, x=HX, y=HY + dy - im.height * 0.08, w=im.width, h=im.height, img=im)


WHOLE = os.environ.get('RCPLUS_HEAD', 'whole') == 'whole'
if WHOLE:
    merged['snapto_headshape'] = [whole_head(A.PARTS['whead_34']), back_head(A.PARTS['whead_back'])]
    merged['her_head_helmet'] = [whole_head(A.PARTS['whead_34'], helmet=True)]
    merged.pop('snapto_eyes', None)
    merged.pop('snapto_mouth', None)

merged['her_hair'] = [FRONT]
merged['her_hair_s'] = [FRONT_S]
merged['her_back_hair'] = [BACK]
merged['her_back_low'] = [BACK_LOW]

HIDE_BODY = set()


def body_elements(name, i, helmet_up=False):
    els = [dict(e) for e in ia[name][min(i, len(ia[name]) - 1)] if e['a'] > 0]
    head = next((e for e in els if e['sym'] == 'snapto_headshape'), None)
    # 背影（这一帧没有眼睛）：长发盖在背上，画在头后面、身体前面；没有刘海
    back_view = head is not None and not any(e['sym'] == 'snapto_eyes' for e in els)
    out = []
    for e in els:
        s = e['sym']
        if s == 'snapto_hair' and WHOLE:
            continue
        if WHOLE and s == 'snapto_headshape' and not helmet_up and any(x['sym'] == 'helmet_int' for x in els):
            out.append(dict(e, sym='her_head_helmet', fr=0))
            continue
        if s == 'snapto_hair':
            if head and not back_view:
                out.append(dict(head, sym='her_hair_s' if e['fr'] == 1 else 'her_hair', fr=0))
            continue
        if helmet_up and s in ('helmet_int', 'spring2', 'helmet', 'spring'):
            continue
        if helmet_up and s == 'snapto_headshape' and not back_view and not WHOLE:
            out.append(dict(head, sym='her_hair', fr=0))
        if s in merged:
            out.append(e)
    if head and not back_view:
        out.append(dict(head, sym='her_back_low', fr=0))   # 最后 = 最靠后：后发跟着头，画在身体后面
    if head and back_view:
        # 背影：长发盖住后脑和整个背，只有最前面那只手 / 胳膊在头发前面
        k = 0
        while k < len(out) and out[k]['sym'] in ('hand_paint', 'cuff', 'arm_lower_sleeve', 'arm_lower', 'arm_sleeve', 'arm_upper'):
            k += 1
        if WHOLE:
            # 整颗头的背面已经画了后脑：长发接在头后面、背前面
            # 长发盖在背上：插在第一个身体部件（领口、上身、腰带、裙子）前面
            body = [j for j, x in enumerate(out) if x['sym'] in ('neck', 'torso', 'belt', 'skirt', 'pelvis')]
            k = min(body) if body else k
            out.insert(k, dict(head, sym='her_back_low', fr=0))
            # 后脑那颗头挪到长发前面，盖住长发上端的切口
            hk = [j for j, x in enumerate(out) if x['sym'] == 'snapto_headshape']
            if hk:
                h = out.pop(hk[-1])
                out.insert(k, h)
        else:
            out.insert(k, dict(head, sym='her_back_hair', fr=0))
    return out


SC = 0.5
CW, CH = 360, 340
ORG = (180, 325)


def frame(bname, i, helmet_up=False, label=None):
    c = Image.new('RGBA', (CW, CH), (60, 64, 72, 255))
    els = ta[bname][min(i, len(ta[bname]) - 1)]
    render(c, [(tb, tatlas, [e for e in els if e['sym'] != 'railing_fg'])], scale=SC, origin=ORG)
    render(c, [(merged, None, body_elements(bname, i, helmet_up))], scale=SC, origin=ORG)
    if not helmet_up:
        render(c, [(tb, tatlas, [e for e in els if e['sym'] == 'railing_fg'])], scale=SC, origin=ORG)
    else:
        # 头盔不落下的版本：控制器换成 working_pre 最后一帧的样子（头盔在上面），栏杆照画
        pass
    c = c.resize((CW * 2, CH * 2), Image.LANCZOS)
    if label:
        d = ImageDraw.Draw(c)
        d.text((14, 10), label, fill=(255, 255, 255), font=ImageFont.load_default(size=26))
    return c.convert('RGB')


def frame_helmet_up(lname, i, label):
    """工作循环的身体动作，但控制器停在头盔升起的样子（working_pre 第 20 帧那种），她的前发照常画。"""
    c = Image.new('RGBA', (CW, CH), (60, 64, 72, 255))
    bels = ta[lname][min(i, len(ta[lname]) - 1)]
    up = ta['off'][0]
    helmet = [e for e in up if e['sym'] in ('helmet', 'spring')]
    render(c, [(tb, tatlas, [e for e in bels if e['sym'] != 'railing_fg'] + helmet)], scale=SC, origin=ORG)
    render(c, [(merged, None, body_elements(lname, i, helmet_up=True))], scale=SC, origin=ORG)
    render(c, [(tb, tatlas, [e for e in bels if e['sym'] == 'railing_fg'])], scale=SC, origin=ORG)
    c = c.resize((CW * 2, CH * 2), Image.LANCZOS)
    ImageDraw.Draw(c).text((14, 10), label, fill=(255, 255, 255), font=ImageFont.load_default(size=26))
    return c.convert('RGB')


if __name__ == '__main__':
    outdir = sys.argv[1] if len(sys.argv) > 1 else A.OUT
    shots = [
        frame('working_pre', 18, label='working_pre: walking up'),
        frame('working_pre', 40, label='working_pre: at the console'),
        frame('working_loop_1', 30, label='working_loop_1 (helmet down)'),
        frame('working_loop_3', 40, label='working_loop_3 (helmet down)'),
        frame_helmet_up('working_loop_1', 30, 'loop_1, helmet left up'),
        frame('working_pst', 50, label='working_pst: going down'),
    ]
    cols = 3
    sheet = Image.new('RGB', (cols * CW * 2, 2 * CH * 2))
    for k, s in enumerate(shots):
        sheet.paste(s, ((k % cols) * CW * 2, (k // cols) * CH * 2))
    sheet.save(os.path.join(outdir, os.environ.get('RCPLUS_PREVIEW', 'assembled-preview.png')))
    if '--mp4' in sys.argv:
        tmp = '/tmp/asm'
        os.makedirs(tmp, exist_ok=True)
        for f in os.listdir(tmp):
            os.remove(os.path.join(tmp, f))
        n = 0
        for name in ['working_pre', 'working_loop_1', 'working_loop_2', 'working_pst']:
            for i in range(len(ta[name])):
                frame(name, i).save(f'{tmp}/{n:04d}.png'); n += 1
        subprocess.run(['ffmpeg', '-v', 'error', '-y', '-framerate', '30', '-i', f'{tmp}/%04d.png', '-vf', 'scale=540:-2', '-c:v', 'libx264', '-pix_fmt', 'yuv420p', '-crf', '26', os.path.join(outdir, os.environ.get('RCPLUS_LOOP', 'assembled-loop.mp4'))], check=True)
    print('done')
