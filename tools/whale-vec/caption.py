#!/usr/bin/env python3
"""给 render.mjs frames 出的整段流程逐帧加上底部字幕条（字幕取自 caps.json），方便出预览视频。
用法：python3 caption.py <frames 目录> <输出目录> [字体文件]
然后：ffmpeg -framerate 30 -i <输出目录>/f%04d.png -c:v libx264 -pix_fmt yuv420p -crf 16 out.mp4"""
import json, os, sys
from PIL import Image, ImageDraw, ImageFont

src, dst = sys.argv[1], sys.argv[2]
font = ImageFont.truetype(sys.argv[3] if len(sys.argv) > 3 else '/usr/share/fonts/truetype/wqy/wqy-zenhei.ttc', 38)
caps = json.load(open(os.path.join(src, 'caps.json'), encoding='utf8'))
os.makedirs(dst, exist_ok=True)
BAR = 70
for i, cap in enumerate(caps):
    im = Image.open(os.path.join(src, 'f%04d.png' % i)).convert('RGB')
    w, h = im.size
    w2 = w - w % 2
    out = Image.new('RGB', (w2, h + BAR), (24, 26, 38))
    out.paste(im, (0, 0))
    d = ImageDraw.Draw(out)
    tw = d.textlength(cap, font=font)
    d.text(((w2 - tw) / 2, h + (BAR - 44) / 2), cap, font=font, fill=(240, 244, 255))
    out.save(os.path.join(dst, 'f%04d.png' % i))
print(len(caps), 'frames')
