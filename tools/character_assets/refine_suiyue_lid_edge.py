"""Tidy the upper lid on the eye Base layer.
1. Skin-tone strip between the upper lash and the sclera (the pale 'notch' beside the lash tooth) -> sclera colour.
2. Grey anti-alias fringe along the lash underside inside the iris disc -> lash black (no thickening: only
   mixed pixels within 2 px of the lash that are not bluish white).
usage: python refine_suiyue_lid_edge.py <Base.png> <out.png>
"""
import sys
import numpy as np
from PIL import Image
from scipy import ndimage as ndi

src, out = sys.argv[1:3]
img = np.array(Image.open(src).convert("RGB")).astype(float) / 255
H, W, _ = img.shape
lum = img @ np.array((.299, .587, .114))
dark = lum < .30
bluish = (img[..., 2] - img[..., 0]) > .03
scl = (lum > .62) & bluish & ~dark
res = img.copy()
TILES = ((0, 512, 360, (274, 168.5), 140), (512, 1024, 336, (768, 156.5), 135))
yy, xx = np.mgrid[:H, :W]
for x0, x1, y1, (cx, cy), rad in TILES:
    region = np.zeros((H, W), bool); region[:y1, x0:x1] = True
    # 1. strip: non-dark, non-sclera, dark within 22 px above and sclera within 30 px below (same column)
    d_above = np.full((H, W), 999.)
    d_below = np.full((H, W), 999.)
    for x in range(x0, x1):
        col_d = dark[:, x]; col_s = scl[:, x]
        last = -999
        for y in range(y1):
            if col_d[y]: last = y
            d_above[y, x] = y - last
        nxt = 999 + y1
        for y in range(y1 - 1, -1, -1):
            if col_s[y]: nxt = y
            d_below[y, x] = nxt - y
    strip = region & ~dark & ~scl & (d_above <= 22) & (d_below <= 30) & (yy < cy + rad * .2)
    strip = ndi.binary_opening(strip, iterations=1)
    core = scl & region
    idx = ndi.distance_transform_edt(~core, return_distances=False, return_indices=True)
    fill = img[idx[0], idx[1]]
    fill = np.stack([ndi.gaussian_filter(fill[..., c], 2.0) for c in range(3)], -1)
    a = ndi.gaussian_filter(strip.astype(float), 1.0)[..., None]
    res = res * (1 - a) + fill * a
    # 2. grey fringe under the lash inside the iris disc
    disc = region & ((xx - cx) ** 2 + (yy - cy) ** 2 < (rad * 1.06) ** 2)
    near_dark = ndi.binary_dilation(dark, iterations=2)
    l2 = res @ np.array((.299, .587, .114))
    fringe = disc & near_dark & ~dark & (l2 < .80) & ((res[..., 2] - res[..., 0]) < .06)
    f = ndi.gaussian_filter(fringe.astype(float), .6)[..., None]
    res = res * (1 - f) + np.array((.04, .04, .04)) * f
Image.fromarray(np.clip(res * 255 + .5, 0, 255).astype(np.uint8)).save(out)
