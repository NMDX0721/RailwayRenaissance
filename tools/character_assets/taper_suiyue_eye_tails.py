"""Taper the two outer-corner eyeliner tails in Suiyue_Meshy_Body_Albedo.png (blunt vertical bars -> fine points).
Each tail is an ink component in the 4096 atlas; s runs 0 (joined to the liner) .. 1 (free end) along x; the ink is eroded by
EMAX*smoothstep(s) so thickness falls to a point.  Usage: python taper_suiyue_eye_tails.py <in.png> <out.png> [emax=8] [s0=0.15]
Tails (found by colour-coding ink islands in a render): L eye  x961-1041 y316-353, free end at +x;  R eye x1900-1986 y459-507, free end at -x."""
import sys
import numpy as np
from PIL import Image
from scipy import ndimage as ndi
src, out = sys.argv[1], sys.argv[2]
EMAX = float(sys.argv[3]) if len(sys.argv) > 3 else 8
S0 = float(sys.argv[4]) if len(sys.argv) > 4 else 0.15
TAILS = [((955, 310, 1047, 360), +1), ((1894, 453, 1992, 513), -1)]
skin = np.array([196., 174., 166.])
al = np.array(Image.open(src).convert("RGB")).astype(float)
for (x0, y0, x1, y1), direction in TAILS:
    sub = al[y0:y1, x0:x1].copy()
    lum = sub.mean(2)
    core = lum < 130
    lab, n = ndi.label(core, structure=np.ones((3, 3)))
    if n == 0: continue
    big = np.argmax(ndi.sum(core, lab, range(1, n + 1))) + 1
    core = lab == big
    reach = ndi.binary_dilation(core, iterations=3) & (lum < 200)
    xs = np.where(core)[1]
    xmin, xmax = xs.min(), xs.max()
    X = np.arange(sub.shape[1])[None, :].repeat(sub.shape[0], 0)
    s = (X - xmin) / max(xmax - xmin, 1) if direction > 0 else (xmax - X) / max(xmax - xmin, 1)
    s = np.clip(s, 0, 1)
    sm = np.clip((s - S0) / (1 - S0), 0, 1); sm = sm * sm * (3 - 2 * sm)
    mid = lum < 100
    dt = ndi.distance_transform_edt(mid) - ndi.distance_transform_edt(~mid)
    field = ndi.gaussian_filter(dt - EMAX * sm, 0.5)
    keep = field > 0
    lb, nb = ndi.label(keep)
    if nb > 1:
        keep = lb == (np.argmax(ndi.sum(keep, lb, range(1, nb + 1))) + 1)
        field = np.where(keep, field, -1)
    a_new = np.clip(field / 1.2 + 0.5, 0, 1)
    inkcol = np.median(sub[core], axis=0)
    reach = ndi.binary_dilation(core, iterations=5) & (lum < 215)
    k = a_new[..., None]
    mixed = skin * (1 - k) + inkcol * k
    sub[reach] = mixed[reach]
    al[y0:y1, x0:x1] = sub
    print("tail", (x0, y0), "ink px", int(core.sum()), "->", int(keep.sum()))
Image.fromarray(np.clip(al, 0, 255).astype(np.uint8)).save(out)
