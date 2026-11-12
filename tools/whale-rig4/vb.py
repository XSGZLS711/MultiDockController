"""vanilla duplicant on the same canvas as rig4 frames (for back-view comparison)"""
import rig4 as R, sys
from PIL import Image, ImageDraw
from kanim_render import render
VH = {'snapto_goggles','snapto_hat','snapto_hat_hair','snapto_headfx','snapto_chest','snapto_pivot','snapto_prop','snapto_rgthand','snapto_neck','snapto_cheek','necklace','skirt'}
_SK = {}
def sk_default():
    if not _SK:
        sk = dict(R.db); sk.update({k: v for k, v in R.skin.items() if k in ('helmet_int', 'spring2')}); W_, H_ = R.datlas.size
        for s, frs in sk.items():
            _SK[s] = [dict(x) if 'img' in x else dict(x, img=R.datlas.crop((round(x['uv'][0]*W_), round(x['uv'][1]*H_), round(x['uv'][2]*W_), round(x['uv'][3]*H_)))) for x in frs]
    return _SK
def vframe(name, f):
    els = [e for e in R.ia[name][f] if e['a'] > 0 and e['sym'] not in VH]
    im = Image.new('RGBA', (R.CW, R.CH), (50, 54, 66, 255)); im.alpha_composite(R.BLD['bld_back_working'])
    render(im, [(sk_default(), None, els)], scale=0.5 * R.S, origin=(164 * R.S, 293 * R.S)); return im
if __name__ == '__main__':
    out = sys.argv[1]; fr = [int(x) for x in sys.argv[2].split(',')]; crop = (60, 100, 290, 307)
    rows = []
    for f in fr:
        t = vframe('working_pre', f).crop(tuple(int(v * R.S) for v in crop)); ImageDraw.Draw(t).text((8, 8), f'vanilla pre {f}', fill='white'); rows.append(t)
    w, h = rows[0].size; s = Image.new('RGB', (w * len(rows), h))
    for k, t in enumerate(rows): s.paste(t.convert('RGB'), (k * w, 0))
    s = s.resize((s.width // 3, s.height // 3)); s.save(out); print(s.size)
