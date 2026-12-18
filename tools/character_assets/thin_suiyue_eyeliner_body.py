"""Thin the eyeliner painted on the body albedo around the eye slot: ink farther than T from the slot edge becomes skin.

usage: python thin_suiyue_eyeliner_body.py <albedo_in.png> <eyeliner_dist.npy> <albedo_out.png> [T_mm=1.6] [far_mm=12]
"""
import sys
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter
Image.MAX_IMAGE_PIXELS = None
src, dist_p, out = sys.argv[1:4]
T = float(sys.argv[4]) / 1000 if len(sys.argv) > 4 else .0016
FAR = float(sys.argv[5]) / 1000 if len(sys.argv) > 5 else .012
im = np.array(Image.open(src).convert("RGB")).astype(float)
d = np.load(dist_p)
cov = d < 8
lum = im @ np.array((.299, .587, .114))
ink = np.clip((176 - lum) / 100, 0, 1) * cov
ramp = np.clip((d - T) / .0006, 0, 1) * (d < FAR)
w = (ink * ramp)[..., None]
clean = cov & (ink < .10)
cf = clean.astype(float)
fill = np.zeros_like(im)
for s in (4, 12, 30):                      # progressively wider normalised convolution so every inked texel finds skin
    num = np.stack([gaussian_filter(im[..., c] * cf, s) for c in range(3)], -1)
    den = gaussian_filter(cf, s)[..., None]
    f = num / np.maximum(den, 1e-4)
    ok = (den[..., 0] > .02)[..., None]
    fill = np.where((fill == 0).all(-1, keepdims=True) & ok, f, fill)
# ghost outlines / specks: anything darker than the local skin fill beyond the liner distance is removed too
fl = fill @ np.array((.299, .587, .114))
dev = np.clip((fl - lum - 3) / 10, 0, 1) * cov * (d > T) * (d < FAR)
w = np.maximum(w, dev[..., None])
new = im * (1 - w) + fill * w
SKIN = fill[cov & (d < .02) & (d > .004)].mean(0)
print("skin colour near the eyes", SKIN.round(1))
np.save(out + ".skin.npy", SKIN)
print("repainted texels", int((w[..., 0] > .05).sum()))
Image.fromarray(np.clip(new + .5, 0, 255).astype(np.uint8)).save(out)
