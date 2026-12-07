"""Tint the lips, shade the grooves, and paint the interior gradient swatches on the body albedo.

usage: python paint_suiyue_mouth.py <albedo_in.png> <work_dir> <albedo_out.png>
"""
import sys
from pathlib import Path
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter, maximum_filter

src, work, out = sys.argv[1:4]
work = Path(work)
im = np.array(Image.open(src).convert("RGB")).astype(float)
lip = np.load(work / "mask_lip.npy").astype(float) / 255
shade = np.load(work / "mask_shade.npy").astype(float) / 255
cover = np.load(work / "mask_cover.npy").astype(float) / 255
hi = np.load(work / "mask_hi.npy").astype(float) / 255
edge = np.load(work / "mask_edge.npy").astype(float) / 255
def nconv(m, sig):
    return gaussian_filter(m * cover, sig) / np.maximum(gaussian_filter(cover, sig), 1e-3) * cover
lip = nconv(lip, 1.3); shade = nconv(shade, 2.0); hi = nconv(hi, 1.6); edge = nconv(edge, 1.0)
LIP_TINT = np.array((206, 120, 122))
a = (np.clip(lip * 1.5 - .2, 0, 1) * .56)[..., None]
im = im * (1 - a) + LIP_TINT * a
e = (np.clip(edge, 0, 1) * .26)[..., None]                       # deeper rose along the lip line
im = im * (1 - e) + np.array((168, 92, 96)) * e
h = (np.clip(hi, 0, 1) * .32)[..., None]                         # soft sheen on the lower lip
im = im * (1 - h) + np.array((248, 206, 204)) * h
s = (np.clip(shade, 0, 1) * .08)[..., None]
im = im * (1 - s * np.array((.55, 1.0, 1.0)))                 # grooves: warm shade, a touch darker in G/B
BLOCK = {"cav": (2784, 3232), "tongue": (624, 3184), "teeth": (2736, 2848)}
j, i = np.mgrid[0:48, 0:48]
u = np.clip((i - 4) / 39, 0, 1); t = np.clip((j - 4) / 39, 0, 1)
def lerp(a, b, k): return np.array(a)[None, None, :] * (1 - k[..., None]) + np.array(b)[None, None, :] * k[..., None]
side = (2 * u - 1) ** 2
# cavity: warm near the lips, deep dark red in the middle, vignette to the corners
k = np.abs(t - .45) / .55
cav = lerp((58, 22, 28), (112, 46, 52), np.clip(k, 0, 1) ** .8)
cav = cav * (1 - .42 * side)[..., None]
# tongue: back darker, front lighter, soft centre groove, edges darker
tongue = lerp((150, 76, 84), (208, 118, 124), t)
tongue = tongue * (1 - .12 * np.exp(-((u - .5) / .06) ** 2) - .16 * side)[..., None]
# teeth: gum-pink at the top, bright body, soft grey at the ends
teeth = lerp((238, 214, 210), (250, 244, 240), np.clip(t / .35, 0, 1))
teeth = teeth * (1 - .05 * t)[..., None]
teeth = teeth * (1 - .40 * (np.abs(2 * u - 1) ** 3))[..., None] + np.array((176, 146, 150)) * (.40 * np.abs(2 * u - 1) ** 3)[..., None]
for name, tex in (("cav", cav), ("tongue", tongue), ("teeth", teeth)):
    bx, by = BLOCK[name]
    im[by:by + 48, bx:bx + 48] = tex
Image.fromarray(np.clip(im + .5, 0, 255).astype(np.uint8)).save(out)
