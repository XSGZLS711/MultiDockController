#!/bin/sh
# gen.sh <ref.png|-> <prompt.txt> <shotname> [最长等待秒]（每 10 秒查一次，图一稳定就截屏，不再固定长等）
cd "$(dirname "$0")"
K=~/Projects/Large_Projects/desk-fish/tools/clips/keyframes
./front.sh || exit 1
osascript -l JavaScript click.js 850 905 >/dev/null; sleep 0.5
if [ "$1" != "-" ]; then sh $K/clip-png.sh "$1" >/dev/null; ./paste.sh; sleep 5; fi
pbcopy < "$2"; ./paste.sh; sleep 1.5
./front.sh || exit 1
osascript -e 'tell application "System Events" to key code 36'
./waitimg.sh ${4:-240}
./front.sh || exit 1
osascript -l JavaScript click.js 906 831 >/dev/null; sleep 1.5
./shot.sh "$3"
