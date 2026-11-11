"""Vanilla motion (numbers only) for the duplicant on the Remote Controller."""
import json, os, numpy as np
HERE = os.path.dirname(os.path.abspath(__file__))
D = json.load(open(os.path.join(HERE, '../vm/scratch/vanilla-motion/motion.json')))
DUPE = D['duplicant']['anims']; BLD = D['building']['anims']; SYM = D['symbols']
UPP = 1.96                      # units per building sprite pixel
ORIGIN = (164, 293)             # building origin in the sprite, px
def mat(e):
    return np.array([[e['a'], e['c'], e['tx']], [e['b'], e['d'], e['ty']], [0, 0, 1.0]])
def symframe(table, sym, fr):
    fs = SYM[table][sym]
    best = None
    for f in fs:
        if f['frame'] <= fr and (best is None or f['frame'] > best['frame']): best = f
    return best or fs[0]
def rect(table, e):
    f = symframe(table, e['symbol'], e['frame'])
    x0 = f['center_x'] - f['w'] / 2; y0 = f['center_y'] - f['h'] / 2
    pts = np.array([[x0, y0, 1], [x0 + f['w'], y0, 1], [x0 + f['w'], y0 + f['h'], 1], [x0, y0 + f['h'], 1]]).T
    return (mat(e) @ pts)[:2].T
