#!/bin/sh
# grab.sh <x> <y> <out绝对路径>：右键图片 → 复制图像 → 存盘
cd "$(dirname "$0")"
./front.sh || exit 1
osascript -l JavaScript click.js $1 $2 right >/dev/null; sleep 1
osascript -l JavaScript click.js $(($1+42)) $(($2+59)) >/dev/null; sleep 4.5
./savecb.sh "$3"
