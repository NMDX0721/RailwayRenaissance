"""Paint the colour block used by the rebuilt lips (rebuild_suiyue_mouth.py) into the body albedo and flatten the normal map there.
The recipe (<fbx>.lippatch.npz) lists, per lip grid vertex, its texel (u,v) and what goes there:
  kind 0  copy the existing albedo at (a,b)  - outer lip rows: a front-projected copy of the painted lips and the skin round them
  kind 1  rim roll: the rim colour darkening towards the line where the lips meet (t = 0..1)
  kind 2  inner lining: wet lip red -> mouth-cavity front colour (t = 0..1)
Each texel row is interpolated across its columns; the whole block (incl. margins) is filled so mip levels do not bleed.
Run: python paint_suiyue_lip_patch.py <albedo.png> <normal.png> <recipe.npz>"""
import sys
import numpy as np
from PIL import Image
alb, nrm, rp = sys.argv[1:4]
im = Image.open(alb); A = np.array(im.convert("RGB")).astype(np.float64)
d = np.load(rp); rec = d["rec"]; X0, Y0, X1, Y1 = [int(v) for v in d["box"]]
H, Wd = A.shape[:2]
def sample(u, v):
    x = u * Wd - .5; y = (1 - v) * H - .5
    x0 = int(np.floor(x)); y0 = int(np.floor(y)); tx = x - x0; ty = y - y0
    x0 = min(max(x0, 0), Wd - 2); y0 = min(max(y0, 0), H - 2)
    return (A[y0, x0] * (1 - tx) * (1 - ty) + A[y0, x0 + 1] * tx * (1 - ty) + A[y0 + 1, x0] * (1 - tx) * ty + A[y0 + 1, x0 + 1] * tx * ty)
WET = np.array((172, 92, 98.)); CAV = np.array((122, 52, 58.))
def soften(c):
    """R6: the painted lips were a heavy lipstick red with vertical streaks; keep a light natural lip colour. Redness w (0 skin .. 1 lip)
    pulls the colour towards a desaturated, slightly lighter copy of itself."""
    r_ = c[0] - (c[1] + c[2]) / 2
    w = min(max((r_ - 38) / 45.0, 0.0), 1.0); w = w * w * (3 - 2 * w)
    lum = .3 * c[0] + .59 * c[1] + .11 * c[2]
    soft = lum + (c - lum) * .56 + np.array((7., 8., 7.))
    return c * (1 - w) + soft * w
cols = []
for u, v, kind, a, b, t in rec:
    base = sample(a, b)
    if kind == 0: c = soften(base)
    elif kind == 1: c = soften(base) * (1 - .20 * t ** 1.3)                       # rim rolls into shadow towards the contact line
    else:
        r0 = base * .80
        c = r0 * (1 - min(t / .4, 1)) + WET * min(t / .4, 1) if t < .4 else WET * (1 - (t - .4) / .6) + CAV * ((t - .4) / .6)
    cols.append((u, int(round(v)), c))
out = A.copy()
rows = {}
for u, v, c in cols: rows.setdefault(v, []).append((u, c))
filled = {}
for v, lst in rows.items():
    lst.sort(key=lambda e: e[0]); us = np.array([e[0] for e in lst]); cs = np.array([e[1] for e in lst])
    xs = np.arange(X0, X1)
    filled[v] = np.stack([np.interp(xs, us, cs[:, k]) for k in range(3)], -1)
rowkind = {}
for u, v, kind, a, b, t in rec: rowkind[int(round(v))] = kind
kx = np.exp(-np.arange(-24, 25) ** 2 / (2 * 7.0 ** 2)); kx /= kx.sum()
for v, arr in filled.items():
    if rowkind.get(v) == 0:                                           # outer rows: a horizontal blur removes the philtrum / glow streaks
        pad = np.concatenate([np.repeat(arr[:1], 24, 0), arr, np.repeat(arr[-1:], 24, 0)])
        filled[v] = np.stack([np.convolve(pad[:, k], kx, "valid") for k in range(3)], -1)
vs = sorted(filled)
for y in range(Y0, Y1):
    near = min(vs, key=lambda v: (abs(v - y), v))
    # rows between the two halves / outside them replicate the nearest painted row
    out[y, X0:X1] = filled[near]
Image.fromarray(np.clip(out, 0, 255).astype(np.uint8)).save(alb)
n = Image.open(nrm); nm = np.array(n)
nm[Y0:Y1, X0:X1, :3] = (128, 128, 255)
Image.fromarray(nm).save(nrm)
print("lip patch painted rows", len(vs), "texels", (X1 - X0) * (Y1 - Y0))
