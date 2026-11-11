#!/usr/bin/env python3
"""
#18 原型：用 desk-fish 里现有的两张啾啾图拼一套帧（需要 Pillow）。
- work：写字图 write.png，3 帧上下轻微浮动当工作循环；
- eat ：喝茶图 tea.png 暂时代替「吃磁盘」（正式的帧以后用 AI 生成、给 Lucian 看过再换）。
缩到 175 像素高（控制器 3×3 格 ≈ 300 像素，她站在圆台中间、头盔下面，见 docs/art-preview/alignment.png）。
"""
import json, os, sys
from PIL import Image

HEIGHT = 175

def fit(src, dst):
    im = Image.open(src).convert('RGBA')
    im = im.crop(im.getbbox())
    w = round(im.width * HEIGHT / im.height)
    im.resize((w, HEIGHT), Image.LANCZOS).save(dst)

def main(art_src, out):
    os.makedirs(out, exist_ok=True)
    fit(os.path.join(art_src, 'write.png'), os.path.join(out, 'work.png'))
    fit(os.path.join(art_src, 'tea.png'), os.path.join(out, 'eat.png'))
    clips = {
        'name': 'rcplus_whale',
        'symbol': 'girl',
        'interval_ms': 33,
        'anchor': [36, 31],
        'clips': {
            'eat': [{'file': 'eat.png', 'ms': 600, 'dy': 0}, {'file': 'eat.png', 'ms': 400, 'dy': 3},
                    {'file': 'eat.png', 'ms': 600, 'dy': 0}, {'file': 'eat.png', 'ms': 400, 'dy': 3}],
            'work': [{'file': 'work.png', 'ms': 500, 'dy': 0}, {'file': 'work.png', 'ms': 500, 'dy': 2},
                     {'file': 'work.png', 'ms': 500, 'dy': 1}],
        },
    }
    json.dump(clips, open(os.path.join(out, 'clips.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=2)
    print('frames ->', out)

if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
