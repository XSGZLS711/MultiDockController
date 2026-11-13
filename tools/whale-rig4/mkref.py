"""reference image for the v14 ChatGPT sheet: vanilla collar (neck 0/1), vanilla oblique back pose, her G13 figure"""
import rig4 as R, vb, sys
from PIL import Image, ImageDraw, ImageFont
W_, H_ = R.datlas.size
def sym(s, n, k):
    f = R.vf(s, n); u = f['uv']; im = R.datlas.crop((round(u[0]*W_), round(u[1]*H_), round(u[2]*W_), round(u[3]*H_)))
    return im.resize((round(f['w']*k), round(f['h']*k)), Image.LANCZOS)
def onwhite(im):
    b = Image.new('RGBA', im.size, (255,255,255,255)); b.alpha_composite(im); return b
def vfig(f, crop):
    els = [e for e in R.ia['working_pre'][f] if e['a'] > 0 and e['sym'] not in vb.VH and e['sym'] not in ('helmet_int','spring2')]
    im = Image.new('RGBA', (R.CW, R.CH), (0,0,0,0)); sk = vb.sk_default()
    vb.render(im, [(sk, None, els)], scale=0.5*R.S, origin=(164*R.S, 293*R.S)); bb = im.getbbox(); return onwhite(im.crop((bb[0]-20, bb[1]-20, bb[2]+20, bb[3]+20)))
C = Image.new('RGB', (2400, 1200), 'white'); d = ImageDraw.Draw(C)
try: font = ImageFont.truetype('/System/Library/Fonts/Helvetica.ttc', 44)
except Exception: font = None
def put(im, x, y, label):
    C.paste(im.convert('RGB'), (x, y)); d.text((x, y - 52), label, fill=(200, 0, 0), font=font)
g13 = Image.open('/Users/lucian/Projects/Large_Projects/desk-fish/tools/clips/work/rcplus/repo/docs/art-preview/rig3/G13-body34.png').convert('RGBA').crop((40, 70, 480, 840))
g13 = g13.resize((int(g13.width * 1.3), int(g13.height * 1.3)))
put(g13, 30, 80, 'A')
put(onwhite(sym('neck', 0, 4)), 640, 160, '1')
put(onwhite(sym('neck', 1, 4)), 640, 520, '2')
f2 = vfig(2, (100*R.S, 120*R.S, 200*R.S, 300*R.S)); f2 = f2.resize((int(f2.width*1000/f2.height*0.75), 750))
put(f2, 1080, 80, 'B')
f27 = vfig(27, (95*R.S, 50*R.S, 205*R.S, 250*R.S)); f27 = f27.resize((int(f27.width*1000/f27.height*0.75), 750))
put(f27, 1700, 80, 'C')
C.save(sys.argv[1]); print(C.size, f2.size, f27.size)
