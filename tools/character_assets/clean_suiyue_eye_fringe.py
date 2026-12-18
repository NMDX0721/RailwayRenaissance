"""Repaint the grey/pink skin fringe around the sclera in the eye-slot texture with the actual body-albedo skin colour.

usage: python clean_suiyue_eye_fringe.py <eye_base.png> <out.png> <r> <g> <b>
Warm, mid-luminance pixels (not sclera-white, not lash-black) become the skin colour.
"""
import sys
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter
src, out = sys.argv[1:3]
skin = np.array([float(v) for v in sys.argv[3:6]])
im = np.array(Image.open(src).convert("RGBA")).astype(float)
rgb = im[..., :3]
lum = rgb @ np.array((.299, .587, .114))
warm = (rgb[..., 0] - rgb[..., 2]) > 5
sclera = (lum > 208) & ~warm
lash = lum < 95
frg = (im[..., 3] > 0) & warm & ~sclera & ~lash & (lum > 110)
w = gaussian_filter(frg.astype(float), .8) * (~lash) * (im[..., 3] > 0)
w = np.where(frg, 1.0, np.minimum(w, .5))                  # soft shoulder only on the neighbours of the fringe
w = np.where(sclera & ~frg, np.minimum(w, .35), w)
im[..., :3] = rgb * (1 - w[..., None]) + skin * w[..., None]
print("fringe texels", int(frg.sum()))
Image.fromarray(np.clip(im + .5, 0, 255).astype(np.uint8)).save(out)
