"""Tint/define Suiyue's lips in the body albedo by 3D position (uses measure_suiyue_mouth_maps.py output).
Run: python paint_suiyue_lips.py <albedo.png> <mouthmap.npy> <out.png> [strength]"""
import sys
import numpy as np
from PIL import Image
src, mp, out = sys.argv[1:4]
S = float(sys.argv[4]) if len(sys.argv) > 4 else 1.0
a = np.array(Image.open(src).convert("RGB")).astype(np.float32)
m = np.load(mp)
ok = np.isfinite(m[..., 0])
x = np.nan_to_num(m[..., 0]); z = np.nan_to_num(m[..., 2]); y = np.nan_to_num(m[..., 1])
ZM = 1.4887            # mouth line height
W = 0.0200             # half width
u = np.clip(np.abs(x) / W, 0, 1.5)
# lip thickness profile: upper thinner with cupid's bow, lower fuller, both taper to corners
taper = np.clip(1 - u ** 2.2, 0, 1)
bow = 0.0008 * np.exp(-(x / 0.0045) ** 2) - 0.0005 * np.exp(-((np.abs(x) - 0.0045) / 0.003) ** 2)
up_h = 0.0028 * taper ** .7 + bow
lo_h = 0.0058 * taper ** .6
dz = z - ZM
upper = (dz >= 0) & (dz <= up_h)
lower = (dz < 0) & (-dz <= lo_h)
edge = 0.0004
def soft(d, h): return np.clip((h - d) / edge, 0, 1)
mask = np.where(dz >= 0, soft(dz, up_h), soft(-dz, lo_h)) * ok * (y < -0.05) * (np.abs(x) < W * 1.05)
mask = np.clip(mask, 0, 1)
# lip colour: coral-rose; lower slightly lighter/fuller with a soft highlight band
lipc = np.array([218, 134, 136], np.float32)
hi = np.exp(-(((-dz - lo_h * .45) / (lo_h * .22)) ** 2)) * (dz < 0) * np.exp(-(x / 0.009) ** 2)
base = np.where(mask[..., None] > 0, a, a)
tint = a * (1 - .8 * S * mask[..., None]) + lipc * (.8 * S * mask[..., None])
tint = tint + (hi * mask * 18 * S)[..., None] * np.array([1, .8, .8], np.float32)
# mouth line: thin darker rose line along dz~0
ln = np.exp(-(dz / 0.00032) ** 2) * ok * np.clip(1 - u ** 3, 0, 1) * (y < -0.05)
tint = tint * (1 - .42 * S * ln[..., None]) + np.array([150, 80, 84], np.float32) * (.42 * S * ln[..., None])
Image.fromarray(np.clip(tint, 0, 255).astype(np.uint8)).save(out)
print("painted", int((mask > .5).sum()), "lip texels")
