#!/usr/bin/env python3
"""把信标塔的部件图和动画数据写成游戏能直接读的 kanim（一张图集 + build + anim）。

  node build.mjs /tmp/relay/sym2 --scale 2
  node export.mjs /tmp/relay/anims.json
  python3 pack_relay.py /tmp/relay/sym2 /tmp/relay/anims.json ../../anim/assets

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


def main(symdir, animjson, dst):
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

    # 建造菜单的图标：游戏从 build 里名叫 ui 的部件取第 0 帧当图标（不是播 ui 动画），所以把 ui 那一帧整个画成一张图。
    ui_src = [a for a in data['anims'] if a['name'] == 'ui'][0]['frames'][0]
    tmp = {n: [dict(fn=i, dur=1, img=imgs[where[(n, i)]], **frame_rect(f)) for i, f in enumerate(syms[n])] for n in names}
    cw, ch, ox, oy = 640, 960, 320, 860
    cv = KR.render(Image.new('RGBA', (cw, ch), (0, 0, 0, 0)), [(tmp, None, convert(ui_src)['els'])], scale=1.0, origin=(ox, oy))
    x0, y0, x1, y1 = cv.getbbox()
    ui_img = cv.crop((x0, y0, x1, y1))
    ui_frame = dict(fn=0, dur=1, x=(x0 + x1) / 2 - ox, y=(y0 + y1) / 2 - oy, w=float(x1 - x0), h=float(y1 - y0))
    imgs.append(ui_img)

    W, H, pos = pack([im.size for im in imgs])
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
    x, y = pos[-1]
    symbols.append(('ui', [dict(uv=(x / W, y / H, (x + ui_img.width) / W, (y + ui_img.height) / H), **ui_frame)]))
    names = names + ['ui']
    anims = []
    for a in data['anims']:
        if a['name'] == 'ui':
            f = ui_frame
            frames = [dict(box=(f['x'], f['y'], f['w'], f['h']), els=[dict(sym='ui', fr=0, a=1.0, m=(1.0, 0.0, 0.0, 1.0, 0.0, 0.0))])]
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
    main(*sys.argv[1:4])
