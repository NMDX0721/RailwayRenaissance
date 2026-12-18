"""Motion quality of the NEW faces (wall, fill, skirt) on Unity-posed geometry.
  rotated    normal reversed against the rest pose (can be legitimate turning of the lid margin)
  folded     doubled back onto a neighbouring face (normals of two faces sharing an edge more than 150 deg apart)
  collapsed  area < 0.005 mm2 while >= 0.005 mm2 at rest
  crossings  triangle pairs that pass through each other (shared rest-position vertices excluded), by partner:
             own_lid / other_lid (closure overlap, expected) / wall_wall / eyeball / backing (hidden helper) / other,
             and how many go deeper than 0.05 mm
  python geometry.py <geo dir> <out.json> V1,V2,..."""
import sys, json
sys.path.insert(0, "tools/SuiyueHairV2/e12h1"); sys.path.insert(0, "tools/SuiyueHairV2/e12h2")
import numpy as np
import lib
from lib import load, EC
from layers import classify
import analyze

STATES = [f"W{w}_B{b}" for w in (0, 85, 100) for b in (0, 25, 50, 75, 85, 90, 95, 100)] + [f"{p}_B{b}" for b in (0, 50, 100) for p in ("Smile44", "MouthA80")]
NEW = ("wall", "fill", "skirt")

def depth_of(A, B):
    """how far the edges of one triangle poke through the plane of the other, for a pair already known to cross"""
    best = 0.0
    for S, T in ((A, B), (B, A)):
        n = np.cross(T[1] - T[0], T[2] - T[0]); n /= max(np.linalg.norm(n), 1e-12)
        d = (S - T[0]) @ n
        for i, j in ((0, 1), (1, 2), (2, 0)):
            if d[i] * d[j] < 0 and analyze.seg_tri(S[i:i + 1], S[j:j + 1], T[None])[0, 0]: best = max(best, min(abs(d[i]), abs(d[j])))
    return best

def run(geo, variants):
    lib.LAB = geo; lib.SUB.update({6: "wall", 7: "fill", 8: "skirt"}); out = {}
    for v in variants:
        m = classify(load(v)); tri = m["tri"]; names = np.array([lib.SUB[s] for s in m["sub"]]); lay = m["layer"]
        P = {s: (m["states"][s] - EC) * 1000 for s in STATES}; rest = P["W0_B0"]; w = m["weld"]
        new = np.nonzero(np.isin(names, NEW))[0]
        near = np.nonzero(np.linalg.norm(rest[tri].mean(1) - np.array([-11, 0, -4]), axis=1) < 30)[0]
        share = np.array([[len(set(w[tri[i]]) & set(w[tri[j]])) > 0 for j in near] for i in new])
        dy = (P["W0_B100"] - rest)[:, 1]
        def lid(t):
            d = dy[tri[t]]
            return "up" if d.min() < -0.5 else "low" if d.max() > 0.5 else "hinge"
        lids = {int(t): lid(t) for t in np.union1d(new, near)}
        # neighbours of a new face across an edge (welded at rest): other new faces and front-sheet skin
        edge = {}
        for t in np.union1d(new, near[names[near] == "skin"]):
            q = w[tri[t]]
            for i in range(3): edge.setdefault(tuple(sorted((q[i], q[(i + 1) % 3]))), []).append(int(t))
        adj = [(a, b) for l in edge.values() for k, a in enumerate(l) for b in l[k + 1:] if names[a] in NEW or names[b] in NEW]
        def normals(X):
            T = X[tri]; n = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]); L = np.linalg.norm(n, axis=1); return n / np.maximum(L, 1e-12)[:, None], L / 2
        n0, a0 = normals(rest)
        L0 = np.stack([np.linalg.norm(rest[tri[new][:, i]] - rest[tri[new][:, (i + 1) % 3]], axis=1) for i in range(3)], 1)
        rec_v = {}
        for s in STATES:
            X = P[s]; n, a = normals(X)
            L1 = np.stack([np.linalg.norm(X[tri[new][:, i]] - X[tri[new][:, (i + 1) % 3]], axis=1) for i in range(3)], 1)
            rotated = [int(t) for t in new if n[t] @ n0[t] < 0 and a[t] > 0.01 and a0[t] > 0.01]
            folded = set()
            for i, j in adj:
                if a[i] > 0.01 and a[j] > 0.01 and n[i] @ n[j] < -0.866 and not n0[i] @ n0[j] < -0.866: folded.add((i, j))
            collapsed = [int(t) for t in new if a[t] < 0.005 and a0[t] >= 0.005]
            with np.errstate(all="ignore"): hit = analyze.crossings(X[tri[new]], X[tri[near]]) & ~share
            cats = {}; deep = {}; seen = set()
            for i, j in zip(*np.nonzero(hit)):
                p, q = int(new[i]), int(near[j])
                if (min(p, q), max(p, q)) in seen: continue
                seen.add((min(p, q), max(p, q)))
                kind = names[q]
                if kind in NEW and kind != "skirt" and names[p] != "skirt": c = "wall_wall"
                elif kind in ("eyeball", "eye_rest"): c = "eyeball"
                elif kind == "backing": c = "backing"
                elif kind == "skin" and lay[q] in ("lid_up", "lid_low"):
                    ql = "up" if lay[q] == "lid_up" else "low"; c = "own_lid" if ql == lids[p] else "other_lid"
                else: c = "other"
                cats[c] = cats.get(c, 0) + 1
                if depth_of(X[tri[p]], X[tri[q]]) > 0.05: deep[c] = deep.get(c, 0) + 1
            rec_v[s] = dict(rotated=len(rotated), folded=len(folded), collapsed=len(collapsed), rest_slivers=int(((a0[new] < 0.02) & (a0[new] >= 0.005)).sum()),
                            max_stretch=round(float((L1 / np.maximum(L0, 0.05)).max()), 2), max_edge_mm=round(float(L1.max()), 2),
                            area=round(float(a[new].sum()), 1), cross=cats, deep=deep,
                            rotated_tris=rotated, collapsed_tris=collapsed, folded_pairs=sorted(folded),
                            cross_pairs=sorted((int(new[i]), int(near[j])) for i, j in zip(*np.nonzero(hit))))
            print(v, s, "rot", len(rotated), "fold", len(folded), "coll", len(collapsed), "cross", cats, "deep", deep, flush=True)
        # continuity: wall vertices against the sheet edges they copy
        sheet = np.unique(tri[names == "skin"]); wv = np.unique(tri[names == "wall"])
        d0 = np.linalg.norm(rest[wv][:, None] - rest[sheet][None], axis=2); match = d0.argmin(1); exact = d0.min(1) < 1e-3
        front = rest[wv][:, 2] - rest[sheet[match]][:, 2]
        isl = {}
        for t in np.nonzero(names == "skin")[0]:
            for u in tri[t]: isl[int(u)] = int(m["isl"][t])
        sheet_of = np.array([isl[int(sheet[k])] for k in match])          # island 0 = front sheet, island 2 = back sheet
        def gaps(sel): return {s: round(float(np.linalg.norm(P[s][wv[sel]] - P[s][sheet[match[sel]]], axis=1).max()), 4) if sel.any() else 0.0 for s in STATES}
        rec_v["seam"] = dict(wall_vertices=int(len(wv)), exact_at_rest=int(exact.sum()), front_gap=gaps(exact & (sheet_of == 0)), back_gap=gaps(exact & (sheet_of != 0)))
        out[v] = rec_v
    return out

if __name__ == "__main__":
    json.dump(run(sys.argv[1], sys.argv[3].split(",")), open(sys.argv[2], "w"))
