#!/usr/bin/env python3
"""
把一组 PNG 帧拼成 Spriter 的 .scml，交给 kanimal-SE 转成游戏的 kanim。

输入（一个目录）：
    clips.json        动画定义，见下
    <帧图>.png        每张一帧，透明底，大小随意（同一个动画里最好一样大）

clips.json：
{
  "name": "rcplus_whale",            # kanim 名（游戏里是 <name>_kanim）
  "symbol": "girl",                  # 帧图在 kanim 里的符号名
  "interval_ms": 33,                 # 游戏 kanim 的帧间隔（30 fps）
  "anchor": [36, 31],                # 帧图「底边中点」放在建筑原点的哪里（像素，x 向右、y 向上；1 格 = 100 像素）
  "clips": {
    "eat":  [{"file": "eat_0.png", "ms": 500, "dy": 0, "pivot": [0.5, 0.03]}, ...],   # dy：这一帧上下挪几像素；pivot：可选，这张图的枢轴（0–1，y 从底边算），默认底边中点
    "work": [...]
  }
}

输出：<out>/<name>.scml + 帧图按 <symbol>_<n>.png 重新命名拷过去。只用 Python 标准库。
"""
import json, os, shutil, struct, sys
import xml.etree.ElementTree as ET


def png_size(path):
    with open(path, 'rb') as f:
        head = f.read(24)
    w, h = struct.unpack('>II', head[16:24])
    return w, h


def main(src, out):
    cfg = json.load(open(os.path.join(src, 'clips.json'), encoding='utf-8'))
    name, symbol = cfg['name'], cfg.get('symbol', 'frame')
    interval = int(cfg.get('interval_ms', 33))
    ax, ay = cfg.get('anchor', [0, 0])
    os.makedirs(out, exist_ok=True)

    # 所有用到的帧图 → 符号的第 n 帧
    files, index, pivots = [], {}, {}
    for clip in cfg['clips'].values():
        for fr in clip:
            if fr['file'] not in index:
                index[fr['file']] = len(files)
                files.append(fr['file'])
                pivots[fr['file']] = fr.get('pivot', [0.5, 0])

    root = ET.Element('spriter_data', scml_version='1.0', generator='rcplus-make-scml', generator_version='1')
    folder = ET.SubElement(root, 'folder', id='0')
    sizes = {}
    for i, fname in enumerate(files):
        w, h = png_size(os.path.join(src, fname))
        sizes[fname] = (w, h)
        new = f'{symbol}_{i}.png'
        shutil.copyfile(os.path.join(src, fname), os.path.join(out, new))
        # 枢轴默认在底边中点；帧图裁过边时由 clips.json 给出脚底的位置。anchor 就是枢轴放在哪
        px, py = pivots[fname]
        ET.SubElement(folder, 'file', id=str(i), name=new, width=str(w), height=str(h), pivot_x=str(px), pivot_y=str(py))
    entity = ET.SubElement(root, 'entity', id='0', name=name)

    for aid, (clip_name, frames) in enumerate(cfg['clips'].items()):
        ticks = []  # 每个时间点画哪一帧、偏移多少
        for fr in frames:
            n = max(1, round(fr.get('ms', interval) / interval))
            ticks += [(fr['file'], fr.get('dy', 0), fr.get('dx', 0))] * n
        anim = ET.SubElement(entity, 'animation', id=str(aid), name=clip_name,
                             length=str(len(ticks) * interval), interval=str(interval))
        mainline = ET.SubElement(anim, 'mainline')
        timeline = ET.Element('timeline', id='0', name=symbol)
        for t, (fname, dy, dx) in enumerate(ticks):
            key = ET.SubElement(mainline, 'key', id=str(t), time=str(t * interval))
            ET.SubElement(key, 'object_ref', id='0', timeline='0', key=str(t), z_index='0')
            tk = ET.SubElement(timeline, 'key', id=str(t), time=str(t * interval))
            ET.SubElement(tk, 'object', folder='0', file=str(index[fname]),
                          x=str(ax + dx), y=str(ay + dy), angle='0', scale_x='1', scale_y='1', a='1')
        anim.append(timeline)

    ET.indent(root)
    ET.ElementTree(root).write(os.path.join(out, f'{name}.scml'), encoding='utf-8', xml_declaration=True)
    print(f'{name}.scml: {len(files)} 帧图, 动画 {list(cfg["clips"])}')


if __name__ == '__main__':
    if len(sys.argv) != 3:
        sys.exit('用法: make_scml.py <帧目录> <输出目录>')
    main(sys.argv[1], sys.argv[2])
