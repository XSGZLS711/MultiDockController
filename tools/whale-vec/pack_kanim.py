#!/usr/bin/env python3
"""把 render.mjs game 导出的逐帧图拼成图集，写成游戏能直接读的 kanim（build / anim / 图集）。

  node render.mjs game <帧目录> --scale 1
  python3 pack_kanim.py <帧目录> ../../anim/assets

每个 kanim 一张图集（mod 的多张图集按文件系统顺序对号，不同系统不保证，所以一个 kanim 只放一张）。
每帧是一整张画好的图：build 里一个 symbol 帧，位置直接记在 symbol 帧的外框里，anim 里的变换都是单位矩阵。
戴头盔的帧分两层（头盔下面 jj、头盔上面 jj_top），中间夹 helmet_int / spring2 两个占位 symbol：
运行时用 SymbolOverrideController 换成原版的头盔和弹簧（原版美术不进仓库）；换不上就是没有头盔，不会画错。

文件格式和 kanimal 写出来的一致（用仓库里旧的 rcplus_whale 做过读写往返核对）。
"""
import sys, os, json, struct, hashlib, shutil, subprocess
import numpy as np
from PIL import Image

PREFIX = 'rcplus_jiujiu_'
# kanim 名 → 里面有哪几段动画
GROUPS = {
    'idle_a': ['idle_breathe', 'idle_look', 'notice', 'fluff'],
    'idle_b': ['idle_hum', 'idle_wave'],
    'idle_c': ['idle_stretch', 'idle_doze'],
    'eat': ['eat'],
    'flow': ['wake', 'enter', 'bye', 'exit', 'exit_orb'],
    'work_a': ['helmet_on', 'helmet_off', 'loop_1'],
    'work_b': ['loop_2', 'loop_3'],
    'work_c': ['loop_4', 'loop_5'],
    'mon': ['settle', 'mon_sleep'],
}
BODY, TOP, HELMET, SPRING = 'jj', 'jj_top', 'helmet_int', 'spring2'
# 占位 symbol 的帧数要和原版一样多：覆盖时第 i 个目标帧对应源的第 i 帧
HELMET_FRAMES = [(0, 1), (1, 1), (2, 1)]   # (sourceFrameNum, duration)
SPRING_FRAMES = [(0, 2)]
FPS = 30.0
# 慢动作每两帧留一帧、按每秒 15 帧播（时长不变，图集小一半左右）。快的（「！」、甩头发、流程、干活）仍是 30 帧。
# WhaleGirlView.Clips 里的帧数仍按 30 帧计时长，不用跟着改。
HALF_RATE = {'idle_breathe', 'idle_look', 'idle_hum', 'idle_wave', 'idle_stretch', 'idle_doze', 'eat', 'mon_sleep'}
GAP = 2
MAXSIDE = 4096


RING_COLORS = 16   # 调色板里留给「边缘外一圈全透明像素」的颜色数
COLORS = 128       # 看得见的像素用多少种颜色
SMOOTH = {'flow', 'mon'}   # 这些 kanim 有柔光，压缩时保留抖动（见 quantize）


