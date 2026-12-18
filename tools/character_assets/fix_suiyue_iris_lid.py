"""Replace the flat chord where the upper lash covers the top of each iris with a smooth lid arch,
and repaint the skin-toned wedge that appeared between lash and iris on the Base layer.

usage: python fix_suiyue_iris_lid.py <Suiyue_Eye_Base.png> <Suiyue_Eye_Iris.png> <out_Base.png>
"""
import sys
import numpy as np
from PIL import Image
from scipy.ndimage import distance_transform_edt, gaussian_filter

base_p, iris_p, out_p = sys.argv[1:4]
base = np.array(Image.open(base_p).convert("RGB")).astype(float) / 255
alpha = np.array(Image.open(iris_p).convert("RGBA"))[..., 3]
H, W = alpha.shape
LASH = np.array((.045, .042, .048))
lum = base @ np.array((.299, .587, .114))
yy, xx = np.mgrid[0:H, 0:W]
out = base.copy()
APEX = float(sys.argv[4]) if len(sys.argv) > 4 else .86      # fraction of the radius left visible above the centre
for x0, x1 in ((0, 512), (512, 1024)):
    sub = alpha[:, x0:x1] > 8
    ys, xs = np.where(sub)
    cx, cy = (xs.min() + xs.max()) / 2 + x0, (ys.min() + ys.max()) / 2
    R = (xs.max() - xs.min()) / 2
    print("tile", x0, "centre", cx, cy, "R", R)

    def lash_bottom(x):
        col = lum[:int(cy), int(x)] < .30
        # lowest dark pixel connected to the top of the column
        y = 0
        while y < len(col) and col[y]:
            y += 1
        return y
    xl, xr = cx - R - 5, cx + R + 5
    yl, yr = lash_bottom(xl), lash_bottom(xr)
    apex = cy - APEX * R
    # quadratic through (xl,yl) (cx,apex) (xr,yr)
    A = np.array([[xl * xl, xl, 1], [cx * cx, cx, 1], [xr * xr, xr, 1]])
    coef = np.linalg.solve(A, np.array([yl, apex, yr]))
    lid = coef[0] * xx * xx + coef[1] * xx + coef[2]
    # the lid never comes lower than the side points allow and never higher than the existing apex
    d = np.hypot(xx - cx, yy - cy)
    disc = np.clip((R + 3 - d) / 1.2, 0, 1)             # 1 inside the disc, soft edge
    disc[(xx < x0) | (xx >= x1)] = 0
    lash_a = np.clip((lid - yy) / 1.2 + .5, 0, 1) * disc
    # good sclera pixels inside the disc below the lid
    below = (yy > lid + 2) & (d < R + 3) & (xx >= x0) & (xx < x1)
    good = below & (lum > .6) & ((base[..., 2] - base[..., 0]) > .004)
    bad = below & ~good
    idx = distance_transform_edt(~good, return_distances=False, return_indices=True)
    filled = base[idx[0], idx[1]]
    filled = np.stack([gaussian_filter(filled[..., c], 1.5) for c in range(3)], -1)
    out = np.where((bad & (disc > .5))[..., None], filled, out)
    # the shader keeps the iris only where the base reads as bluish white; keep the whole disc area inside that
    inner = (d < R + 3) & (xx >= x0) & (xx < x1) & (yy > lid + 1)
    blue = np.maximum(out[..., 2], out[..., 0] + .034)
    out[..., 2] = np.where(inner & (lum > .55), blue, out[..., 2])
    out = out * (1 - lash_a[..., None]) + LASH * lash_a[..., None]
Image.fromarray(np.clip(out * 255 + .5, 0, 255).astype(np.uint8)).save(out_p)
