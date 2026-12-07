"""Repaint small stray non-skin components (stray strokes, specks, hairline ticks) in the eye atlas with skin colour.
Usage: python remove_suiyue_eye_strays.py <in.png> <out.png> [max_area=3000] [r=170 g=174 b=166 -> skin r g b]
Only components that live on the skin (outside the big lash/sclera components) and are smaller than max_area are removed."""
import sys
import numpy as np
from PIL import Image
from scipy import ndimage as ndi
src, out = sys.argv[1], sys.argv[2]
max_area = int(sys.argv[3]) if len(sys.argv) > 3 else 3000
skin = np.array([196., 174., 166.])
im = np.array(Image.open(src).convert("RGBA")).astype(float)
d = np.abs(im[..., :3] - skin).sum(2)
mask = d > 30
mask[360:, :] = False
lab, n = ndi.label(mask, structure=np.ones((3, 3)))
sizes = ndi.sum(mask, lab, range(1, n + 1))
kill = np.zeros_like(mask)
for i, s in enumerate(sizes, 1):
    if s < max_area:
        kill |= lab == i
        print("remove", i, int(s))
kill = ndi.binary_dilation(kill, iterations=3)
# only repaint pixels that are not part of big components' core
big = np.isin(lab, [i for i, s in enumerate(sizes, 1) if s >= max_area])
kill &= ~ndi.binary_erosion(big, iterations=1) | ~big
kill &= ~big
im[kill, :3] = skin
Image.fromarray(im.astype(np.uint8)).save(out)
