"""H1: see-through holes = background pixels enclosed by the head. For each hole: would it be closed if nothing were back-face culled
(then we are looking past a front side into the inside of a shell), and which surfaces border it."""
import json, sys, numpy as np
from PIL import Image
from scipy import ndimage
sys.path.insert(0, "tools/SuiyueHairV2/e12h1")
from lib import *
import lib
from layers import classify
from attribute import STATES, VIEWS, PXMM2

out = {}
for name in ("O", "F2"):
    m = classify(load(name))
    for st in STATES:
        for yaw in VIEWS:
            T, D, B = raster(m, st, camera(yaw))
            # ground truth is the FULL-mesh Unity render (the offline export stops 45 mm from the eye and would fake holes at its rim)
            u = np.array(Image.open(f"{LAB}/shots/{name}_{st}_y{yaw}.png").convert("RGB"), int)
            bg = (np.abs(u - np.array([235, 235, 240])).max(2) <= 2)          # camera clear colour
            L, n = ndimage.label(bg)
            edge = set(np.unique(np.concatenate([L[0], L[-1], L[:, 0], L[:, -1]])))
            hole = bg & ~np.isin(L, list(edge))
            if hole.sum() < 3: continue
            ys, xs = np.nonzero(hole)
            ring = ndimage.binary_dilation(hole, iterations=2) & ~hole & (T[0] >= 0)
            v, c = np.unique(m["layer"][T[0][ring]], return_counts=True)
            keep = lib.TWO_SIDED; lib.TWO_SIDED = set(lib.SUB.values()); T2 = raster(m, st, camera(yaw))[0]; lib.TWO_SIDED = keep
            behind = T2[0][hole]; bl, bc = np.unique(m["layer"][behind[behind >= 0]], return_counts=True) if (behind >= 0).any() else ([], [])
            out[f"{name}|{st}|{yaw}"] = dict(mm2=round(float(hole.sum() * PXMM2), 3), px=int(hole.sum()), x=[int(xs.min()), int(xs.max())], y=[int(ys.min()), int(ys.max())],
                                             border={str(a): int(b) for a, b in zip(v, c)}, backfaces_behind={str(a): int(b) for a, b in zip(bl, bc)})
        print(name, st, flush=True)
json.dump(out, open("tools/SuiyueHairV2/e12h1/holes.json", "w"), indent=0)
print("cases with holes:", {n: sum(k.startswith(n) for k in out) for n in ("O", "F2")})
