"""啾啾's cut-out rig: parts, pivots, draw order and the operating animation."""
import math
from PIL import Image
from rigcore import Rig, crop_part

def load():
    rig = Rig()
    def add(name, pivot, parent, z):
        img, off = crop_part(Image.open(f'parts_{name}.png'), None)
        rig.add(name, img, pivot, parent=parent, z=z, offset=off)
    rig.add('root', None, (1020, 1960), parent=None, z=-1)       # feet
    add('body', (1020, 1960), 'root', 2)
    add('hair', (1035, 905), 'body', 0)                           # head + all hair, pivot at the neck
    add('hair_low', (1035, 930), 'hair', -0.2)                    # long hair below the shoulders, lags behind the head
    add('ahoge', (905, 192), 'hair', 0.5)
    add('blink', (1035, 905), 'hair', 1)
    add('arm_far', (885, 1090), 'body', 3)
    add('sleeve_l', (1020, 1960), 'body', 4)
    add('arm_near', (1180, 1092), 'body', 5)
    add('sleeve_r', (1020, 1960), 'body', 6)
    return rig
