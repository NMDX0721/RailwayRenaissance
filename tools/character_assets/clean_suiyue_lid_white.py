"""Repaint leftover white sclera pixels in the Suiyue body albedo eye patches with local skin colour.

The lid polygons around the eye opening sample these patches; white there shows as bright edges at
the outer corner, lower lid and closed-eye inner corners. Black lash pixels are kept.
usage: python clean_suiyue_lid_white.py <albedo.png>
"""
import sys
import numpy as np
from PIL import Image
from scipy import ndimage as ndi

BOXES = [(860, 1110, 220, 640), (1800, 2060, 400, 660)]  # x0, x1, y0, y1 on the 4096 atlas

path = sys.argv[1]
img = np.asarray(Image.open(path).convert("RGB")).astype(np.float32) / 255
out = img.copy()
for x0, x1, y0, y1 in BOXES:
    a = img[y0:y1, x0:x1]
    lum, sat = a.mean(2), a.max(2) - a.min(2)
    white = (lum > 0.72) & (sat < 0.06)
    white = ndi.binary_opening(white, iterations=1) | white
    black = lum < 0.35
    ref = np.median(lum[(~ndi.binary_dilation(white, iterations=12)) & (~black) & (sat > 0.05)])
    near = ndi.binary_dilation(white, iterations=14)
    pale = near & (lum > ref + 0.03) & (~black)       # pale anti-alias rim around the old sclera
    zone = ndi.binary_dilation(white | pale, iterations=3)
    valid = (~zone) & (~ndi.binary_dilation(black, iterations=2)) & (sat > 0.05)
    num = np.zeros_like(a)
    for c in range(3):
        num[..., c] = ndi.gaussian_filter(a[..., c] * valid, 9)
    den = ndi.gaussian_filter(valid.astype(np.float32), 9)
    fill = num / np.maximum(den[..., None], 1e-4)
    # fall back to a wider blur where the local skin sample is empty
    wide = np.zeros_like(a)
    for c in range(3):
        wide[..., c] = ndi.gaussian_filter(a[..., c] * valid, 30)
    wden = ndi.gaussian_filter(valid.astype(np.float32), 30)
    wide = wide / np.maximum(wden[..., None], 1e-4)
    fill = np.where((den > 0.02)[..., None], fill, wide)
    alpha = ndi.gaussian_filter(zone.astype(np.float32), 1.5)[..., None]
    alpha = np.where(black[..., None] & ~zone[..., None], 0.0, alpha)
    out[y0:y1, x0:x1] = a * (1 - alpha) + fill * alpha
    print("box", (x0, x1, y0, y1), "white px", int(white.sum()))
Image.fromarray((np.clip(out, 0, 1) * 255 + 0.5).astype(np.uint8)).save(path)
