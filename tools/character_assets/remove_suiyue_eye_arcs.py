"""Remove the thin stray arcs / smudges painted above Suiyue's upper lash in the body albedo (they read as a second, dirty lash line).
Components are ink islands (lum<165) inside the eye-region UV mask; the tail islands (kept) are excluded by their bounding boxes.
Usage: python remove_suiyue_eye_arcs.py <albedo_in.png> <eye_uv_polys.json> <albedo_out.png>"""
import sys, json
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as ndi
src, polys_p, out = sys.argv[1:4]
polys = json.load(open(polys_p))
m = Image.new("L", (4096, 4096), 0); d = ImageDraw.Draw(m)
for p in polys: d.polygon(p, fill=255)
m = np.array(m) > 0
al = np.array(Image.open(src).convert("RGB")).astype(float)
lum = al.mean(2)
ink = (lum < 165) & m
lab, n = ndi.label(ink, structure=np.ones((3, 3)))
KEEP = [(955, 1047, 310, 360), (1894, 1992, 453, 513)]  # the two tapered tails
kill = np.zeros_like(m)
for i in range(1, n + 1):
    yy, xx = np.where(lab == i)
    if len(xx) < 15: continue
    cx, cy = xx.mean(), yy.mean()
    if any(a <= cx <= b and c <= cy <= e for a, b, c, e in KEEP): continue
    kill |= ndi.binary_dilation(lab == i, iterations=3) & (lum < 205) & m
    print("remove", len(xx), "x", xx.min(), xx.max(), "y", yy.min(), yy.max())
good = ~ndi.binary_dilation(kill, iterations=1) & m & (lum > 150)
cf = good.astype(float)
fill = np.zeros_like(al)
for s in (4, 12, 30):
    num = np.stack([ndi.gaussian_filter(al[..., c] * cf, s) for c in range(3)], -1)
    den = ndi.gaussian_filter(cf, s)[..., None]
    f = num / np.maximum(den, 1e-4); ok = (den[..., 0] > .02)[..., None]
    fill = np.where((fill == 0).all(-1, keepdims=True) & ok, f, fill)
w = ndi.gaussian_filter(kill.astype(float), 0.7)[..., None]
w = np.where(kill[..., None], 1.0, w * (~kill[..., None]))
res = al * (1 - w) + fill * w
Image.fromarray(np.clip(res + .5, 0, 255).astype(np.uint8)).save(out)
