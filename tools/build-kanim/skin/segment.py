# 把拆分图切成一块一块：从四边泛洪去白底，再按连通块分开
import sys, json, collections
import numpy as np
from PIL import Image, ImageDraw, ImageFont


def segment(path, outdir, tag):
    im = Image.open(path).convert('RGB'); W, H = im.size
    key = (255, 0, 255)
    work = im.copy()
    for seed in [(0, 0), (W - 1, 0), (0, H - 1), (W - 1, H - 1), (W // 2, 0), (W // 2, H - 1), (0, H // 2), (W - 1, H // 2)]:
        if work.getpixel(seed) != key:
            ImageDraw.floodfill(work, seed, key, thresh=40)
    a = np.asarray(work).astype(int)
    fg = ~((a[..., 0] == 255) & (a[..., 1] == 0) & (a[..., 2] == 255))
    s = 4; small = fg[::s, ::s]; h, w = small.shape
    lab = np.zeros((h, w), int); n = 0; boxes = []
    for y in range(h):
        for x in range(w):
            if small[y, x] and not lab[y, x]:
                n += 1; q = collections.deque([(y, x)]); lab[y, x] = n; ys = []; xs = []
                while q:
                    cy, cx = q.popleft(); ys.append(cy); xs.append(cx)
                    for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                        ny, nx = cy + dy, cx + dx
                        if 0 <= ny < h and 0 <= nx < w and small[ny, nx] and not lab[ny, nx]:
                            lab[ny, nx] = n; q.append((ny, nx))
                if len(ys) > 30:
                    boxes.append((n, max(0, min(xs) * s - s), max(0, min(ys) * s - s), min(W, (max(xs) + 2) * s), min(H, (max(ys) + 2) * s)))
    rgba = np.dstack([np.asarray(im), (fg * 255).astype(np.uint8)])
    out = []
    for i, (n, x0, y0, x1, y1) in enumerate(boxes):
        m = np.kron(lab == n, np.ones((s, s), bool))[:H, :W]
        mm = m[y0:y1, x0:x1]
        pad = np.zeros_like(mm)
        for dy in range(-s, s + 1):
            for dx in range(-s, s + 1):
                pad |= np.roll(np.roll(mm, dy, 0), dx, 1)
        sub = rgba[y0:y1, x0:x1].copy()
        sub[..., 3] = np.where(pad, sub[..., 3], 0)
        name = f'{tag}_{i:02d}.png'
        Image.fromarray(sub).save(f'{outdir}/{name}')
        out.append((name, x0, y0, x1 - x0, y1 - y0))
    return out, im


if __name__ == '__main__':
    allp = []
    for tag, path in [('s1', 'repo/docs/art-preview/parts/sheet-1.png'), ('s2', 'repo/docs/art-preview/parts/sheet-2.png'), ('s3', 'repo/docs/art-preview/parts/sheet-3.png'), ('s4', 'repo/docs/art-preview/parts/sheet-4.png')]:
        out, im = segment(path, 'parts/cut', tag)
        allp += out
        d = ImageDraw.Draw(im)
        for name, x, y, w, h in out:
            d.rectangle((x, y, x + w, y + h), outline=(255, 0, 0), width=3)
            d.text((x + 4, y + 4), name[3:5], fill=(255, 0, 0), font=ImageFont.load_default(size=40))
        im.resize((1024, 1024)).save(f'parts/{tag}-labels.png')
    json.dump(allp, open('parts/cut/index.json', 'w'), indent=0)
    print(len(allp), 'pieces')
