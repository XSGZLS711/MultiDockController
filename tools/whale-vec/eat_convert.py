#!/usr/bin/env python3
"""把原版复制人在餐桌吃东西的动画（scratch/vanilla-motion-ref 分支的 eat.json）抽成 skeleton.json 那种精简格式。
用法：python3 eat_convert.py <eat.json> <输出 eat_skeleton.json>
输出不进仓库（来自游戏文件），和 skeleton.json 放在一起（WHALE_VEC_DATA）。
每帧每个元素 = [符号序号, 符号帧号, a, b, c, d, tx, ty]，按绘制顺序（第一个在最上面）；
另存每帧的嘴型、眼睛帧号和有没有鼓腮（snapto_cheek），rig 用它们换表情。"""
import json, sys
src, dst = sys.argv[1], sys.argv[2]
d = json.load(open(src))
SYMS = ['hand_paint', 'arm_lower', 'arm_upper', 'snapto_headshape', 'snapto_eyes', 'snapto_mouth', 'neck', 'skirt', 'torso', 'leg', 'helmet_int', 'spring2']
out = {'symbols': SYMS, 'anims': {}, 'face': {}}
for name in ('working_pre', 'working_loop', 'working_pst'):
    fr_out, face = [], []
    for fr in d['anims']['anim_eat_table'][name]:
        fr_out.append([[SYMS.index(e['symbol']), e['frame']] + [round(e[k], 4) for k in 'abcd'] + [round(e['tx'], 2), round(e['ty'], 2)] for e in fr if e['symbol'] in SYMS])
        g = lambda s: next((e['frame'] for e in fr if e['symbol'] == s), -1)
        face.append({'mouth': g('snapto_mouth'), 'eyes': g('snapto_eyes'), 'cheek': any(e['symbol'] == 'snapto_cheek' for e in fr)})
    key = name.replace('working', 'eat')
    out['anims'][key] = fr_out; out['face'][key] = face
json.dump(out, open(dst, 'w'), separators=(',', ':'))
print({k: len(v) for k, v in out['anims'].items()})
