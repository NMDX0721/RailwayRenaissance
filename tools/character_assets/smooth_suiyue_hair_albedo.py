"""Reduce the over-fine strand noise in the Suiyue hair albedo while keeping hue and the big strand shapes.

usage: python smooth_suiyue_hair_albedo.py <in.png> <out.png> [detail=0.45] [sigma=3.0]
"""
import sys
import numpy as np
from PIL import Image
from scipy import ndimage as ndi

src, dst = sys.argv[1], sys.argv[2]
detail = float(sys.argv[3]) if len(sys.argv) > 3 else 0.45
sigma = float(sys.argv[4]) if len(sys.argv) > 4 else 3.0
im = Image.open(src)
rgba = np.asarray(im.convert("RGBA")).astype(np.float32) / 255
rgb, a = rgba[..., :3], rgba[..., 3:]
y = rgb @ np.array([0.299, 0.587, 0.114], np.float32)
low = ndi.gaussian_filter(y, sigma)
fine = y - low
y2 = low + fine * detail
ratio = (y2 + 1e-4) / (y + 1e-4)
out = np.clip(rgb * ratio[..., None], 0, 1)
res = np.concatenate([out, a], -1)
Image.fromarray((res * 255 + 0.5).astype(np.uint8), "RGBA").convert(im.mode if im.mode in ("RGB", "RGBA") else "RGBA").save(dst)
print("ok", im.mode)
