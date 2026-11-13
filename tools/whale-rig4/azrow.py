"""one row of torso-centred arm closeups. azrow.py out.png label mode(v|r) name:f,..."""
import rig4 as R, sys
from PIL import Image, ImageDraw
spec = [(a.split(':')[0], int(a.split(':')[1])) for a in sys.argv[4].split(',')]; tiles = []
if sys.argv[3] == 'v':
    sys.path.insert(0, '/Users/lucian/Projects/Large_Projects/desk-fish/tools/clips/work/rcplus/rig4work/rig4'); import vb
for n, f in spec:
    t = [e for e in R.ia[n][f] if e['sym'] == 'torso' and e['a'] > 0][0]['m']
    px, py = 164 * R.S + t[4] * 0.5 * R.S, 293 * R.S + t[5] * 0.5 * R.S
    im = vb.vframe(n, f) if sys.argv[3] == 'v' else R.frame(n, f)
    c = im.crop((int(px - 330), int(py - 360), int(px + 330), int(py + 140))).resize((330, 250), Image.LANCZOS)
    d = ImageDraw.Draw(c); d.rectangle((0, 0, 330, 16), fill='black'); d.text((4, 3), f'{sys.argv[2]}  {n[8:]} {f}', fill='yellow'); tiles.append(c)
s = Image.new('RGB', (330 * len(tiles), 250))
for k, t in enumerate(tiles): s.paste(t.convert('RGB'), (k * 330, 0))
s.save(sys.argv[1]); print(s.size)
