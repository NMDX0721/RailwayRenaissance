"""Unity eyeball-pixel statistics (flat partition renders, same camera/resolution/mask for D0 and F2). Mask = eyeball green (g>120, r<90, b<120), 600x600."""
import json, numpy as np
from PIL import Image
from scipy import ndimage
S = "Library/E12F/shots/"; views = ["F", "L45", "R45", "Side", "Y75", "Y95", "COY85"]
out = {}
def px(name):
    a = np.asarray(Image.open(S + name + ".png").convert("RGB")).astype(int); m = (a[..., 1] > 120) & (a[..., 0] < 90) & (a[..., 2] < 120)
    lab, n = ndimage.label(m); return int(m.sum()), int(n), m
for v in views:
    for var in ("D0", "F2"):
        row = {}
        for w in range(84, 101):
            c, n, m = px(f"{var}_pchk{v}_{w:03d}"); row[w] = (c, n)
        out[f"{var}|{v}"] = row
json.dump(out, open("tools/SuiyueHairV2/e12f2/pix.json", "w"))
print("eye-pixel count (components) per weight, D0 -> F2")
for v in views:
    print(f"{v}:")
    print("  w   " + " ".join(f"{w:>9d}" for w in (85, 88, 90, 92, 94, 95, 96, 97, 98, 99, 100)))
    for var in ("D0", "F2"): print(f"  {var} " + " ".join(f"{out[var + '|' + v][w][0]:>6d}({out[var + '|' + v][w][1]:>2d})" for w in (85, 88, 90, 92, 94, 95, 96, 97, 98, 99, 100)))
