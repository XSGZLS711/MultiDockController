#!/usr/bin/env python3
"""把信标塔的部件图和动画数据写成游戏能直接读的 kanim（一张图集 + build + anim）。

  node build.mjs /tmp/relay/sym2 --scale 2
  node export.mjs /tmp/relay/anims.json
  node build.mjs /tmp/relay/symbp --scale 2 --blueprint
  python3 pack_relay.py /tmp/relay/sym2 /tmp/relay/anims.json ../../anim/assets /tmp/relay/symbp

和 whale-vec/pack_kanim.py 不同：这里是真正的「部件 + 变换」动画。build 里每个部件帧记自己的外框，
anim 里每个元素带仿射矩阵和透明度。坐标从画图用的（x 0..200，y 0..300，地面 y=300）挪到游戏用的
（原点在建筑底边正中，y 向下，1 格 = 200 个单位；原版贴图是每单位半个像素，这里每单位 1 个像素）。文件写法复用 whale-vec/pack_kanim.py（那边和 kanimal 做过读写往返核对）。
"""
import sys, os, json, struct
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'whale-vec'))
from pack_kanim import khash, kstr, write_build, pack, bleed
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'build-kanim', 'skin'))
import kanim_render as KR

NAME = 'rcplus_signal_relay'
OX, OY = 100.0, 300.0   # 画图坐标里建筑底边正中
K = 2.0                  # 画图 1 格 = 100，游戏里 1 格 = 200 个动画单位
# 建造菜单图标的大小。游戏摆图标用的是 ui 部件外框的宽高（动画单位）除以 4，和贴图有多少像素无关
# （Def.GetSpriteFromKAnimFile 按外框算 pixelsPerUnit，PlanBuildingToggle 再 SetNativeSize 后除以 4）。
# 原版图标的外框大多 230–300 个单位；塔是竖长的，取 380 高，格子里上下都留得出边。
UI_UNITS = 380
UI_H = 320               # 图标贴图的高（像素），只影响清晰度


def write_anim(anims, symbol_names, version=5):
    """anims: [(名字, 帧率, [帧])]，帧 = dict(box, els=[dict(sym, fr, m=(a, b, c, d, tx, ty), a)])，els 上面的在前。"""
    ne = sum(len(fr['els']) for _, _, frs in anims for fr in frs)
    nf = sum(len(frs) for _, _, frs in anims)
    out = [b'ANIM', struct.pack('<iiii', version, ne, nf, len(anims))]
    mx = 0
    for name, rate, frames in anims:
        out.append(kstr(name) + struct.pack('<ifi', khash(name), rate, len(frames)))
        for fr in frames:
            out.append(struct.pack('<4fi', *fr['box'], len(fr['els'])))
            mx = max(mx, len(fr['els']))
            for e in fr['els']:
                h = khash(e['sym'])
                # 符号、第几帧、文件夹、标志；颜色乘数按 a b g r 的顺序；矩阵；排序
                out.append(struct.pack('<4i4f6ff', h, e['fr'], h, 0, e['a'], 1.0, 1.0, 1.0, *e['m'], 0.0))
    names = [n for n, _, _ in anims] + list(symbol_names)
    out.append(struct.pack('<ii', mx, len(names)))
    for n in names:
        out.append(struct.pack('<i', khash(n)) + kstr(n))
    return b''.join(out)


