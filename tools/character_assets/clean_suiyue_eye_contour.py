"""Smooth the sclera contour in Suiyue_Eye_Albedo.png and add a thin warm lower-lid line.

Removes the pale 1-2 px fringe and jagged brown dashes along the sclera edge.
usage: python clean_suiyue_eye_contour.py <eye_albedo.png>
"""
import sys
import numpy as np
from PIL import Image
from scipy import ndimage as ndi

path = sys.argv[1]
img = np.asarray(Image.open(path).convert("RGB")).astype(np.float32) / 255
H, W = img.shape[:2]
out = img.copy()
SCLERA = np.array([0.89, 0.90, 0.92], np.float32)
LINE = np.array([0.62, 0.44, 0.42], np.float32)


def blur(a, s):
    return ndi.gaussian_filter(a, s)


for x0, x1 in ((0, W // 2), (W // 2, W)):
    t = img[:, x0:x1]
    lum, sat = t.mean(2), t.max(2) - t.min(2)
    valid_rows = np.arange(H) < int(H * 0.66)
    white = (lum > 0.72) & (sat < 0.10)
    white &= valid_rows[:, None]
    white = ndi.binary_opening(white, iterations=2)
    white = ndi.binary_closing(white, iterations=3)
    lab, n = ndi.label(white)
    if n > 1:                                   # keep the big sclera blobs only
        sizes = ndi.sum(white, lab, range(1, n + 1))
        white = np.isin(lab, [i + 1 for i, s in enumerate(sizes) if s > 800])
    smooth = blur(white.astype(np.float32), 2.4) > 0.5
    black = lum < 0.30
    blue = (sat > 0.08) & (t[..., 2] > t[..., 0] + 0.03) & (lum < 0.85)
    disc = ndi.binary_fill_holes(ndi.binary_closing(blue, iterations=6))
    protect = ndi.binary_dilation(disc, iterations=5) | black
    band = ndi.binary_dilation(smooth, iterations=9) & ~ndi.binary_erosion(smooth, iterations=2)
    band &= ~protect & valid_rows[:, None]
    far = (~ndi.binary_dilation(smooth | protect, iterations=8)) & valid_rows[:, None] & (sat > 0.05)
    num = np.stack([blur(t[..., c] * far, 8) for c in range(3)], -1)
    den = blur(far.astype(np.float32), 8)[..., None]
    skin = num / np.maximum(den, 1e-4)
    wnum = np.stack([blur(t[..., c] * far, 40) for c in range(3)], -1)
    wden = blur(far.astype(np.float32), 40)[..., None]
    skin = np.where(den > 0.02, skin, wnum / np.maximum(wden, 1e-4))
    res = t.copy()
    outside = band & ~smooth
    res[outside] = skin[outside]
    inside = band & smooth
    res[inside] = SCLERA * 0.55 + t[inside] * 0.45
    # thin warm line just outside the lower edge of the sclera
    ring = ndi.binary_dilation(smooth, iterations=3) & ~ndi.binary_dilation(smooth, iterations=1)
    yy = np.arange(H)[:, None] * np.ones((1, x1 - x0))
    cy = ndi.center_of_mass(smooth)[0]
    lower = ring & (yy > cy) & ~protect
    a = blur(lower.astype(np.float32), 0.9)[..., None] * 0.5
    res = res * (1 - a) + LINE * a
    out[:, x0:x1] = res
Image.fromarray((np.clip(out, 0, 1) * 255 + 0.5).astype(np.uint8)).save(path)
print("ok")
