#!/bin/sh
# send.sh <prompt.txt> <shotname> [wait秒]：在当前聊天底部输入框贴提示词并发送，等完截屏
cd "$(dirname "$0")"
./front.sh || exit 1
osascript -l JavaScript click.js 850 905 >/dev/null; sleep 0.4
pbcopy < "$1"; ./paste.sh; sleep 1
./front.sh || exit 1
osascript -e 'tell application "System Events" to key code 36'
sleep ${3:-100}
./front.sh || exit 1
./shot.sh "$2"
