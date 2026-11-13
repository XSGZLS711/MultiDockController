"""Tiny cut-out rig engine: parts with pivots in a parent hierarchy, sampled per frame, drawn with PIL.

Coordinates of parts and pivots are in master-image pixels (the 2048 px Seedream layers).
A pose is {part: (dx, dy, angle_deg, sx, sy)} relative to the rest pose; children follow parents.
"""
import math
import numpy as np
from PIL import Image

def T(x, y): return np.array([[1, 0, x], [0, 1, y], [0, 0, 1]], float)
def Sc(sx, sy=None): return np.array([[sx, 0, 0], [0, sx if sy is None else sy, 0], [0, 0, 1]], float)
def R(deg):
    a = math.radians(deg); c, s = math.cos(a), math.sin(a)
    return np.array([[c, -s, 0], [s, c, 0], [0, 0, 1]], float)

class Part:
    def __init__(self, name, image, pivot, parent=None, z=0, offset=(0, 0)):
        self.name, self.image, self.pivot, self.parent, self.z = name, image, pivot, parent, z
        self.offset = offset  # where the image's top-left sits in master coords

class Rig:
    def __init__(self):
        self.parts = {}
    def add(self, *a, **k):
        p = Part(*a, **k); self.parts[p.name] = p; return p
    def local(self, part, pose):
        dx, dy, ang, sx, sy = pose.get(part.name, (0, 0, 0, 1, 1))
        px, py = part.pivot
        return T(px + dx, py + dy) @ R(ang) @ Sc(sx, sy) @ T(-px, -py)
    def world(self, part, pose):
        m = self.local(part, pose)
        if part.parent:
            m = self.world(self.parts[part.parent], pose) @ m
        return m
    def draw(self, canvas, view, pose, hidden=(), only=None):
        """view: 3x3 master->canvas. Draws parts in z order."""
        for p in sorted(self.parts.values(), key=lambda q: q.z):
            if p.name in hidden or (only and p.name not in only) or p.image is None:
                continue
            m = view @ self.world(p, pose) @ T(*p.offset)
            inv = np.linalg.inv(m)
            layer = p.image.transform(canvas.size, Image.AFFINE, tuple(inv[:2].flatten()), resample=Image.BICUBIC)
            canvas.alpha_composite(layer)
        return canvas

def crop_part(img, box):
    """Crop to box (or to the alpha bbox) and return (image, offset)."""
    box = box or img.getbbox()
    return img.crop(box), (box[0], box[1])
