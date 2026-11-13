#!/usr/bin/env python3
"""离线核对：把 pack_kanim.py 写出的 kanim 再读回来画一遍，和预览逐帧比较（不进游戏就能发现拼图集、写文件、分层出的错）。

  node render.mjs frames <预览目录> --flow --scale 1 --nobg
  python3 check_kanim.py ../../anim/assets <预览目录> <原版数据目录> [对比图.png]

头盔和弹簧在游戏里是运行时换上的原版图，这里用数据目录里的 helmet_int_2.png / spring2_1.png 代替。
预览不画屏幕上的小鲸鱼（--nobg），所以屏幕那一块不比。
"""
import sys, os, json
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'build-kanim', 'skin'))
import kanim_render as KR
from pack_kanim import GROUPS, PREFIX

W, H, OX, OY = 294, 307, 164, 293
BG = (0x8a, 0x8f, 0x9c, 255)
# 原版头盔、弹簧在 symbol 里的外框（中心和大小，动画单位）
VAN = {'helmet_int': ('helmet_int_2.png', 3.2, -5.73, 249.0, 184.0), 'spring2': ('spring2_1.png', 0.02, 0.0, 68.0, 119.0)}
MON = (0, 60, 110, 190)   # 屏幕那块（预览画布上的像素范围 x0, y0, x1, y1），不参加比较


def draw(cv, bld, atlas, els):
    """自己画的两层（单位矩阵）按像素原样贴，免得重新取样把边缘抹糊了影响比较；头盔、弹簧带变换，交给 kanim_render。"""
    AW, AH = atlas.size
    for e in reversed(els):
        if e['sym'] in VAN:
            KR.render(cv, [(bld, atlas, [e])], scale=0.5, origin=(OX, OY))
            continue
        assert e['m'] == [1, 0, 0, 1, 0, 0], e
        fr = [x for x in bld[e['sym']] if x['fn'] == e['fr']][0]
        u1, v1, u2, v2 = fr['uv']
        crop = atlas.crop((round(u1 * AW), round(v1 * AH), round(u2 * AW), round(v2 * AH)))
        assert crop.size == (round(fr['w'] / 2), round(fr['h'] / 2)), (crop.size, fr)
        cv.alpha_composite(crop, (round((fr['x'] - fr['w'] / 2) / 2 + OX), round((fr['y'] - fr['h'] / 2) / 2 + OY)))

def main(assets, pv, data, sheet=None):
    tags = json.load(open(os.path.join(pv, 'tags.json')))
    seen, pv_of = {}, {}
    for gi, t in enumerate(tags):
        if not t:
            continue
        k = seen[t] = seen.get(t, -1) + 1
        if t == 'bye' and k >= 34:
            t, k = 'exit', k - 34
        elif t == 'exit':
            t, k = ('exit', k + 6) if k < 20 else ('exit_orb', k - 20)
        elif t == 'idle':
            t, k = ('idle_a', k) if k < 36 else ('idle_b', k - 36) if k < 78 else ('idle_c', k - 78) if k < 132 else ('idle_d', k - 132)
        pv_of[(t, k)] = gi
    worst, picks = [], []
    for g, names in GROUPS.items():
        d = os.path.join(assets, PREFIX + g)
        bld = KR.build(os.path.join(d, PREFIX + g + '_build.bytes'))
        anims = KR.anim(os.path.join(d, PREFIX + g + '_anim.bytes'))
        atlas = Image.open(os.path.join(d, PREFIX + g + '_0.png')).convert('RGBA')
        for s, (f, x, y, w, h) in VAN.items():
            if s in bld:
                img = Image.open(os.path.join(data, 'symbols', f)).convert('RGBA')
                bld[s] = [dict(fn=0, dur=99, x=x, y=y, w=w, h=h, img=img)]
        for t in names:
            for i, els in enumerate(anims[t]):
                if (t, i) not in pv_of or t in ('settle', 'helmet_off') and i >= 27:
                    continue
                cv = Image.new('RGBA', (W, H), BG)
                draw(cv, bld, atlas, els)
                ref = Image.open(os.path.join(pv, 'f%04d.png' % pv_of[(t, i)])).convert('RGBA')
                a, b = np.asarray(cv).astype(int)[..., :3], np.asarray(ref).astype(int)[..., :3]
                dif = np.abs(a - b).max(axis=2)
                dif[MON[1]:MON[3], MON[0]:MON[2]] = 0
                bad = int((dif > 24).sum())
                worst.append((bad, t, i))
                if i % 23 == 5 or bad > 2500:
                    picks.append((t, i, cv, ref, bad))
    worst.sort(reverse=True)
    print('比了 %d 帧；差得最多的：' % len(worst), worst[:8])
    by = {}
    for bad, t, i in worst:
        by.setdefault(t, []).append(bad)
    print('各段（帧数 / 中位数 / 最大）：', '  '.join('%s %d/%d/%d' % (t, len(v), sorted(v)[len(v) // 2], max(v)) for t, v in by.items()))
    print('差别超过 60 个像素的帧数：', sum(1 for w in worst if w[0] > 60))
    if sheet:
        n = len(picks); cols = 8; rows = (n + cols - 1) // cols
        out = Image.new('RGB', (cols * W * 2, rows * H), (30, 30, 30))
        for k, (t, i, cv, ref, bad) in enumerate(picks):
            x, y = (k % cols) * W * 2, (k // cols) * H
            out.paste(ref.convert('RGB'), (x, y)); out.paste(cv.convert('RGB'), (x + W, y))
        out.save(sheet)


if __name__ == '__main__':
    main(*sys.argv[1:])
