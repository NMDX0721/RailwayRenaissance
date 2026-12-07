"""Paint the flat colour patches used by the mouth-interior mesh into an unused albedo block (4096 px: x1264-1328, y160-224)
and make the normal map flat there.  Run: python paint_suiyue_mouth_interior_patch.py <albedo.png> <normal.png>"""
import sys
import numpy as np
from PIL import Image
alb, nrm = sys.argv[1:3]
a = np.array(Image.open(alb).convert("RGB")); n = Image.open(nrm); nm = np.array(n.convert("RGB"))
X0, X1, Y0, Y1 = 1264, 1328, 160, 224
a[Y0:Y1, 1264:1284] = (112, 52, 62)          # cavity
a[Y0:Y1, 1284:1304] = (228, 214, 202)        # teeth
for y in range(Y0, Y1):                      # tongue: back dark -> front pink (y170..214)
    t = min(max((y - 170) / 44.0, 0), 1)
    a[y, 1304:1328] = np.array((150, 74, 86)) * (1 - t) + np.array((214, 120, 130)) * t
nm[Y0:Y1, X0:X1] = (128, 128, 255)
Image.fromarray(a).save(alb)
o = nm if n.mode == "RGB" else np.dstack([nm, np.array(n)[..., 3]])
Image.fromarray(o).save(nrm)
print("patch painted")
