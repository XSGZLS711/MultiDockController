"""strip.py out.png label name:f,... : fixed-crop strip of frames (for version comparisons)"""
import rig4 as R, sys
from PIL import Image, ImageDraw
spec = [(a.split(':')[0], int(a.split(':')[1])) for a in sys.argv[3].split(',')]; crop = tuple(int(v * R.S) for v in (70, 90, 240, 300))
ts = []
for n, f in spec:
    t = R.frame(n, f).crop(crop); t = t.resize((t.width // 2, t.height // 2), Image.LANCZOS); ImageDraw.Draw(t).text((6, 6), f'{sys.argv[2]}  {n} {f}', fill='white'); ts.append(t)
s = Image.new('RGB', (sum(t.width for t in ts), ts[0].height))
for k, t in enumerate(ts): s.paste(t.convert('RGB'), (k * t.width, 0))
s.save(sys.argv[1]); print(s.size)
