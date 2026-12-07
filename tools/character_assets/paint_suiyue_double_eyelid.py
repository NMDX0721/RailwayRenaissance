"""Paint a double-eyelid crease (and a faint lid fold shadow) on Suiyue's body albedo, following the eye-slot edge in 3D.
Needs the maps from measure_suiyue_eye_lid_maps.py.
Usage: python paint_suiyue_double_eyelid.py <albedo_in.png> <lid.npy> <albedo_out.png> [crease_mm=4.6] [alpha=0.55] [sigma_mm=0.26]"""
import sys
import numpy as np
from PIL import Image
Image.MAX_IMAGE_PIXELS = None
src, lid, out = sys.argv[1:4]
H = float(sys.argv[4]) / 1000 if len(sys.argv) > 4 else .0046
A = float(sys.argv[5]) if len(sys.argv) > 5 else .55
SG = float(sys.argv[6]) / 1000 if len(sys.argv) > 6 else .00026
d = np.load(lid); dz = np.load(lid + ".dz.npy"); x = np.abs(np.load(lid + ".x.npy"))
im = np.array(Image.open(src).convert("RGB")).astype(float)
def sm(t): t = np.clip(t, 0, 1); return t * t * (3 - 2 * t)
cov = (d < 8) & (dz > .0006)
wx = sm((x - .027) / .008) * (1 - sm((x - .056) / .007))      # fade out toward both corners
line = np.exp(-0.5 * ((d - H) / SG) ** 2) * cov * wx
fold = sm((d - .0012) / .0015) * (1 - sm((d - H) / .0018)) * cov * wx * 0.35   # soft shade between lash and crease
crease_col = np.array([132., 88., 84.])
a = np.clip(line * A, 0, 1)[..., None]
res = im * (1 - a) + crease_col * a
shade = (1 - 0.06 * fold)[..., None] * np.array([1.0, .985, .985])
res = res * shade
print("crease texels", int((line > .2).sum()))
Image.fromarray(np.clip(res + .5, 0, 255).astype(np.uint8)).save(out)
