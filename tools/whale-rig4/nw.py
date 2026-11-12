"""neck closeups (head+shoulders) at high zoom: nn.py out.png name:f,..."""
import rig4 as R, sys
from PIL import Image, ImageDraw
spec = [(a.split(':')[0], int(a.split(':')[1])) for a in sys.argv[2].split(',')]; tiles = []
for n, f in spec:
    els = R.elements(n, f); hd = [e for e in els if e['sym'] == 'w_head'][0]['m']; nk = [e for e in els if e['sym'] == 'neck']
    cx, cy = (nk[0]['m'][4], nk[0]['m'][5]) if nk else (hd[4], hd[5])
    px, py = 164 * R.S + cx * 0.5 * R.S, 293 * R.S + cy * 0.5 * R.S
    t = R.frame(n, f).crop((int(px - 280), int(py - 400), int(px + 280), int(py + 240))).resize((440, 503), Image.LANCZOS)
    ImageDraw.Draw(t).text((6, 6), f'{n} {f}', fill='white'); tiles.append(t)
s = Image.new('RGB', (440 * len(tiles), 503))
for k, t in enumerate(tiles): s.paste(t.convert('RGB'), (k * 440, 0))
s.save(sys.argv[1]); print(s.size)
