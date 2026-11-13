#!/bin/sh
# 截全屏并缩小。用法：shot.sh <name> [maxdim]
d="/Users/lucian/Projects/Large_Projects/desk-fish/tools/clips/work/rcplus/rig4work"
screencapture -x "$d/$1-full.png"
python3 -c "
from PIL import Image
im=Image.open('$d/$1-full.png'); im.thumbnail((${2:-1470},${2:-1470})); im.save('$d/$1.png'); print(im.size)"
