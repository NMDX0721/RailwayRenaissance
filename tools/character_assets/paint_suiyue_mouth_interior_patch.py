"""Paint the flat colour patches used by the mouth-interior mesh into an unused albedo block (4096 px: x1264-1328, y160-224)
and make the normal map flat there.  Run: python paint_suiyue_mouth_interior_patch.py <albedo.png> <normal.png>"""
import sys
import numpy as np
from PIL import Image
alb, nrm = sys.argv[1:3]
a = np.array(Image.open(alb).convert("RGB")); n = Image.open(nrm); nm = np.array(n.convert("RGB"))
X0, X1, Y0, Y1 = 1264, 1328, 160, 224
def lerp(c0, c1, t): return np.array(c0, float) * (1 - t) + np.array(c1, float) * t
for y in range(162, 222):                      # 60 rows of vertical gradient per column
    t = (y - 162) / 60.0
    a[y, 1264:1284] = lerp((122, 52, 58), (62, 24, 32), t)                     # cavity: front -> deep back
    if t < .22: c = lerp((222, 198, 182), (240, 231, 214), t / .22)            # tooth: gum side warm ...
    elif t < .78: c = np.array((240, 231, 214))                                # ... enamel body ...
    else: c = lerp((240, 231, 214), (222, 218, 210), (t - .78) / .22)          # ... slightly cool, translucent edge
    a[y, 1284:1304] = c
    for col in range(1284, 1304):                                   # the arch turns away from the light towards its ends
        e = min(max((abs(col + .5 - 1294) / 10 - .45) / .55, 0), 1); a[y, col] = c * (1 - .38 * e * e * (3 - 2 * e))
    a[y, 1288:1289] = a[y, 1288:1289] * .975; a[y, 1291:1292] = a[y, 1291:1292] * .975; a[y, 1297:1298] = a[y, 1297:1298] * .975; a[y, 1300:1301] = a[y, 1300:1301] * .975   # very faint seams between neighbouring teeth
    a[y, 1293:1295] = c * .965                                              # barely-there centre line between the two incisors (no obvious gaps)
    a[y, 1304:1316] = lerp((190, 104, 114), (170, 88, 98), t)                 # gums
    a[y, 1316:1328] = lerp((116, 42, 50), (192, 84, 94), t) if t < .8 else lerp((192, 84, 94), (214, 112, 120), (t - .8) / .2)  # tongue: back dark -> tip light
a[160:162, 1264:1328] = a[162, 1264:1328]; a[222:224, 1264:1328] = a[221, 1264:1328]
nm[Y0:Y1, X0:X1] = (128, 128, 255)
Image.fromarray(a).save(alb)
o = nm if n.mode == "RGB" else np.dstack([nm, np.array(n)[..., 3]])
Image.fromarray(o).save(nrm)
print("patch painted")
