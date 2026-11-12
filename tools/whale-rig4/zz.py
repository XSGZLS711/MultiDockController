"""zoomed tiles of her alone: zz.py out.png name:f,... [tile_h]"""
import rig4 as R, sys
from PIL import Image, ImageDraw
spec = [(a.split(':')[0], int(a.split(':')[1])) for a in sys.argv[2].split(',')]; TH = int(sys.argv[3]) if len(sys.argv) > 3 else 520
tiles = []
for n, f in spec:
    fg = R.frame(n, f, bg=False); bb = fg.getbbox(); im = R.frame(n, f)
    c = im.crop((bb[0] - 20, bb[1] - 20, bb[2] + 20, bb[3] + 20)); c = c.resize((int(c.width * TH / c.height), TH), Image.LANCZOS)
    ImageDraw.Draw(c).text((6, 6), f'{n} {f}', fill='white'); tiles.append(c)
W = sum(t.width for t in tiles); s = Image.new('RGB', (W, TH)); x = 0
for t in tiles: s.paste(t.convert('RGB'), (x, 0)); x += t.width
s.save(sys.argv[1]); print(s.size)
