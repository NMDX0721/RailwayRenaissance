"""Remove the soft grey fringe around the black upper-lash shape (eye texture or body albedo boxes).

usage: python sharpen_suiyue_lash.py <png> [x0,x1,y0,y1 ...]
Pixels that are a grey mix of lash black and skin become either clean lash or clean skin.
"""
import sys
import numpy as np
from PIL import Image
from scipy import ndimage as ndi

path = sys.argv[1]
boxes = [tuple(int(v) for v in a.split(",")) for a in sys.argv[2:]]
img = np.asarray(Image.open(path).convert("RGB")).astype(np.float32) / 255
H, W = img.shape[:2]
if not boxes:
    boxes = [(0, W, 0, int(H * 0.66))]
LASH = np.array([0.035, 0.033, 0.040], np.float32)
for x0, x1, y0, y1 in boxes:
    t = img[y0:y1, x0:x1].copy()
    lum, sat = t.mean(2), t.max(2) - t.min(2)
    core = ndi.binary_opening(lum < 0.16, iterations=1)
    lab, n = ndi.label(core)
    if n:
        sizes = ndi.sum(core, lab, range(1, n + 1))
        core = np.isin(lab, [i + 1 for i, s in enumerate(sizes) if s > 400])
    near = ndi.binary_dilation(core, iterations=9) & ~core
    blue = (sat > 0.08) & (t[..., 2] > t[..., 0] + 0.03) & (lum < 0.85)
    disc = ndi.binary_dilation(ndi.binary_fill_holes(ndi.binary_closing(blue, iterations=6)), iterations=6)
    zone = near & ~disc & (lum < 0.62)                      # grey mix pixels beside the lash, outside the iris
    far = ~ndi.binary_dilation(core | zone, iterations=3) & ~disc & (lum > 0.55) & (sat > 0.04)
    num = np.stack([ndi.gaussian_filter(t[..., c] * far, 6) for c in range(3)], -1)
    den = ndi.gaussian_filter(far.astype(np.float32), 6)[..., None]
    skin = num / np.maximum(den, 1e-4)
    skin = np.where(den > 0.02, skin, t)
    # darkness decides: closer to black becomes lash, the rest becomes skin
    dark = 1 - np.clip((lum - 0.05) / 0.5, 0, 1)
    edge = ndi.gaussian_filter(((dark > 0.5) | core).astype(np.float32), 0.8)[..., None]
    mix = skin * (1 - edge) + LASH * edge
    a = zone[..., None].astype(np.float32)
    t = t * (1 - a) + mix * a
    img[y0:y1, x0:x1] = t
    print("box", (x0, x1, y0, y1), "zone px", int(zone.sum()))
Image.fromarray((np.clip(img, 0, 1) * 255 + 0.5).astype(np.uint8)).save(path)
