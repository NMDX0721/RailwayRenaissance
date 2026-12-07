"""Redraw the lower edge of Suiyue's upper-lash band as a smooth arch (removes notches, steps and jaggies).

For each column of each eye tile: find the end of the dark lash run (lower edge), smooth the edge curve,
then repaint the strip between old and new edge with lash black or sclera (sampled just below), anti-aliased.

usage: python smooth_suiyue_lash_edge.py <eye_base.png> <out.png> [sigma=7]
"""
import sys
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter1d, median_filter

src, out = sys.argv[1:3]
SIG = float(sys.argv[3]) if len(sys.argv) > 3 else 7.0
PATCH = (sys.argv[6] == '1') if len(sys.argv) > 6 else True
DEG = int(sys.argv[5]) if len(sys.argv) > 5 else 4
RAISE = float(sys.argv[4]) if len(sys.argv) > 4 else 0.0     # px: lift the lash lower edge above the iris so the lash does not hang into the eye
im = np.array(Image.open(src).convert("RGBA")).astype(float)
lum = im[..., :3] @ np.array((.299, .587, .114))
dark = (lum < 70) & (im[..., 3] > 128)
LASH = np.array((12., 12., 12.))
IRIS_X = {0: 274, 512: 768}
TILES = ((0, 512, 360), (512, 1024, 336))          # x0, x1, max y

for x0, x1, ymax in TILES:
    xs, edge, starts = [], [], []
    for x in range(x0, x1):
        col = dark[:ymax, x]
        ys = np.nonzero(col)[0]
        if not len(ys): continue
        # first dark run that is at least 6 px thick and starts within the top part
        run_end = None; start = ys[0]
        i = 0
        while i < len(ys):
            j = i
            while j + 1 < len(ys) and ys[j + 1] - ys[j] <= 2: j += 1
            if ys[j] - ys[i] >= 6:
                run_end = ys[j]; start = ys[i]; break
            i = j + 1
        if run_end is None: continue
        # require bright sclera right below (otherwise it is the outer tail / skin side)
        below = lum[run_end + 4:run_end + 10, x]
        if len(below) < 4 or below.mean() < 170: continue
        xs.append(x); edge.append(run_end + .5); starts.append(start)
    xs = np.array(xs); edge = np.array(edge)
    if len(xs) < 40: print("skip tile", x0); continue
    # fill short gaps by interpolation across the contiguous span
    full = np.arange(xs.min(), xs.max() + 1)
    e = np.interp(full, xs, edge)
    st = np.interp(full, xs, np.array(starts, float))
    em = median_filter(e, size=int(SIG * 2 + 1), mode="nearest")
    es = gaussian_filter1d(em, SIG, mode="nearest")
    # keep the tapering ends of the lash as drawn
    # tapering tips keep their drawn shape (long ramp); the outer-corner end is smoothed right up to the end (short ramp)
    rl, rr = (3.0, 18.0) if x0 == 0 else (18.0, 3.0)
    ramp = np.clip(np.minimum((full - full.min()) / rl, (full.max() - full) / rr), 0, 1)
    new = e * (1 - ramp) + es * ramp
    new = np.clip(new, e - 30, e + 40)                   # trim protruding lash bits by <=30 px, fill notches by <=40 px
    # one smooth lid arch: low-order polynomial through the edge (no shoulders, steps or plateaus); tips keep their drawn shape
    t = (full - full.mean()) / (full.max() - full.min())
    fit = np.polyval(np.polyfit(t, new, DEG), t)
    new = new * (1 - ramp) + fit * ramp
    if RAISE:                                              # RAISE = px lift, centred above the iris of this tile
        xc = IRIS_X[x0]
        new = new - RAISE * np.exp(-((full - xc) / 100.0) ** 2) * ramp
    for x, o, n, s0 in zip(full, e, new, st):
        lo = int(min(o, n, s0)) - 1; hi = int(max(o, n)) + 4
        if dark[:3, max(x - 8, 0):x + 9].mean() > .5: lo = 0                      # lash touches the tile top: repaint the whole column (closes sclera wedges inside the lash)
        scl = im[int(max(o, n)) + 8, x, :3]
        for y in range(lo, hi + 1):
            c = np.clip(n - y + .5 - .5, 0, 1)     # coverage of lash above the new edge
            c = np.clip(n - y, 0, 1)
            if y < lo:
                continue
            im[y, x, :3] = LASH * c + scl * (1 - c)
    print("tile", x0, "cols", len(full), "max shift px", float(np.abs(new - e).max()))
if PATCH:
  # left-eye outer corner: a dark lash spike juts below a smooth edge from (836, 40) to (862, 18); repaint it as sclera
  lum2 = im[..., :3] @ np.array((.299, .587, .114))
  SCL = np.array((226., 228., 238.))
  for x in range(846, 872):
      k = np.clip((x - 836) / 26.0, 0, 1); k = k * k * (3 - 2 * k)
      ln = 36 + (30 - 36) * k
      for y in range(int(ln), 72):
          if lum2[y, x] < 150:
              c = np.clip(y - ln + .5, 0, 1)
              im[y, x, :3] = im[y, x, :3] * (1 - c) + SCL * c if y > ln + 1 else im[y, x, :3]
  for (xa, xb, ya, yb) in ((855, 868, 39, 58), (864, 871, 39, 58)):      # stray 1 px outlines left of the sclera wing
      for y in range(ya, yb):
          for x in range(xa, xb):
              if lum2[y, x] < 205 and y > 18: im[y, x, :3] = SCL
Image.fromarray(np.clip(im + .5, 0, 255).astype(np.uint8)).save(out)
