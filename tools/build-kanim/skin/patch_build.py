# kanimal-SE 把 scml 的 1 像素当成 2 个 kanim 单位；export_parts.py 导出的图是 1 像素 = 1 单位，
# 所以转完把 build 里每一帧的位置和尺寸（x, y, w, h）乘 FACTOR（默认 0.5），屏幕上的大小回到原版那么大。
import struct, sys
path = sys.argv[1]
factor = float(sys.argv[2]) if len(sys.argv) > 2 else 0.5
b = bytearray(open(path, 'rb').read())
assert b[:4] == b'BILD'
o = 4
def i():
    global o
    v = struct.unpack_from('<i', b, o)[0]; o += 4; return v
ver = i(); ns = i(); nf = i(); n = i(); o += n
for _ in range(ns):
    i()                     # hash
    if ver > 9:
        i()                 # path
    i(); i()                # color, flags
    for _ in range(i()):
        i(); i(); i()       # 帧号、时长、图集序号
        for k in range(4):  # x, y, w, h
            v = struct.unpack_from('<f', b, o)[0]
            struct.pack_into('<f', b, o, v * factor); o += 4
        o += 16             # uv
open(path, 'wb').write(b)
print('patched', path, 'x', factor)
