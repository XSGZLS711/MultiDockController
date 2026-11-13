"""Operating animation for the cut-out rig, rendered over the Remote Controller for review."""
import math, sys, subprocess, os
import numpy as np
from PIL import Image
import scene, whale_rig
from rigcore import T, Sc, R, Part
from scene import S, W, H, BG

FPS = 30
SC = 150 / 1775            # master px -> building px
FEET = (188, 247)          # building px
back, hel_img, front = scene.layers()

rig = whale_rig.load()
# helmet as a child of the head, in master units, flipped to face the way she faces.
# front = shell, visor, ear piece and cheek guards (drawn over her head); back = the dark inside (drawn behind it).
def _split_helmet(img):
    import numpy as np
    from PIL import ImageDraw
    k = S
    m = Image.new('L', img.size, 0)
    ImageDraw.Draw(m).polygon([(x * k, y * k) for x, y in [(35.5, 48.5), (79, 48.5), (79, 60), (75, 66.5), (41, 68.5), (36, 62)]], fill=255)
    m = np.asarray(m) > 0
    a = np.asarray(img).copy(); f = a.copy(); bk = a.copy()
    f[m] = 0; bk[~m] = 0
    return Image.fromarray(f, 'RGBA'), Image.fromarray(bk, 'RGBA')
_f, _b = _split_helmet(hel_img)
def _to_master(im):
    return im.resize((int(im.width / S / SC), int(im.height / S / SC)), Image.LANCZOS).transpose(Image.FLIP_LEFT_RIGHT)
