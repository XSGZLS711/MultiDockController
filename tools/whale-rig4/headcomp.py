"""Compose her head (blank head + eyes + mouth + hair) as ONE picture per expression, in G10 pixel space."""
import json, os
import numpy as np
from PIL import Image
K4 = '/private/tmp/claude-501/-Users-lucian-Projects-Large-Projects-desk-fish/5676120c-b500-4cea-a766-6af9a1096ad9/scratchpad/work/rig2/k4/'
G = Image.open(K4 + 'G10-head.png').convert('RGBA')
def cut(b, pad=3): return G.crop((b[0] - pad, b[1] - pad, b[2] + pad, b[3] + pad))
HEAD_F, HEAD_B = (52,168,281,387), (329,167,549,382)
HAIR_F, HAIR_B = (591,54,907,401), (933,76,1219,399)
EYES = {0: (48,509,266,583), 3: (337,517,562,582), 7: (632,513,854,581), 22: (917,509,1132,586)}
MOUTH = {0: (128,722,192,748), 2: (404,727,489,761), 8: (708,730,767,771), 37: (1005,733,1049,761)}
C = dict(W=420, H=440, head=(96, 190), hair_k=1.0, hair=(52, 78), eyes_k=0.62, eyes=(214, 318), mouth_k=0.42, mouth=(214, 366), worn_cut=120,
         hairb_k=1.0, headb=(100, 190), hairb=(67, 92))
if os.path.exists('head.json'): C.update(json.load(open('head.json')))
def sc(im, k): return im.resize((max(1, round(im.width * k)), max(1, round(im.height * k))), Image.LANCZOS)
def front(eyes=None, mouth=None, worn=False):
    c = Image.new('RGBA', (C['W'], C['H']), (0, 0, 0, 0))
    c.alpha_composite(cut(HEAD_F), tuple(C['head']))
    if eyes is not None:
        e = sc(cut(EYES[eyes]), C['eyes_k']); c.alpha_composite(e, (C['eyes'][0] - e.width // 2, C['eyes'][1] - e.height // 2))
    if mouth is not None:
        m = sc(cut(MOUTH[mouth]), C['mouth_k']); c.alpha_composite(m, (C['mouth'][0] - m.width // 2, C['mouth'][1] - m.height // 2))
    h = sc(cut(HAIR_F), C['hair_k'])
    if worn:
        a = np.asarray(h).copy(); a[:C['worn_cut']] = 0; h = Image.fromarray(a)
    c.alpha_composite(h, tuple(C['hair']))
    return c
def back():
    c = Image.new('RGBA', (C['W'], C['H']), (0, 0, 0, 0))
    c.alpha_composite(cut(HEAD_B), tuple(C['headb'])); c.alpha_composite(sc(cut(HAIR_B), C['hairb_k']), tuple(C['hairb'])); return c
if __name__ == '__main__':
    tiles = [front(0, 0), front(3, 2), front(7, 8), front(22, 37), front(None, 8, True), back()]
    s = Image.new('RGBA', (C['W'] * 6, C['H']), (70, 74, 90, 255))
    for k, t in enumerate(tiles): s.alpha_composite(t, (k * C['W'], 0))
    s.convert('RGB').save('heads.png')
