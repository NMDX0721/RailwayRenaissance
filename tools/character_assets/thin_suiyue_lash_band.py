"""Thin the upper-lash band into a liner: repaint the upper part of the black band with lid-skin colour.

usage: python thin_suiyue_lash_band.py <eye_base.png> <out.png> [thickness=18]
Band lower edge is kept; the new upper edge follows it (offset by thickness, tapering to the full band at the tips).
"""
import sys
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter1d

src, out = sys.argv[1:3]
TH = float(sys.argv[3]) if len(sys.argv) > 3 else 18.0
im = np.array(Image.open(src).convert("RGBA")).astype(float)
lum = im[..., :3] @ np.array((.299, .587, .114))
dark = (lum < 70) & (im[..., 3] > 128)
for x0, x1, ymax in ((0, 512, 360), (512, 1024, 336)):
    # lid-skin colour: median of warm skin pixels in the upper corners of this tile
    reg = im[:60, x0:x1, :3].reshape(-1, 3)
    warm = reg[(reg[:, 0] > 150) & (reg[:, 0] - reg[:, 2] > 18) & (reg.sum(1) > 420)]
    skin = np.median(warm, 0) if len(warm) > 50 else np.array((196., 168., 154.))
    print("tile", x0, "skin", skin.round(), "n", len(warm))
    xs, low, top = [], [], []
    for x in range(x0, x1):
        ys = np.nonzero(dark[:ymax, x])[0]
        if not len(ys): continue
        i = 0; found = None
        while i < len(ys):
            j = i
            while j + 1 < len(ys) and ys[j + 1] - ys[j] <= 2: j += 1
            if ys[j] - ys[i] >= 6: found = (ys[i], ys[j]); break
            i = j + 1
        if found is None: continue
        below = lum[found[1] + 4:found[1] + 10, x]
        if len(below) < 4 or below.mean() < 170: continue
        xs.append(x); top.append(found[0]); low.append(found[1] + .5)
    xs = np.array(xs); low = np.array(low); top = np.array(top, float)
    full = np.arange(xs.min(), xs.max() + 1)
    lo = np.interp(full, xs, low); tp = np.interp(full, xs, top)
    # taper: full band at both tips, `TH` thick liner in between
    d = np.minimum(full - full.min(), full.max() - full).astype(float)
    k = np.clip(d / 120.0, 0, 1); k = k * k * (3 - 2 * k)
    want_top = np.maximum(lo - (TH + (1 - k) * 200), tp)      # near the tips want_top <= tp: band untouched
    want_top = gaussian_filter1d(want_top, 10, mode="nearest")
    for x, w, t in zip(full, want_top, tp):
        if w <= t + 1: continue
        for y in range(int(t) - 1, int(w) + 2):
            if y < 0: continue
            c = np.clip(w - y, 0, 1)                         # 1 above the new top edge -> skin
            if y < w + 1:
                im[y, x, :3] = skin * c + im[y, x, :3] * (1 - c)
Image.fromarray(np.clip(im + .5, 0, 255).astype(np.uint8)).save(out)
