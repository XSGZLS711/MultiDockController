"""arm closeups: crop around the torso at high zoom. az.py out.png name:f,..."""
import rig4 as R, sys
from PIL import Image, ImageDraw
spec = [(a.split(':')[0], int(a.split(':')[1])) for a in sys.argv[2].split(',')]; tiles = []
for n, f in spec:
    els = R.elements(n, f); t = [e for e in els if e['sym'] == 'torso'][0]['m']
    px, py = 164 * R.S + t[4] * 0.5 * R.S, 293 * R.S + t[5] * 0.5 * R.S
    c = R.frame(n, f).crop((int(px - 330), int(py - 330), int(px + 330), int(py + 170))).resize((594, 450), Image.LANCZOS)
    ImageDraw.Draw(c).text((6, 6), f'{n} {f}', fill='yellow'); tiles.append(c)
cols = 3; s = Image.new('RGB', (594 * cols, 450 * ((len(tiles) + cols - 1) // cols)))
for k, t in enumerate(tiles): s.paste(t.convert('RGB'), ((k % cols) * 594, (k // cols) * 450))
s.save(sys.argv[1]); print(s.size)
