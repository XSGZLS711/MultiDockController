#!/bin/sh
# waitimg.sh [最长秒数]：每 10 秒截一次屏，对话区连续两次不变（且已过 20 秒）就当图出好了，立刻返回
d="$(cd "$(dirname "$0")" && pwd)"; max=${1:-240}; t=0; prev=""
while [ $t -lt $max ]; do
  sleep 10; t=$((t+10))
  screencapture -x "$d/w-now.png"
  h=$(python3 -c "
from PIL import Image
im=Image.open('$d/w-now.png').convert('L'); W,H=im.size
im=im.crop((int(W*0.3),int(H*0.08),W,int(H*0.88))).resize((64,48)); print(''.join('%x'%(p//16) for p in im.getdata()))" 2>/dev/null)
  [ -z "$h" ] && { prev=""; continue; }      # 截屏失败（如锁屏）不算稳定
  if [ $t -ge 20 ] && [ "$h" = "$prev" ]; then echo "图已稳定（${t} 秒）"; exit 0; fi
  prev="$h"
done
echo "等了 ${max} 秒还在变"; exit 1