hm, hmb = _to_master(_f), _to_master(_b)
VISOR_BOTTOM = 48.5 / SC                     # sprite row of the visor's lower edge, in master px
HEL_DOWN = (935 - hm.width // 2, 806 - VISOR_BOTTOM)   # top-left when worn: visor edge just under her eyes
rest_x = (scene.HELMET_BOX[0] - FEET[0]) / SC + 1020; rest_y = (scene.HELMET_BOX[1] - FEET[1]) / SC + 1960
HEL_UP = (rest_x, rest_y)
_piv = (HEL_DOWN[0] + hm.width / 2, HEL_DOWN[1] + hm.height)
rig.parts['helmet'] = Part('helmet', hm, _piv, parent='hair', z=9, offset=HEL_DOWN)
rig.parts['helmet_back'] = Part('helmet_back', hmb, _piv, parent='hair', z=-0.5, offset=HEL_DOWN)
# head variant worn under the helmet: nothing above the shell (headband top and ahoge are inside it)
_h = rig.parts['hair']
import numpy as _np
_arr = _np.asarray(_h.image).copy(); _cut = int(HEL_DOWN[1] + 45 - _h.offset[1]); _arr[:max(_cut, 0)] = 0
HAIR_FULL, HAIR_WORN = _h.image, Image.fromarray(_arr, 'RGBA')
HEAD_TOP = 185

VIEW = T(FEET[0] * S, FEET[1] * S) @ Sc(SC * S) @ T(-1020, -1960)
ease = lambda t: t * t * (3 - 2 * t)
clamp01 = lambda t: max(0.0, min(1.0, t))

def pulse(t, t0, down=0.10, hold=0.05, up=0.22):
    """0 -> 1 -> 0 key press shape starting at t0."""
    u = t - t0
    if u < 0: return 0.0
    if u < down: return ease(u / down)
    if u < down + hold: return 1.0
    if u < down + hold + up: return 1 - ease((u - down - hold) / up)
    return 0.0

LOOP = 3.0
NEAR_TAPS = (0.25, 1.15, 1.45, 2.35)
FAR_TAPS = (0.70, 1.90, 2.60)

def work_pose(t):
    """t in [0, LOOP): seamless loop."""
    w = 2 * math.pi * t / LOOP
    near = sum(pulse(t, k) for k in NEAR_TAPS); far = sum(pulse(t, k) for k in FAR_TAPS)
    nod = 0.9 * math.sin(w) + 0.5 * math.sin(2 * w + 1.0) + 1.2 * (near + far) * 0.5
    breath = 0.006 * math.sin(w)
    return {
        'body': (0, 0, 0.35 * math.sin(w + 0.6) - 0.8 * (near + far), 1, 1 + breath),
        'hair': (0, 0, nod, 1, 1),
        'arm_near': (0, 0, 3.0 - 14 * near + 0.6 * math.sin(w), 1, 1),
        'arm_far': (0, 0, -2.0 + 12 * far + 0.6 * math.sin(w + 2), 1, 1),
        'hair_low': (0, 0, -0.8 * (0.9 * math.sin(w - 0.9) + 0.5 * math.sin(2 * w + 0.1)) , 1, 1),
        'ahoge': (0, 0, 5 * math.sin(2 * w - 1.2), 1, 1),
    }

def helmet_pose(k, flip=1.0):
    """k: 0 = hanging at rest, 1 = worn. Offset relative to the worn position, in the head's frame."""
    k = ease(clamp01(k))
    return ((HEL_UP[0] - HEL_DOWN[0]) * (1 - k), (HEL_UP[1] - HEL_DOWN[1]) * (1 - k), 0, flip, 1)

def render(pose, hidden=(), helmet=True):
    im = Image.new('RGBA', (W * S, H * S), BG)
    im.alpha_composite(back)
    hid = set(hidden)
    pose = dict(pose); pose['helmet_back'] = pose.get('helmet', (0, 0, 0, 1, 1))
    hel_top = HEL_DOWN[1] + pose['helmet_back'][1]
    worn = hel_top > 50
    rig.parts["hair"].image = HAIR_WORN if worn else HAIR_FULL
    if worn: hid.add('ahoge')
    if not helmet: hid.update(('helmet', 'helmet_back'))
    if helmet:
        # spring from the ceiling mount to the helmet top
        m = VIEW @ rig.world(rig.parts['helmet'], pose)
        p = m @ np.array([HEL_DOWN[0] + hm.width / 2, HEL_DOWN[1] + 40, 1.0])
        scene.spring(im, 205 * S, 31 * S, p[1])
    alpha = pose.get('_alpha', 1.0)
    if alpha >= 0.999:
        rig.draw(im, VIEW, pose, hidden=hid)
    else:
        # helmet stays solid, she fades
        rig.draw(im, VIEW, pose, hidden=hid, only=('helmet_back',))
        g = Image.new('RGBA', im.size, (0, 0, 0, 0))
        rig.draw(g, VIEW, pose, hidden=hid | {'helmet', 'helmet_back'})
        a = g.getchannel('A').point(lambda v: int(v * alpha)); g.putalpha(a)
        im.alpha_composite(g)
        rig.draw(im, VIEW, pose, hidden=hid, only=('helmet',))
    im.alpha_composite(front)
    return im

def timeline():
    """Yield poses for: idle (helmet up) -> helmet turns and lowers -> 2 work loops -> helmet lifts -> idle."""
    frames = []
    def idle(t, arms=1.0):
        w = 2 * math.pi * t / LOOP
        return {'body': (0, 0, 0, 1, 1 + 0.006 * math.sin(w)), 'hair': (0, 0, 0.8 * math.sin(w), 1, 1),
                'hair_low': (0, 0, -0.7 * math.sin(w - 0.9), 1, 1), 'ahoge': (0, 0, 5 * math.sin(2 * w - 1.2), 1, 1),
                'arm_near': (0, 0, -62 * arms + 3.0 * (1 - arms), 1, 1), 'arm_far': (0, 0, -58 * arms - 1.5 * (1 - arms), 1, 1)}
    n = int(1.2 * FPS)
    for i in range(n):
        p = idle(i / FPS); p['helmet'] = helmet_pose(0, flip=-1.0)
        p['_alpha'] = clamp01(i / (0.35 * FPS))
        hid = () if 22 <= i < 26 else ('blink',)
        frames.append((p, hid))
    n = int(1.0 * FPS)
    for i in range(n):
        u = i / (n - 1)
        p = idle(1.2 + i / FPS, arms=1 - ease(clamp01((u - 0.35) / 0.65)))
        turn = clamp01(u / 0.3); flip = -1 + 2 * ease(turn)          # -1 (as in the building) -> +1 (facing her way)
        p['helmet'] = helmet_pose((u - 0.3) / 0.7, flip=flip if abs(flip) > 0.08 else 0.08)
        frames.append((p, ('blink',)))
    for i in range(int(2 * LOOP * FPS)):
        p = work_pose((i / FPS) % LOOP); p['helmet'] = helmet_pose(1)
        frames.append((p, ('blink',)))
    n = int(1.0 * FPS)
    for i in range(n):
        u = i / (n - 1)
        p = idle(i / FPS, arms=ease(clamp01(u / 0.6)))
        turn = clamp01((u - 0.7) / 0.3); flip = 1 - 2 * ease(turn)
        p['helmet'] = helmet_pose(1 - u / 0.7, flip=flip if abs(flip) > 0.08 else 0.08)
        frames.append((p, ('blink',)))
    n = int(0.6 * FPS)
    for i in range(n):
        p = idle(1.0 + i / FPS); p['helmet'] = helmet_pose(0, flip=-1.0)
        p['_alpha'] = clamp01((n - 1 - i) / (0.35 * FPS))
        frames.append((p, ('blink',)))
    return frames

if __name__ == '__main__':
    out = sys.argv[1] if len(sys.argv) > 1 else 'out'
    os.makedirs(out, exist_ok=True)
    fr = timeline()
    for i, (p, hid) in enumerate(fr):
        render(p, hidden=hid).convert('RGB').save(f'{out}/f{i:04d}.png')
    print(len(fr), 'frames')