def main(symdir, animjson, dst, bpdir=None):
    meta = json.load(open(os.path.join(symdir, 'symbols.json')))
    data = json.load(open(animjson))
    syms = meta['syms']
    # 只收动画里用到的部件帧
    used = {}
    for a in data['anims']:
        for fr in a['frames']:
            for e in fr:
                used.setdefault(e['sym'], set()).add(e['fr'])
    names = [n for n in syms if n in used]
    imgs, where = [], {}
    for n in names:
        for i, f in enumerate(syms[n]):
            where[(n, i)] = len(imgs)
            imgs.append(Image.open(os.path.join(symdir, f['file'])).convert('RGBA'))

    def convert(fr):
        """一帧的元素从画图坐标换成游戏坐标（原点挪到建筑底边正中、放大 K 倍），顺序翻成上面的在前；顺便算外框。"""
        els, xs, ys = [], [], []
        for e in fr:
            A, B, C, D, E, F = e['m']          # x' = A x + C y + E，y' = B x + D y + F（kanim 文件里也是这个顺序）
            tx = K * (A * OX + C * OY + E - OX)   # M' = T(-O) M T(O)，再整体乘 K
            ty = K * (B * OX + D * OY + F - OY)
            els.append(dict(sym=e['sym'], fr=e['fr'], a=float(e['a']), m=(A, B, C, D, tx, ty)))
            f = syms[e['sym']][e['fr']]
            for px, py in ((f['x'], f['y']), (f['x'] + f['w'], f['y']), (f['x'], f['y'] + f['h']), (f['x'] + f['w'], f['y'] + f['h'])):
                xs.append(K * (A * px + C * py + E - OX)); ys.append(K * (B * px + D * py + F - OY))
        box = ((min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2, max(xs) - min(xs), max(ys) - min(ys))
        return dict(box=box, els=els[::-1])

    def frame_rect(f):
        return dict(x=K * (f['x'] + f['w'] / 2 - OX), y=K * (f['y'] + f['h'] / 2 - OY), w=K * f['w'], h=K * f['h'])

    def flat(src, sheets=None):
        """把一帧整个画成一张图（裁掉透明边），返回 图、它在游戏坐标里的外框。"""
        sh = sheets or imgs
        tmp = {n: [dict(fn=i, dur=1, img=sh[where[(n, i)]], **frame_rect(f)) for i, f in enumerate(syms[n])] for n in names}
        cw, ch, ox, oy = 640, 960, 320, 860
        cv = KR.render(Image.new('RGBA', (cw, ch), (0, 0, 0, 0)), [(tmp, None, convert(src)['els'])], scale=1.0, origin=(ox, oy))
        x0, y0, x1, y1 = cv.getbbox()
        return cv.crop((x0, y0, x1, y1)), dict(fn=0, dur=1, x=(x0 + x1) / 2 - ox, y=(y0 + y1) / 2 - oy, w=float(x1 - x0), h=float(y1 - y0))

    one = lambda name: [a for a in data['anims'] if a['name'] == name][0]['frames'][0]
    # 建造菜单的图标：游戏从 build 里名叫 ui 的部件取第 0 帧当图标（不是播 ui 动画），所以把 ui 那一帧整个画成一张图，
    # 外框缩到 UI_UNITS 高（这才是游戏里图标的大小），贴图缩到 UI_H 高。
    ui_img, ui_frame = flat(one('ui'))
    k = UI_UNITS / ui_frame['h']
    print(f"ui 外框 {ui_frame['w']:.0f}x{ui_frame['h']:.0f} -> {ui_frame['w'] * k:.0f}x{UI_UNITS}")
    ui_frame = dict(ui_frame, x=ui_frame['x'] * k, y=ui_frame['y'] * k, w=ui_frame['w'] * k, h=ui_frame['h'] * k)
    ui_img = ui_img.resize((max(1, round(ui_img.width * UI_H / ui_img.height)), UI_H), Image.LANCZOS)
    # 放置预览 / 等待建造（place）：蓝图形态的白色线稿，同样画成一张图。
    bp = []
    for n in names:
        for i, f in enumerate(syms[n]):
            p = os.path.join(bpdir, f['file']) if bpdir else None
            bp.append(Image.open(p).convert('RGBA') if p and os.path.exists(p) else imgs[where[(n, i)]])
    place_img, place_frame = flat(one('place'), bp)
    # 蓝图部件是「黑底白线」（黑是为了让前面的部件挡住后面的线）。叠好以后把黑算成透明，只留白线，和原版的 place 一样。
    px = np.asarray(place_img).astype(np.float32)
    lum = px[..., :3].max(axis=2) / 255.0
    out = np.zeros_like(px); out[..., :3] = 248; out[..., 3] = px[..., 3] * lum
    place_img = Image.fromarray(out.round().astype(np.uint8), 'RGBA')
    flats = [('ui', ui_img, ui_frame), ('place', place_img, place_frame)]
    imgs += [im for _, im, _ in flats]

    W, H, pos = pack([im.size for im in imgs], widths=(1024, 2048, 4096))   # 不用 512 宽：会排成又窄又长的一条
    atlas = np.zeros((H, W, 4), np.uint8)
    for im, (x, y) in zip(imgs, pos):
        atlas[y:y + im.height, x:x + im.width] = np.asarray(im)
    atlas = bleed(atlas)
    symbols = []
    for n in names:
        frames = []
        for i, f in enumerate(syms[n]):
            x, y = pos[where[(n, i)]]
            frames.append(dict(fn=i, dur=1, uv=(x / W, y / H, (x + f['pw']) / W, (y + f['ph']) / H), **frame_rect(f)))
        symbols.append((n, frames))
    single = {}
    for k, (n, im, f) in enumerate(flats):
        x, y = pos[len(imgs) - len(flats) + k]
        symbols.append((n, [dict(uv=(x / W, y / H, (x + im.width) / W, (y + im.height) / H), **f)]))
        single[n] = f
    names = names + [n for n, _, _ in flats]
    anims = []
    for a in data['anims']:
        if a['name'] in single:
            f = single[a['name']]
            frames = [dict(box=(f['x'], f['y'], f['w'], f['h']), els=[dict(sym=a['name'], fr=0, a=1.0, m=(1.0, 0.0, 0.0, 1.0, 0.0, 0.0))])]
        else:
            frames = [convert(fr) for fr in a['frames']]
        anims.append((a['name'], float(data['fps']), frames))
    out = os.path.join(dst, NAME)
    os.makedirs(out, exist_ok=True)
    Image.fromarray(atlas).save(os.path.join(out, NAME + '_0.png'), optimize=True)
    open(os.path.join(out, NAME + '_build.bytes'), 'wb').write(write_build(NAME, symbols))
    open(os.path.join(out, NAME + '_anim.bytes'), 'wb').write(write_anim(anims, names))
    print(f'{NAME}: 图集 {W}x{H}  {len(names)} 个部件 {len(imgs)} 帧  ' + ' '.join(f'{n}:{len(f)}' for n, _, f in anims)
          + f'  png {os.path.getsize(os.path.join(out, NAME + "_0.png")) // 1024} KB')


if __name__ == '__main__':
    main(*sys.argv[1:5])
