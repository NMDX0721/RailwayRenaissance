"""E1.2-F2 geometry regression (D0 vs F2; side view added to the visibility test) on the Unity-skinned positions (same checker as e11/geom.py). All four variants share the same triangles, so a pair
is NEW when D0 does not have it at the same state, and VISIBLE when its crossing point is the front-most surface from front / outer45 / inner45.
Also: eyeball area and fragments left visible, flipped / strongly stretched front-visible skin (relative to rest), split above / below the eye."""
import json
exec(open("tools/SuiyueHairV2/e11/geom.py", encoding="utf-8").read().replace("\nmain()\n", "\n"))
STATES = ["B0", "B25", "B50", "B75", "B85", "B90", "B95", "B100", "Wide85_B100", "Smile44_B100", "MouthA80_B100"]
res = {}; ref = {}
VIEWS["side"] = -85.0
for name in ("D0", "F2"):
    ids, T, cls, S = load(name)
    _, weld = np.unique(np.round(S["B0"], 3), axis=0, return_inverse=True); weld = weld.ravel()
    n0 = np.cross(S["B0"][T[:, 1]] - S["B0"][T[:, 0]], S["B0"][T[:, 2]] - S["B0"][T[:, 0]])
    for st in STATES:
        P = S[st]; ras = {n: raster(view_coords(P, y), T) for n, y in VIEWS.items()}
        C, pt = intersections(P, T, cls, weld); keys = {tuple(c) for c in C.tolist()}
        if name == "D0": ref[st] = keys
        new = [(c, p) for c, p in zip(C.tolist(), pt) if tuple(c) not in ref[st]]
        nv = [(c, p) for c, p in new if visible_point(p, c, ras)]
        row = {"pairs": len(keys), "new_vs_D0": len(new), "new_visible": len(nv), "gone_vs_D0": len(ref[st] - keys), "persisting": len(keys & ref[st])}
        cat = {}
        for c, p in nv:
            k = "-".join(sorted((cls[c[0]], cls[c[1]]))); cat[k] = cat.get(k, 0) + 1
        row["new_visible_by_kind"] = cat
        for vn in VIEWS:
            Z1, I1 = ras[vn][:2]; c1 = np.where(I1 >= 0, cls[np.maximum(I1, 0)], ""); comp = components(c1 == "eye")
            row[vn] = (round(float(sum(comp)), 1), len(comp))
        nn = np.cross(P[T[:, 1]] - P[T[:, 0]], P[T[:, 2]] - P[T[:, 0]]); area = np.linalg.norm(nn, axis=1)
        vis = np.unique(ras["front"][1]); vis = vis[vis >= 0]; vis = vis[cls[vis] == "skin"]
        flip = vis[((nn[vis][:, 2] * n0[vis][:, 2]) < 0) & (area[vis] > 0.05)]
        E = np.concatenate([T[vis][:, [0, 1]], T[vis][:, [1, 2]], T[vis][:, [2, 0]]])
        l0 = np.linalg.norm(S["B0"][E[:, 0]] - S["B0"][E[:, 1]], axis=1); l = np.linalg.norm(P[E[:, 0]] - P[E[:, 1]], axis=1)
        st_ = (l > 3 * l0) & (l > 3)
        lowe = (S["B0"][E[:, 0], 1] < -2) & (l0 > 0.3); row["max_stretch_lower_skin"] = [round(float((l[lowe] / l0[lowe]).max()), 2), int((l[lowe] / l0[lowe] > 2.0).sum()), int((l[lowe] / l0[lowe] > 2.5).sum())]
        row["flip_upper_lower"] = (int((P[T[flip]].mean(1)[:, 1] > S["B0"][T[flip]].mean(1)[:, 1] - 1e9).sum() and (S["B0"][T[flip]].mean(1)[:, 1] >= 0).sum()), int((S["B0"][T[flip]].mean(1)[:, 1] < 0).sum()))
        row["stretch3x_upper_lower"] = (int((S["B0"][E[st_, 0], 1] >= 0).sum()), int((S["B0"][E[st_, 0], 1] < 0).sum()))
        res.setdefault(name, {})[st] = row
        print(f"{name} {st:14s} pairs {row['pairs']:4d} new {row['new_vs_D0']:3d} newVisible {row['new_visible']:3d} {cat} | eye mm2/pieces F {row['front']} O45 {row['outer45']} I45 {row['inner45']} | flip up/low {row['flip_upper_lower']} stretch3x up/low {row['stretch3x_upper_lower']}", flush=True)
json.dump(res, open("tools/SuiyueHairV2/e12f2/geom.json", "w"), indent=1)
