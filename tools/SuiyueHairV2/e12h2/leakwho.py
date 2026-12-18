"""H2: which triangles are seen from behind where the leak pass is red (offline raster, everything two-sided)."""
import sys, collections
sys.path.insert(0, "tools/SuiyueHairV2/e12h1"); sys.path.insert(0, "tools/SuiyueHairV2/e12h2")
import numpy as np
from PIL import Image
from analyze import corner_box, img
import lib
from lib import raster, camera, EC
from layers import classify

def who(v, state, yaw, verbose=True):
    lib.SUB.update({6: "wall", 7: "fill", 8: "skirt"}); lib.TWO_SIDED.update(set(lib.SUB.values()))
    geo = "F2" if v.startswith("F2") else "H2"; m = classify(lib.load(geo))
    hide = ["crease"] + (["backing"] if v.endswith("nb") else []) + (["skirt"] if v == "H2ns" else [])
    T, D, B = raster(m, state, camera(yaw), hide=tuple(hide))
    lk = img(f"leak_{v}_{state}_y{yaw}"); red = (lk[..., 0] > 160) & (lk[..., 1] < 90) & (lk[..., 2] < 90) & corner_box(yaw)
    res = collections.Counter(); tris = collections.Counter(); behind = collections.Counter()
    for y, x in zip(*np.nonzero(red)):
        t = T[0][y, x]
        if t < 0: res["none"] += 1; continue
        name = m["layer"][t]; res[f"{name}/isl{m['isl'][t]}"] += 1; tris[(name, int(m["src"][t]))] += 1
        t2 = T[1][y, x]; behind[m["layer"][t2] if t2 >= 0 else "background"] += 1
    if verbose:
        print(v, state, yaw, "red px", int(red.sum()), "first hit (from behind):", dict(res.most_common()), "| next surface:", dict(behind.most_common()))
        P = (m["states"][state] - EC) * 1000
        for (name, src), n in tris.most_common(6):
            t = next(i for i in np.nonzero(m["layer"] == name)[0] if m["src"][i] == src)
            print(f"    {name} tri {src}: {n} px, unity verts {[int(m['ids'][k]) for k in m['tri'][t]]} at {P[m['tri'][t]].round(1).tolist()}")
    return res

if __name__ == "__main__":
    for a in sys.argv[1:]:
        v, s, y = a.split(":"); who(v, s, int(y))
