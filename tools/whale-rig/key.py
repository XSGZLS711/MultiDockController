"""Green-screen keyer for the Seedream layers: RGB on flat green -> RGBA with despill."""
import sys
import numpy as np
from PIL import Image

def key_green(im, t0=18, t1=70):
    a = np.asarray(im.convert('RGB')).astype(np.float32)
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    green = g - np.maximum(r, b)
    alpha = 1.0 - np.clip((green - t0) / (t1 - t0), 0, 1)
    # despill: clamp green to the larger of red/blue where it dominates
    lim = np.maximum(r, b)
    g2 = np.where(g > lim, lim + (g - lim) * 0.0, g)
    out = np.dstack([r, g2, b, alpha * 255]).clip(0, 255).astype(np.uint8)
    return Image.fromarray(out, 'RGBA')

if __name__ == '__main__':
    key_green(Image.open(sys.argv[1])).save(sys.argv[2])
