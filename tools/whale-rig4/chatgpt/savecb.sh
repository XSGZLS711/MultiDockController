#!/bin/sh
# 把剪贴板图片存成 PNG：savecb.sh <绝对路径>
osascript -e "set png to (the clipboard as «class PNGf»)" -e "set f to open for access (POSIX file \"$1\") with write permission" -e "set eof f to 0" -e "write png to f" -e "close access f" && python3 -c "from PIL import Image; im=Image.open('$1'); print('$1', im.size, im.mode)"
