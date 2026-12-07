"""Repaint the grey-pink rim band around the sclera on the eye Base layer with clean skin.

The band (about 11 px outside the sclera mask) was lighter and greyer than the surrounding skin.
Lash (dark) pixels and the sclera itself are untouched.
usage: python clean_suiyue_sclera_rim.py <Suiyue_Eye_Base.png> <out_Base.png> [band_px=11]
"""
import sys
import numpy as np
from PIL import Image
from scipy import ndimage as ndi

src, out = sys.argv[1:3]
band_px = float(sys.argv[3]) if len(sys.argv) > 3 else 11
img = np.array(Image.open(src).convert("RGB")).astype(float) / 255
H, W, _ = img.shape
lum = img @ np.array((.299, .587, .114))
dark = lum < .30
scl = (lum > .62) & ((img[..., 2] - img[..., 0]) > .03) & ~dark
res = img.copy()
for x0, x1, y1 in ((0, 512, 360), (512, 1024, 336)):
    m = np.zeros((H, W), bool); m[:y1, x0:x1] = scl[:y1, x0:x1]
    lab, n = ndi.label(m)
    m = lab == (1 + int(np.argmax(ndi.sum(m, lab, range(1, n + 1)))))
    m = ndi.binary_fill_holes(ndi.binary_closing(m, iterations=4))
    d = ndi.distance_transform_edt(~m)
    region = np.zeros((H, W), bool); region[:y1, x0:x1] = True
    ok = region & (d >= band_px + 3) & (d < band_px + 25) & ~dark & (lum > .45) & ((img[..., 0] - img[..., 2]) > .04)
    idx = ndi.distance_transform_edt(~ok, return_distances=False, return_indices=True)
    skin = img[idx[0], idx[1]]
    skin = np.stack([ndi.gaussian_filter(skin[..., c], 3.0) for c in range(3)], -1)
    w = np.clip((band_px + 2 - d) / 3.0, 0, 1)            # full inside the band, feathered at its outer edge
    w = w * region * ~m * ~dark
    res = res * (1 - w[..., None]) + skin * w[..., None]
Image.fromarray(np.clip(res * 255 + .5, 0, 255).astype(np.uint8)).save(out)
