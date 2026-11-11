#!/usr/bin/env python3
"""#18：把即梦出的纯色背景视频帧抠成透明 PNG，按脚底对齐、缩放到游戏的帧尺寸，再写好 make_scml.py 要的 clips.json。

在一个工作目录里运行（需要 numpy、Pillow）：
    raw/eat1/001.png …   ← ffmpeg -i docs/art-preview/video/eat1-E1-E3.mp4 -vf fps=24 raw/eat1/%03d.png
    raw/eat2/001.png …   ← eat2-E3-E5.mp4（品红底）
    raw/work/001.png …   ← work-W1b-W1b.mp4（绿底）
    python3 <仓库>/tools/build-kanim/key_frames.py
输出 frames/*.png + frames/clips.json，接着跑 make_scml.py frames scml。
"""
import json, os, sys
import numpy as np
from PIL import Image

CANVAS = (200, 220)   # 单帧画布
FEET_Y = 214          # 脚底在画布里的 y（离底边 6 像素）
HEIGHT = 175          # 人物高度
CLIPS = {
    # 名字: (目录, 背景, 选哪些帧（0 起）)
    'eat1': ('raw/eat1', 'magenta', np.linspace(2, 117, 27).round().astype(int)),   # 首尾帧就是原关键图，颜色比视频里鲜艳，去掉免得闪
    'eat2': ('raw/eat2', 'magenta', np.linspace(4, 117, 27).round().astype(int)),   # 跳过和 eat1 末帧重复的开头，也不要原关键图那一帧
    'work': ('raw/work', 'green', np.linspace(3, 116, 30).round().astype(int)),     # 不取首尾（原关键图），循环在 116 → 3 之间接上
}

def color_match_ref():
    """参考色取「吃」第一段中间（第 60 帧）那一帧。"""
    rgba = key(np.asarray(Image.open('raw/eat1/061.png').convert('RGB')), 'magenta').astype(np.float32)
    m = rgba[..., 3] > 200
    return rgba[..., :3][m].mean(0)

def key(rgb, kind):
    a = rgb.astype(np.float32)
    border = np.concatenate([a[:10].reshape(-1, 3), a[-10:].reshape(-1, 3), a[:, :10].reshape(-1, 3), a[:, -10:].reshape(-1, 3)])
    bg = np.median(border, 0)
    d = np.sqrt(((a - bg) ** 2).sum(-1))
    alpha = np.clip((d - 45) / (110 - 45), 0, 1)
    out = a.copy()
    R, G, B = out[..., 0], out[..., 1], out[..., 2]
    edge = alpha < 0.999
    if kind == 'magenta':
        spill = np.minimum(R, B) - G
        m = (spill > 0) & (edge | (spill > 40))
        R[m] -= spill[m] * 0.85
        B[m] -= spill[m] * 0.85
    else:
        spill = G - np.maximum(R, B)
        m = (spill > 0) & (edge | (spill > 30))
        G[m] -= spill[m]
    out = np.clip(out, 0, 255)
    return np.dstack([out, alpha * 255]).astype(np.uint8)

REF = None  # 参考色（人物像素的平均颜色），三段都对齐到它，避免视频里色调慢慢漂移、段与段之间跳色

def color_match(rgba):
    """按人物像素的平均颜色整体平移到参考色（每个通道最多挪 30）。"""
    global REF
    a = rgba.astype(np.float32)
    m = a[..., 3] > 200
    if m.sum() < 100:
        return rgba
    mean = a[..., :3][m].mean(0)
    if REF is None:
        REF = mean
    shift = np.clip(REF - mean, -30, 30)
    a[..., :3] = np.clip(a[..., :3] + shift, 0, 255)
    return a.astype(np.uint8)

def main():
    global REF
    REF = color_match_ref()
    os.makedirs('frames', exist_ok=True)
    info = {}
    eat_transform = None
    for name, (src, kind, picks) in CLIPS.items():
        files = sorted(os.listdir(src))
        first = key(np.asarray(Image.open(os.path.join(src, files[picks[0]])).convert('RGB')), kind)
        ys, xs = np.nonzero(first[..., 3] > 128)
        top, bottom = ys.min(), ys.max()
        feet = ys > bottom - (bottom - top) * 0.12
        cx = xs[feet].mean()
        scale = HEIGHT / (bottom - top)
        if name == 'eat2' and eat_transform:
            scale, cx, bottom = eat_transform   # 两段吃连着播，用同一套缩放和位置，避免接缝处跳一下
        if name == 'eat1':
            eat_transform = (scale, cx, bottom)
        out_files = []
        for k, idx in enumerate(picks):
            rgba = color_match(key(np.asarray(Image.open(os.path.join(src, files[idx])).convert('RGB')), kind))
            im = Image.fromarray(rgba, 'RGBA')
            w, h = round(im.width * scale), round(im.height * scale)
            im = im.resize((w, h), Image.LANCZOS)
            canvas = Image.new('RGBA', CANVAS, (0, 0, 0, 0))
            ox = round(CANVAS[0] / 2 - cx * scale)
            oy = round(FEET_Y - bottom * scale)
            canvas.alpha_composite(im, (ox, oy)) if ox >= 0 and oy >= 0 else canvas.paste(im, (ox, oy), im)
            # 发光帧脚下有一圈淡粉色反光：脚底附近半透明的像素清掉
            arr = np.asarray(canvas).copy()
            band = arr[FEET_Y - 14:, :, 3]
            band[band < 180] = 0
            if kind == 'magenta':
                # 地上那圈粉色反光：脚附近偏粉、半透明的像素
                zone = arr[FEET_Y - 40:]
                r,g,b = (zone[..., i].astype(int) for i in range(3))
                pink = (r - g > 18) & (b - g > 5) & ((zone[..., 3] < 235) | (np.arange(zone.shape[0])[:, None] >= zone.shape[0] - 20))
                zone[..., 3][pink] = 0
            canvas = Image.fromarray(arr, 'RGBA')
            fn = f'{name}_{k:02d}.png'
            canvas.save(os.path.join('frames', fn))
            out_files.append(fn)
        info[name] = {'frames': out_files, 'scale': round(scale, 4), 'height_px': int(bottom - top)}
        print(name, len(out_files), 'scale', round(scale, 3), 'src height', bottom - top)
    json.dump(info, open('frames/info.json', 'w'), indent=1)
    # make_scml.py 的输入：吃每帧 83 毫秒（游戏按 33 毫秒一刻取整成 3 刻，实际约 10 帧/秒、5.3 秒），工作 6 帧/秒（每帧 166 毫秒，约 5 秒一圈）。
    # anchor：脚底在画布底边上方 6 像素，所以 y = 31 - 6。
    json.dump({
        'name': 'rcplus_whale', 'symbol': 'girl', 'interval_ms': 33, 'anchor': [36, 31 - (CANVAS[1] - FEET_Y)],
        'clips': {
            'eat': [{'file': f, 'ms': 83} for f in info['eat1']['frames'] + info['eat2']['frames']],
            'work': [{'file': f, 'ms': 166} for f in info['work']['frames']],
        },
    }, open('frames/clips.json', 'w'), indent=1)


main()
