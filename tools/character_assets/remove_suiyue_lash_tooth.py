"""Remove the black 'tadpole' strokes hanging from the upper lash onto the sclera (Base layer).
Thin dark parts (opening with a disc) inside the given boxes are repainted with sclera colour.
usage: python remove_suiyue_lash_tooth.py <Base.png> <out.png>
"""
import sys
import numpy as np
from PIL import Image
from scipy import ndimage as ndi

src, out = sys.argv[1:3]
img = np.array(Image.open(src).convert("RGB")).astype(float) / 255
H, W, _ = img.shape
lum = img @ np.array((.299, .587, .114))
dark = lum < .42
scl = (lum > .62) & ((img[..., 2] - img[..., 0]) > .03)
# (x_left, y_left, x_right, y_right): main lash underside before/after the tooth; dark pixels below that line go
LINES = [(135, 31, 180, 59), (862, 52, 890, 23)]
mask = np.zeros((H, W), bool)
for xl, yl, xr, yr in LINES:
    for x in range(xl + 3, xr):
        ly = yl + (yr - yl) * (x - xl) / (xr - xl)
        y0 = int(ly + 2)
        mask[y0:y0 + 80, x] = dark[y0:y0 + 80, x]
mask = ndi.binary_dilation(mask, iterations=3)
ok = scl & ~ndi.binary_dilation(mask, iterations=4)
idx = ndi.distance_transform_edt(~ok, return_distances=False, return_indices=True)
fill = img[idx[0], idx[1]]
fill = np.stack([ndi.gaussian_filter(fill[..., c], 2.0) for c in range(3)], -1)
a = ndi.gaussian_filter(mask.astype(float), 1.0)[..., None]
res = img * (1 - a) + fill * a
print("tooth pixels", int(mask.sum()))
Image.fromarray(np.clip(res * 255 + .5, 0, 255).astype(np.uint8)).save(out)
