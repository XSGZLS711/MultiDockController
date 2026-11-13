#!/bin/sh
# 确认 ChatGPT 在最前，否则退出
f=$(osascript -e 'tell application "System Events" to get name of first process whose frontmost is true')
[ "$f" = "ChatGPT" ] || { osascript -e 'tell application "ChatGPT" to activate'; sleep 1; f=$(osascript -e 'tell application "System Events" to get name of first process whose frontmost is true'); }
[ "$f" = "ChatGPT" ] || { echo "最前的不是 ChatGPT 而是 $f"; exit 1; }
