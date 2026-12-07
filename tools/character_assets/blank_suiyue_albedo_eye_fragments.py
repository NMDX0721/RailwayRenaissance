"""Blank the leftover painted-eye fragments in the body albedo (they are unused by the real eye slot, but thin sliver triangles
stretch across them and render as black arcs / ticks above the eyes).
Usage: python blank_suiyue_albedo_eye_fragments.py <in.png> <out.png>
Boxes are (x0,y0,x1,y1) in the 4096 atlas, y down; filled with the measured face skin tone."""
import sys
import numpy as np
from PIL import Image
from scipy import ndimage as ndi
Image.MAX_IMAGE_PIXELS = None
src, out = sys.argv[1:3]
BOXES = [(1680, 0, 1860, 80), (940, 346, 1080, 422), (936, 420, 1060, 625), (922, 1250, 1032, 1428),
         (950, 308, 1024, 340), (1892, 450, 1994, 516),
         (3556, 796, 3810, 1012), (1972, 392, 2030, 470), (1736, 424, 1780, 448), (1842, 432, 1910, 524)]  # last two: the outer-corner liner tails (they render as blunt vertical bars)
im = np.array(Image.open(src).convert("RGB")).astype(float)
lum = im.mean(2)
m = np.zeros(lum.shape, bool)
for x0, y0, x1, y1 in BOXES: m[y0:y1, x0:x1] = True
# keep the left eyebrow stroke that lives inside one of the boxes (dark comp, centroid x < 3650)
bx0, by0, bx1, by1 = 3556, 796, 3810, 1012
sub = lum[by0:by1, bx0:bx1] < 150
lab, n = ndi.label(sub, structure=np.ones((3, 3)))
keep = np.zeros_like(m)
for i in range(1, n + 1):
    ys, xs = np.where(lab == i)
    if len(xs) >= 20 and xs.mean() + bx0 < 3650:
        keep[by0:by1, bx0:bx1] |= ndi.binary_dilation(lab == i, iterations=5)
m &= ~keep
fill = np.broadcast_to(np.array([195.8, 174., 166.]), im.shape)   # the face skin tone measured next to the eyes (a neighbour-average fill read as pale patches)
w = np.where(m[..., None], 1.0, ndi.gaussian_filter(m.astype(float), 1.5)[..., None])
res = im * (1 - w) + fill * w
Image.fromarray(np.clip(res + .5, 0, 255).astype(np.uint8)).save(out)
print("blanked px", int(m.sum()))
