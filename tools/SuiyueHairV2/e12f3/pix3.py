"""Unity eyeball-pixel counts for the inner-side scan (flat partition renders, 600x600, same camera/mask)."""
import json, numpy as np
from PIL import Image
from scipy import ndimage
S = "Library/E12F3/shots/"; ANG = [30, 45, 50, 55, 60, 65, 70, 75, 85]; WS = [0, 50, 75, 85, 90, 95, 98, 100]
def cnt(name):
    a = np.asarray(Image.open(S + name + ".png").convert("RGB")).astype(int); m = (a[..., 1] > 120) & (a[..., 0] < 90) & (a[..., 2] < 120); lab, n = ndimage.label(m); return int(m.sum()), int(n)
out = {}
for a in ANG:
    for w in WS: out[f"F2|{a}|{w}"] = cnt(f"F2_part_in{a}_{w}")
    for w in (95, 100): out[f"D0|{a}|{w}"] = cnt(f"D0_part_in{a}_{w}")
for g in ("m", "p"):
    for a in (45, 60, 75):
        for w in (0, 95, 100): out[f"F2g{g}|{a}|{w}"] = cnt(f"F2_part_g{g}_in{a}_{w}")
json.dump(out, open("tools/SuiyueHairV2/e12f3/pix3.json", "w"))
print("F2 eyeball px (components) by inner yaw x Blink")
print("yaw   " + " ".join(f"{w:>9d}" for w in WS))
for a in ANG: print(f"{a:>3d}  " + " ".join(f"{out[f'F2|{a}|{w}'][0]:>6d}({out[f'F2|{a}|{w}'][1]:>2d})" for w in WS))
print("D0 vs F2 at 95/100:", all(out[f"D0|{a}|{w}"] == out[f"F2|{a}|{w}"] for a in ANG for w in (95, 100)))
for g in ("m", "p"):
    print("gaze", g, {k: v for k, v in out.items() if k.startswith(f"F2g{g}")})
