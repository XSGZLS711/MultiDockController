"""for every frame and both arms: gap between forearm wrist end and the hand, and shoulder offset.
wrist gap = distance (px at render scale) from the forearm silhouette's far end to the nearest opaque pixel of the hand (both hand layers)"""
import rig4 as R, numpy as np, sys
from scipy import ndimage as ndi
names = 'working_pre,working_loop_1,working_loop_5,working_loop_3,working_pst'.split(',')
rows = []; step = int(sys.argv[1]) if len(sys.argv) > 1 else 2
def amask(e, sk):
    from PIL import Image
    c = Image.new('RGBA', (R.CW, R.CH), (0, 0, 0, 0)); R.render(c, [(sk, None, [e])], scale=0.5 * R.S, origin=(164 * R.S, 293 * R.S)); return np.asarray(c)[..., 3] > 100
for n in names:
    for f in range(0, len(R.ia[n]), step):
        els = R.elements(n, f)
        if R.par('wrist_snap', 0): els = R.snap_hands(els, [e for e in els if e['sym'] == 'arm_upper'], [e for e in els if e['sym'] == 'arm_lower'])
        _u, lows, hands, hos = R.arm_chains(els)
        idx = {id(e): i for i, e in enumerate(els)}; ti = [i for i, e in enumerate(els) if e['sym'] == 'torso'][0]
        for u_, l_, h_ in zip(_u, lows, hands):
            sides = {idx[id(x)] < ti for x in (u_, l_, h_)}
            if len(sides) > 1: print('chain split by torso:', n, f)
        for j in range(min(len(lows), len(hands))):
            lo = lows[j]; ml = amask(lo, R.msk); mh = amask(hos[j] if j < len(hos) else hands[j], R.skin)
            if not ml.any() or not mh.any(): continue
            ex, ey = 164 * R.S + lo['m'][4] * 0.5 * R.S, 293 * R.S + lo['m'][5] * 0.5 * R.S   # elbow (forearm origin)
            ys, xs = np.nonzero(ml); d = (xs - ex) ** 2 + (ys - ey) ** 2; k = d.argmax(); wx, wy = xs[k], ys[k]
            dt = ndi.distance_transform_edt(~mh); gap = dt[wy, wx] / (0.5 * R.S)
            rows.append((round(float(gap), 1), n, f, j))
rows.sort(reverse=True)
for r in rows[:15]: print(r)
import json; json.dump(rows[:8], open('v14w/worst.json', 'w'))
print('frames>3 units:', sum(1 for r in rows if r[0] > 3), 'of', len(rows))
# width ratio upper/forearm (after the constant-width rebuild)
bad = []
for n in names:
    for f in range(0, len(R.ia[n]), 4):
        els = R.elements(n, f); u_, l_, h_, o_ = R.arm_chains(els)
        for j, (u, l) in enumerate(zip(u_, l_)):
            Mu, Ml = R._rmask(u), R._rmask(l)
            if R.par('even_arms', 0): Mu, Ml = R._even(u, l, Mu, Ml)
            def width(M):
                ys, xs = np.nonzero(M)
                if len(xs) < 10: return None
                dt = ndi.distance_transform_edt(M); return 2 * np.percentile(dt[M], 90)
            wu, wl = width(Mu), width(Ml)
            if wu and wl and not (0.85 <= wu / wl <= 1.15): bad.append((round(wu / wl, 2), n, f, j))
print('width ratio outside 0.85-1.15:', len(bad), sorted(bad)[:5], sorted(bad)[-5:])
