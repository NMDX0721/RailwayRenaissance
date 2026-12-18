"""H2: offline what-if - how much of the remaining leak would disappear if the wall ran further along the lids (virtual quads)."""
import sys, io, contextlib
sys.path.insert(0, "tools/SuiyueHairV2/e12h1"); sys.path.insert(0, "tools/SuiyueHairV2/e12h2")
import numpy as np
import lib, analyze
src = open("tools/SuiyueHairV2/e12h2/boundary.py").read().split("# picture:")[0]
g = {}
lib_lab = lib.LAB
with contextlib.redirect_stdout(io.StringIO()): exec(src, g)
L, W0, w, ids = g["loops"], g["W"], g["w"], g["m"]["ids"]
lib.LAB = "Library/E12H2"; lib.SUB.update({6: "wall", 7: "fill", 8: "skirt"})
h = lib.load("H2"); idx = {int(u): i for i, u in enumerate(h["ids"])}
def vert(wid, island):
    for t in g["skin"]:
        if int(g["m"]["isl"][t]) == island:
            for k in g["m"]["tri"][t]:
                if w[k] == wid: return idx[int(ids[k])]
def pairs(loopB, start, loopF, n):
    out = []
    for j in range(start, min(start + n, len(L[loopB]))):
        b = L[loopB][j]; cand = L[loopF]; d = [np.linalg.norm(W0[c][:2] - W0[b][:2]) for c in cand]; k = int(np.argmin(d))
        if d[k] > 0.3: continue
        out.append((vert(cand[k], 0), vert(b, 2)))
    return out
def count(state, yaw, extra):
    m = dict(h); hide = lib.SUB and None
    tri = np.concatenate([h["tri"], np.array(extra, dtype=h["tri"].dtype).reshape(-1, 3)])
    sub = np.concatenate([h["sub"], np.full(len(extra), 6)])
    m["tri"], m["sub"] = tri, sub
    two = set(lib.SUB.values()); old = set(lib.TWO_SIDED); lib.TWO_SIDED.update(two)
    cam = lib.camera(yaw); T, D, B = lib.raster(m, state, cam, hide=("crease",))
    lib.TWO_SIDED.clear(); lib.TWO_SIDED.update(old)
    S, _ = lib.project(m["states"][state], cam)
    A, Bv, C = S[tri[:, 0]], S[tri[:, 1]], S[tri[:, 2]]
    area = (Bv[:, 0] - A[:, 0]) * (C[:, 1] - A[:, 1]) - (Bv[:, 1] - A[:, 1]) * (C[:, 0] - A[:, 0])
    t = T[0]; back = (t >= 0) & (area[np.maximum(t, 0)] <= 0) & (sub[np.maximum(t, 0)] != 3) & (t < len(h["tri"]))
    lk = analyze.img(f"leak_H2_{state}_y{yaw}"); red = (lk[..., 0] > 160) & (lk[..., 1] < 90) & (lk[..., 2] < 90) & analyze.corner_box(yaw)
    covered = red & (t >= len(h["tri"]))   # pixels Unity saw as leak that a virtual quad now covers
    return f"{(red.sum() - covered.sum()) * analyze.PX:.2f}"
CASES = [("W0_B0", -60), ("W0_B25", -60), ("W0_B75", -60), ("W85_B0", -60), ("W0_B0", -45), ("W85_B0", 45)]
for n in (0, 2, 4, 8):
    extra = []
    for loopB, start, loopF in ((3, 17, 1), (4, None, 5)):
        if loopB == 4:   # upper lid: beyond 4.18 (file order of loop 4 runs inward with growing index)
            start = 18
        p = pairs(loopB, start, loopF, n + 1)
        for (f0, b0), (f1, b1) in zip(p, p[1:]):
            extra += [(f0, f1, b1), (f0, b1, b0)]
    print(f"extend {n:2d} columns (+{len(extra)} tris):", " ".join(f"{s}|{y}:{count(s, y, extra)}" for s, y in CASES), flush=True)
    if n: 
        far = [W0[L[3][min(17 + n, len(L[3]) - 1)]].round(1).tolist(), W0[L[4][min(18 + n, len(L[4]) - 1)]].round(1).tolist()]
        print("    wall would end at lower", far[0], "upper", far[1])
