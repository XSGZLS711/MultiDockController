"""Line-art segmentation: regions = connected areas enclosed by dark outlines."""
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as ndi

def regions(img, lum_thresh=75, min_alpha=128):
    a = np.asarray(img).astype(np.float32)
    lum = 0.299 * a[..., 0] + 0.587 * a[..., 1] + 0.114 * a[..., 2]
    inside = a[..., 3] >= min_alpha
    line = (lum < lum_thresh) & inside
    free = inside & ~line
    lab, n = ndi.label(free)
    return lab, n, line, inside

def grid_view(im, box, scale=2, step=50):
    c = im.crop(box); bg = Image.new('RGBA', c.size, (60, 64, 74, 255)); bg.alpha_composite(c.convert('RGBA'))
    bg = bg.resize((c.width * scale, c.height * scale), Image.NEAREST); dr = ImageDraw.Draw(bg)
    for x in range((box[0] // step + 1) * step, box[2], step):
        dr.line([((x - box[0]) * scale, 0), ((x - box[0]) * scale, bg.height)], fill=(255, 255, 255, 70)); dr.text(((x - box[0]) * scale + 2, 2), str(x), fill=(255, 255, 0))
    for y in range((box[1] // step + 1) * step, box[3], step):
        dr.line([(0, (y - box[1]) * scale), (bg.width, (y - box[1]) * scale)], fill=(255, 255, 255, 70)); dr.text((2, (y - box[1]) * scale + 2), str(y), fill=(255, 255, 0))
    return bg

def colorize(lab, n, line, seed=1):
    rng = np.random.RandomState(seed)
    pal = rng.randint(60, 255, size=(n + 1, 3)).astype(np.uint8); pal[0] = (0, 0, 0)
    rgb = pal[lab]; rgb[line] = (20, 20, 20)
    return Image.fromarray(np.dstack([rgb, np.full(lab.shape, 255, np.uint8)]), 'RGBA')
