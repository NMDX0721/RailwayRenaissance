"""H1: which mesh triangles (submesh, index inside the submesh) own each defect, plus the normal angle across the painted-skin edge."""
import json, sys, numpy as np
from PIL import Image
from scipy import ndimage
sys.path.insert(0, "tools/SuiyueHairV2/e12h1")
from lib import *
from layers import classify
from attribute import categories, CATS

M = {n: classify(load(n)) for n in ("O", "F2")}
VIEWS = [("W0_B0", 0), ("W0_B0", 45), ("W0_B0", -45), ("W85_B0", 0), ("W85_B0", 45), ("W0_B50", 0), ("W0_B75", 45), ("W0_B95", 0)]
out = {}
for name, m in M.items():
    acc = {}
    for st, yaw in VIEWS:
        cat, T, D, B = categories(m, st, yaw)
        for c in ("ball_skin", "ball_oldlash_white", "backing", "island"):
            s = cat == CATS.index(c); acc.setdefault(c, []).append(T[0][s])
        u = np.array(Image.open(f"{LAB}/shots/{name}_{st}_y{yaw}.png").convert("RGB"), int)
        bg = np.abs(u - np.array([235, 235, 240])).max(2) <= 2; L, k = ndimage.label(bg)
        hole = bg & ~np.isin(L, np.unique(np.concatenate([L[0], L[-1], L[:, 0], L[:, -1]])))
        ring = ndimage.binary_dilation(hole, iterations=2) & ~hole & (T[0] >= 0); acc.setdefault("hole_border", []).append(T[0][ring])
    for c, v in acc.items():
        ids, n = np.unique(np.concatenate(v), return_counts=True)
        rows = sorted(zip(n.tolist(), ids.tolist()), reverse=True)
        per = {}
        for px, i in rows:
            if px < 4: continue
            key = f"submesh{int(m['sub'][i])}_{SUB[int(m['sub'][i])]}" + (f"_island{int(m['isl'][i])}({m['islsize'][int(m['isl'][i])]}tris)" if m["isl"][i] >= 0 else "") + f"_{m['layer'][i]}"
            per.setdefault(key, []).append(int(m["src"][i]))
        out[f"{name}|{c}"] = {k: dict(count=len(v), tris=v[:40]) for k, v in per.items()}
# geometric normal angle between the painted-skin triangle and the neighbouring face-skin triangle on screen
for name, m in M.items():
    cat, T, D, B = categories(m, "W0_B0", 0); P = m["states"]["W0_B0"][m["tri"]]
    N = np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]); N /= np.linalg.norm(N, axis=1)[:, None] + 1e-30
    ring = cat == CATS.index("ball_skin"); skin = np.isin(cat, [CATS.index(n) for n in ("face", "lid_up", "lid_low")])
    ang = []
    for dy, dx in ((0, 6), (6, 0), (0, -6), (-6, 0)):
        other = np.roll(T[0], (dy, dx), (0, 1)); sk = np.roll(skin, (dy, dx), (0, 1)); s = ring & sk
        ang += np.degrees(np.arccos(np.clip(np.abs((N[T[0][s]] * N[other[s]]).sum(1)), 0, 1))).tolist()
    out[f"{name}|normal_angle_deg_ring_vs_skin"] = [round(float(np.percentile(ang, q)), 1) for q in (25, 50, 75)]
json.dump(out, open("tools/SuiyueHairV2/e12h1/defect_tris.json", "w"), indent=1)
for k, v in out.items():
    print(k, v if "angle" in k else {a: (b["count"], b["tris"][:5]) for a, b in v.items()})
