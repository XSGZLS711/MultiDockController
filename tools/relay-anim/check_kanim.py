#!/usr/bin/env python3
"""离线核对：把 pack_relay.py 写出的 kanim 读回来画成一张图，和 sheet.mjs 画的同一批帧对着看（不进游戏就能发现图集、矩阵、叠放顺序出的错）。

  python3 check_kanim.py ../../anim/assets <out.png> on:0,working_loop:3,nosky:30,on_pst:20
"""
import sys, os
from PIL import Image, ImageDraw
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'build-kanim', 'skin'))
import kanim_render as KR
NAME = 'rcplus_signal_relay'

def main(assets, out, spec):
    d = os.path.join(assets, NAME)
    bld = KR.build(os.path.join(d, NAME + '_build.bytes'))
    anims = KR.anim(os.path.join(d, NAME + '_anim.bytes'))
    atlas = Image.open(os.path.join(d, NAME + '_0.png')).convert('RGBA')
    print('动画段：', ' '.join(f'{k}:{len(v)}' for k, v in anims.items()))
    cells = [(s.split(':')[0], int(s.split(':')[1])) for s in spec.split(',')]
    S, CW, CH = 1, 600, 800   # 动画单位：1 格 = 200
    sheet = Image.new('RGBA', (CW * S * len(cells), CH * S), (0x2b, 0x30, 0x40, 255))
    for i, (a, f) in enumerate(cells):
        cv = Image.new('RGBA', (CW * S, CH * S), (0x2b, 0x30, 0x40, 255))
        ImageDraw.Draw(cv).rectangle((0, 740 * S, CW * S, CH * S), fill=(0x1b, 0x1e, 0x28, 255))
        ImageDraw.Draw(cv).rectangle((100 * S, 140 * S, 500 * S, 740 * S), outline=(90, 96, 112, 255))   # 2×3 格
        KR.render(cv, [(bld, atlas, anims[a][f])], scale=S, origin=(300 * S, 740 * S))
        ImageDraw.Draw(cv).text((8, 8), f'{a} {f}（读回 kanim）', fill=(207, 214, 230, 255))
        sheet.paste(cv, (i * CW * S, 0))
    sheet.convert('RGB').save(out)

if __name__ == '__main__':
    main(*sys.argv[1:4])
