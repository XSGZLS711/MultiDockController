"""neck option tiles (head + upper body), crop anchored on the torso so all options line up: nopt.py out.png label name:f,..."""
import rig4 as R, sys
from PIL import Image, ImageDraw
spec = [(a.split(':')[0], int(a.split(':')[1])) for a in sys.argv[3].split(',')]; tiles = []
for n, f in spec:
    els = R.elements(n, f); t = [e for e in els if e['sym'] == 'torso'][0]['m']
    px, py = 164 * R.S + t[4] * 0.5 * R.S, 293 * R.S + t[5] * 0.5 * R.S
    c = R.frame(n, f).crop((int(px - 300), int(py - 560), int(px + 300), int(py + 40))).resize((420, 420), Image.LANCZOS)
    d = ImageDraw.Draw(c); d.rectangle((0, 0, 420, 22), fill='black'); d.text((6, 5), f'{sys.argv[2]}   {n} {f}', fill='yellow'); tiles.append(c)
s = Image.new('RGB', (420 * len(tiles), 420))
for k, t in enumerate(tiles): s.paste(t.convert('RGB'), (k * 420, 0))
s.save(sys.argv[1]); print(s.size)
