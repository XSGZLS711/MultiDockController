import rig4 as R, vb, sys
from PIL import Image, ImageDraw
spec = [int(x) for x in sys.argv[2].split(',')]; crop = tuple(int(v * R.S) for v in (70, 90, 240, 300)); ts = []
for f in spec:
    t = vb.vframe('working_pre', f).crop(crop); t = t.resize((t.width // 2, t.height // 2), Image.LANCZOS); ImageDraw.Draw(t).text((6, 6), f'vanilla  working_pre {f}', fill='white'); ts.append(t)
s = Image.new('RGB', (sum(t.width for t in ts), ts[0].height))
for k, t in enumerate(ts): s.paste(t.convert('RGB'), (k * t.width, 0))
s.save(sys.argv[1])
