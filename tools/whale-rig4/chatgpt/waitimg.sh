#!/bin/sh
# waitimg.sh [最长秒数]：每 10 秒截一次屏，对话区（避开右上角的桌面挂件）和上一次几乎一样（且已过 20 秒）就当图出好了，立刻返回
d="$(cd "$(dirname "$0")" && pwd)"; max=${1:-240}; t=0
rm -f "$d/w-prev.png"
while [ $t -lt $max ]; do
  sleep 10; t=$((t+10))
  screencapture -x "$d/w-now.png" || continue
  r=$(python3 - "$d" $t <<'PY' 2>/dev/null
import sys, os
from PIL import Image, ImageChops, ImageStat
d, t = sys.argv[1], int(sys.argv[2])
im = Image.open(d + '/w-now.png').convert('L'); W, H = im.size
im = im.crop((int(W * 0.32), int(H * 0.30), int(W * 0.76), int(H * 0.86))).resize((160, 120))
p = d + '/w-prev.png'; out = 'go'
if os.path.exists(p) and t >= 20 and ImageStat.Stat(ImageChops.difference(im, Image.open(p))).mean[0] < 1.0: out = 'stable'
im.save(p); print(out)
PY
)
  [ "$r" = "stable" ] && { echo "图已稳定（${t} 秒）"; exit 0; }
done
echo "等了 ${max} 秒还在变"; exit 1
