"""Paint a lip height-field into the body normal map (tangent space) so the toon shader shows real lip form.
Height = two domes (upper 2.2 mm, lower 3.5 mm) in world x/z from the mouth position map; slope per texel = d(height)/d(texel) / metres-per-texel.
Run: python paint_suiyue_lip_normal.py <normal.png> <mouthmap.npy> <out.png> [gain=6]"""
import sys
import numpy as np
from PIL import Image
from scipy import ndimage as ndi
nin, mp, out = sys.argv[1:4]; G = float(sys.argv[4]) if len(sys.argv) > 4 else 6.0
im = Image.open(nin); rgb = np.array(im.convert("RGB")).astype(np.float32)
m = np.load(mp); ok = np.isfinite(m[..., 0])
dist, (iy, ix) = ndi.distance_transform_edt(~ok, return_indices=True)
ext = (~ok) & (dist <= 4); m = np.where(ext[..., None], m[iy, ix], m); ok = np.isfinite(m[..., 0])
x = np.nan_to_num(m[..., 0]); y = np.nan_to_num(m[..., 1]); z = np.nan_to_num(m[..., 2])
ZM, W = 1.4887, .0200
u = np.clip(np.abs(x) / W, 0, 1.5); taper = np.clip(1 - u ** 2.6, 0, 1)
bow = 0.0008 * np.exp(-(x / 0.0045) ** 2) - 0.0005 * np.exp(-((np.abs(x) - 0.0045) / 0.003) ** 2)
up_h = 0.0028 * taper ** .7 + bow; lo_h = 0.0058 * taper ** .6
dz = z - ZM
t = np.where(dz >= 0, dz / np.maximum(up_h, 1e-5), -dz / np.maximum(lo_h, 1e-5))
dome = np.clip(1 - t ** 2, 0, 1) ** 1.2
H = np.where(dz >= 0, .0022, .0035) * dome * taper ** .5
H = np.where(ok & (y < -0.0775 + 0.006 * np.minimum(u, 1.2) ** 2) & (np.abs(x) < W * 1.05), H, 0)
H = ndi.gaussian_filter(H, 2.0)
def d(a, axis):
    g = np.zeros_like(a); sl = [slice(None)] * 2
    if axis == 1: g[:, 1:-1] = (a[:, 2:] - a[:, :-2]) / 2
    else: g[1:-1, :] = (a[2:, :] - a[:-2, :]) / 2
    return g
dTx = np.linalg.norm(d(np.nan_to_num(m[..., 0]), 1)[..., None] * 0 + np.stack([d(np.nan_to_num(m[..., k]), 1) for k in range(3)], -1), axis=-1)
dTy = np.linalg.norm(np.stack([d(np.nan_to_num(m[..., k]), 0) for k in range(3)], -1), axis=-1)
dTx = np.maximum(ndi.median_filter(dTx, size=7), 2e-6); dTy = np.maximum(ndi.median_filter(dTy, size=7), 2e-6)
su = d(H, 1) / dTx; sv = -d(H, 0) / dTy           # +v is up the image
su = ndi.gaussian_filter(np.clip(su, -.8, .8), 1.5); sv = ndi.gaussian_filter(np.clip(sv, -.8, .8), 1.5)
n = np.stack([-G * su, -G * sv, np.ones_like(su)], -1); n /= np.linalg.norm(n, axis=-1, keepdims=True)
new = (n * .5 + .5) * 255
mask = np.clip(ndi.gaussian_filter(((H > 1e-5) & ok).astype(np.float32), 1.0), 0, 1)[..., None]
res = rgb * (1 - mask) + new * mask
o = res.astype(np.uint8)
if im.mode == "RGBA": o = np.dstack([o, np.array(im)[..., 3]])
Image.fromarray(o).save(out)
print("lip normal painted", int(mask.sum()))