def quantize(png, atlas, smooth=False):
    """用 pngquant 把图集压成调色板 PNG（文件约小五分之四，肉眼看不出差别；游戏读进来照样是 RGBA，不省运行内存）。

    pngquant 会把所有全透明像素并成一种颜色，bleed() 抹进边缘外的颜色就没了，放大取样时边缘会泛出那种颜色。
    所以只让它用 COLORS 种颜色（不超过 256 - RING_COLORS），再把边缘外那一圈（alpha 0）的颜色聚成 RING_COLORS 种、
    作为 alpha 0 的调色板项补回去。没装 pngquant 就留无损的。
    """
    exe = shutil.which('pngquant')
    if not exe:
        print('  没有 pngquant，图集不压缩')
        return
    tmp = png + '.q.png'
    # 128 色、不抖动：比 240 色带抖动的文件小约两成，放大 3 倍和它基本分不出（2026-12-10 Lucian 看对比图选的）。
    # 抖动的噪点很难压；--quality 下限放到 0，不然色数少时 pngquant 会嫌质量不够直接不出图。
    # smooth：有大片柔光的图集（蓝光球、屏幕上的小鲸鱼）不抖动会出一圈一圈的色带，仍用 240 色带抖动。
    how = [str(256 - RING_COLORS), '--quality=70-100'] if smooth else [str(COLORS), '--quality=0-100', '--nofs']
    r = subprocess.run([exe, *how, '--speed', '1', '--strip', '--force', '--output', tmp, png])
    if r.returncode != 0:
        print(f'  pngquant 返回 {r.returncode}，保留无损图集')
        if os.path.exists(tmp):
            os.remove(tmp)
        return
    q = Image.open(tmp)
    assert q.mode == 'P'
    idx = np.array(q)
    pal = list(q.getpalette()[:3 * 256])
    n = (len(pal) // 3)
    trns = q.info.get('transparency', b'')
    alpha = list(trns) if isinstance(trns, (bytes, bytearray)) else [255] * n
    used = int(idx.max()) + 1
    pal, alpha = pal[:3 * used], (alpha + [255] * used)[:used]
    # 边缘外一圈：原图 alpha 0、但离不透明像素不超过 bleed 的圈数
    vis = atlas[..., 3] > 0
    near = vis.copy()
    for _ in range(2):
        g = near.copy()
        for dy in (-1, 0, 1):
            for dx in (-1, 0, 1):
                g |= np.roll(np.roll(near, dy, 0), dx, 1)
        near = g
    ring = near & ~vis
    rgb = atlas[ring][:, :3].astype(np.float32)
    if len(rgb):
        k = min(RING_COLORS, 256 - used, len(rgb))
        rng = np.random.default_rng(0)
        sample = rgb[rng.choice(len(rgb), min(len(rgb), 60000), replace=False)]
        cent = sample[rng.choice(len(sample), k, replace=False)]
        for _ in range(20):
            lab = np.argmin(((sample[:, None, :] - cent[None]) ** 2).sum(-1), 1)
            for j in range(k):
                if (lab == j).any():
                    cent[j] = sample[lab == j].mean(0)
        lab = np.concatenate([np.argmin(((rgb[i:i + 200000, None, :] - cent[None]) ** 2).sum(-1), 1)
                              for i in range(0, len(rgb), 200000)])
        base = used
        for c in cent:
            pal += [int(round(v)) for v in c]
            alpha.append(0)
        idx[ring] = (base + lab).astype(np.uint8)
    out = Image.fromarray(idx, 'P')
    out.putpalette(pal)
    out.save(png, optimize=True, transparency=bytes(alpha))
    os.remove(tmp)
    try:
        import oxipng   # pip install pyoxipng：无损再压约 5%，没装就跳过
        oxipng.optimize(png, level=6)
    except ImportError:
        print('  没有 pyoxipng，跳过无损再压')


def khash(s):
    h = 0
    for c in s.lower().encode():
        h = (c + (h << 6) + (h << 16) - h) & 0xFFFFFFFF
    return h - (1 << 32) if h & 0x80000000 else h


def kstr(s):
    b = s.encode()
    return struct.pack('<i', len(b)) + b


def write_build(name, symbols, version=10):
    """symbols: [(名字, [dict(fn, dur, img, x, y, w, h, uv)])]。x、y 是外框中心，w、h 是大小（动画单位，y 向下）。"""
    out = [b'BILD', struct.pack('<iii', version, len(symbols), sum(len(f) for _, f in symbols)), kstr(name)]
    for sname, frames in symbols:
        h = khash(sname)
        out.append(struct.pack('<iiiii', h, h, 0, 0, len(frames)))
        for f in frames:
            out.append(struct.pack('<iii4f4f', f['fn'], f['dur'], f.get('img', 0), f['x'], f['y'], f['w'], f['h'], *f['uv']))
    out.append(struct.pack('<i', len(symbols)))
    for sname, _ in symbols:
        out.append(struct.pack('<i', khash(sname)) + kstr(sname))
    return b''.join(out)


def write_anim(anims, symbol_names, version=5, counts=True):
    """anims: [(名字, 帧率, [帧])]，帧 = dict(box=(x, y, w, h), els=[dict(sym, fr, m=(a, b, c, d, tx, ty))])，els 上面的在前。"""
    ne = sum(len(fr['els']) for _, _, frs in anims for fr in frs)
    nf = sum(len(frs) for _, _, frs in anims)
    out = [b'ANIM', struct.pack('<iiii', version, ne if counts else 0, nf if counts else 0, len(anims))]
    mx = 0
    for name, rate, frames in anims:
        out.append(kstr(name) + struct.pack('<ifi', khash(name), rate, len(frames)))
        for fr in frames:
            out.append(struct.pack('<4fi', *fr['box'], len(fr['els'])))
            mx = max(mx, len(fr['els']))
            for e in fr['els']:
                h = khash(e['sym'])
                out.append(struct.pack('<4i4f6ff', h, e['fr'], h, 0, 1.0, 1.0, 1.0, 1.0, *e['m'], 0.0))
    names = [n for n, _, _ in anims] + list(symbol_names)
    out.append(struct.pack('<ii', mx, len(names)))
    for n in names:
        out.append(struct.pack('<i', khash(n)) + kstr(n))
    return b''.join(out)


def pack(sizes, widths=(512, 1024, 2048, 3072, 4096)):
    """货架式装箱。sizes: [(w, h)] → (W, H, [(x, y)])。挑总面积最小、两边都不超 MAXSIDE 的宽度。"""
    order = sorted(range(len(sizes)), key=lambda i: (-sizes[i][1], -sizes[i][0]))
    best = None
    for W in widths:
        if max(w for w, _ in sizes) + GAP * 2 > W:
            continue
        pos = [None] * len(sizes)
        x, y, row = GAP, GAP, 0
        for i in order:
            w, h = sizes[i]
            if x + w + GAP > W:
                x, y, row = GAP, y + row + GAP, 0
            pos[i] = (x, y)
            x += w + GAP
            row = max(row, h)
        H = y + row + GAP
        H += -H % 4
        if H <= MAXSIDE and (best is None or W * H < best[0] * best[1]):
            best = (W, H, pos)
    if best is None:
        raise SystemExit('一张图集装不下，把这组动画再拆开')
    return best


def bleed(a, rounds=2):
    """把边缘的颜色往全透明的像素里抹几圈（alpha 仍是 0），放大取样时边缘不发黑。"""
    rgb = a[..., :3].astype(np.float32)
    known = a[..., 3] > 0
    for _ in range(rounds):
        acc = np.zeros_like(rgb)
        cnt = np.zeros(known.shape, np.float32)
        for dy in (-1, 0, 1):
            for dx in (-1, 0, 1):
                if dx == 0 and dy == 0:
                    continue
                k = np.roll(np.roll(known, dy, 0), dx, 1)
                acc += np.roll(np.roll(rgb, dy, 0), dx, 1) * k[..., None]
                cnt += k
        new = (~known) & (cnt > 0)
        rgb[new] = acc[new] / cnt[new][:, None]
        known = known | new
    out = a.copy()
    out[..., :3] = np.clip(rgb + 0.5, 0, 255).astype(np.uint8)
    return out


def main(src, dst):
    meta = json.load(open(os.path.join(src, 'frames.json')))
    by_tag = {}
    for f in meta['frames']:
        by_tag.setdefault(f['tag'], []).append(f)
    used = [t for ts in GROUPS.values() for t in ts]
    assert sorted(used) == sorted(by_tag), (sorted(set(by_tag) - set(used)), sorted(set(used) - set(by_tag)))
    for t in HALF_RATE:
        by_tag[t] = by_tag[t][::2]
    total = 0
    for gname, tags in GROUPS.items():
        name = PREFIX + gname
        # 1. 收图、去重
        imgs, key2idx = [], {}
        def add(layer):
            im = Image.open(os.path.join(src, layer['file'])).convert('RGBA')
            key = hashlib.sha1(im.tobytes()).hexdigest() + '%dx%d' % im.size
            if key not in key2idx:
                key2idx[key] = len(imgs)
                imgs.append(im)
            return key2idx[key]
        refs = {}   # (tag, i, part) → 图号
        helmet = False
        for t in tags:
            for f in by_tag[t]:
                helmet = helmet or bool(f['helmet'])
                for part, layer in f['layers'].items():
                    refs[(t, f['i'], part)] = add(layer)
        # 2. 装箱、拼图集（左上角留一小块全透明的给占位 symbol 用）
        sizes = [im.size for im in imgs] + [(2, 2)]
        W, H, pos = pack(sizes)
        atlas = np.zeros((H, W, 4), np.uint8)
        for im, (x, y) in zip(imgs, pos):
            atlas[y:y + im.height, x:x + im.width] = np.asarray(im)
        blank = pos[-1]
        atlas = bleed(atlas)
        uv = lambda x, y, w, h: (x / W, y / H, (x + w) / W, (y + h) / H)
        # 3. build：身体层和头盔上面那层各一个 symbol，同一张图在不同位置出现要各占一帧（位置记在帧上）
        sym_frames = {BODY: [], TOP: []}
        frame_of = {}   # (part, 图号, 位置) → symbol 帧号
        def sym_frame(part, idx, layer):
            sname = BODY if part == 'below' else TOP
            key = (part, idx, round(layer['x'], 3), round(layer['y'], 3))
            if key not in frame_of:
                fr = sym_frames[sname]
                frame_of[key] = len(fr)
                x, y = pos[idx]
                fr.append(dict(fn=len(fr), dur=1, x=layer['x'] + layer['w'] / 2, y=layer['y'] + layer['h'] / 2, w=layer['w'], h=layer['h'],
                               uv=uv(x, y, layer['pw'], layer['ph'])))
            return sname, frame_of[key]
        ident = (1.0, 0.0, 0.0, 1.0, 0.0, 0.0)
        anims = []
        for t in tags:
            frames = []
            for f in by_tag[t]:
                els, boxes = [], []
                def el(part):
                    if part in f['layers']:
                        l = f['layers'][part]
                        s, k = sym_frame(part, refs[(t, f['i'], part)], l)
                        els.append(dict(sym=s, fr=k, m=ident))
                        boxes.append((l['x'], l['y'], l['x'] + l['w'], l['y'] + l['h']))
                el('above')
                if f['spring']:
                    els.append(dict(sym=SPRING, fr=f['spring']['frame'], m=f['spring']['m']))
                if f['helmet']:
                    els.append(dict(sym=HELMET, fr=f['helmet']['frame'], m=f['helmet']['m']))
                    tx, ty = f['helmet']['m'][4:]
                    boxes.append((tx - 110, ty - 110, tx + 110, ty + 110))
                el('below')
                if boxes:
                    x0, y0, x1, y1 = min(b[0] for b in boxes), min(b[1] for b in boxes), max(b[2] for b in boxes), max(b[3] for b in boxes)
                else:
                    x0 = y0 = x1 = y1 = 0
                frames.append(dict(box=((x0 + x1) / 2, (y0 + y1) / 2, x1 - x0, y1 - y0), els=els))
            anims.append((t, FPS / 2 if t in HALF_RATE else FPS, frames))
        symbols = [(BODY, sym_frames[BODY])]
        if sym_frames[TOP]:
            symbols.append((TOP, sym_frames[TOP]))
        if helmet:
            ph = lambda fn, dur: dict(fn=fn, dur=dur, x=0.0, y=0.0, w=2.0, h=2.0, uv=uv(blank[0], blank[1], 2, 2))
            symbols.append((HELMET, [ph(*x) for x in HELMET_FRAMES]))
            symbols.append((SPRING, [ph(*x) for x in SPRING_FRAMES]))
        out = os.path.join(dst, name)
        os.makedirs(out, exist_ok=True)
        png = os.path.join(out, name + '_0.png')
        Image.fromarray(atlas).save(png, optimize=True)
        quantize(png, atlas, smooth=gname in SMOOTH)
        open(os.path.join(out, name + '_build.bytes'), 'wb').write(write_build(name, symbols))
        open(os.path.join(out, name + '_anim.bytes'), 'wb').write(write_anim(anims, [s for s, _ in symbols]))
        kb = os.path.getsize(os.path.join(out, name + '_0.png')) // 1024
        total += W * H
        print(f'{name}: {W}x{H}  {len(imgs)} 张图  {sum(len(f) for _, f in symbols)} 个 symbol 帧  ' + ' '.join(f'{t}:{len(by_tag[t])}' + ('@15' if t in HALF_RATE else '') for t in tags) + f'  png {kb} KB')
    print('图集合计 %.1f M 像素' % (total / 1e6))


if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
