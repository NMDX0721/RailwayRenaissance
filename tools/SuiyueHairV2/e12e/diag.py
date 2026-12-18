"""E1.2-E1 step 1+2: who owns the measured vertices, and the displacement profile away from the lower lid (D0 = B2-A on E0.2-B, 100 % Blink).
Region data from Library/E11/region.bin (written by SuiyueEyeLabE11Diag). Units mm; x+ = towards the nose, y up, z towards the viewer, relative to the left-eye centre
(Unity world: this eye is world -x; in Blender/model space it is +x)."""
import sys, json, numpy as np, heapq
sys.path.insert(0, "tools/SuiyueHairV2/e11")
from lib import load
R = load(); T = R["tri"]; ids = R["ids"]; isl = R["isl"]; ec = R["ec"]; S = R["S"]; n = len(ids)
P0 = (S["C0"][0] - ec) * 1000; P1 = (S["C100"][0] - ec) * 1000; D = P1 - P0
cls = T[:, 3]; NAME = {0: "skin", 1: "eyeball", 2: "sheet", 3: "margin"}
vcls = [set() for _ in range(n)]
for t in T:
    for v in t[:3]: vcls[v].add(int(t[3]))
def owner(v):
    c = vcls[v]
    return "+".join(NAME[k] for k in sorted(c))
z = np.load("Library/E11/lids_E12B.npz"); upper, lower = z["upper"], z["lower"]
front = P0[:, 2] > -9
def pick(mask, key): i = np.where(mask)[0]; return int(i[np.argmax(key[i])])
pts = {
    "lower_margin_centre": pick(lower & front & (np.abs(P0[:, 0]) < 1.5), P0[:, 1]),
    "cheek_28mm_below(E1.2-D point)": pick(lower & front & (np.abs(P0[:, 0]) < 3) & (np.abs(P0[:, 1] + 28) < 4), P0[:, 2]),
}
ball = np.unique(T[cls == 1, :3]); pb = P0[ball]
skinset = np.unique(T[cls != 1, :3])
for nm, tgt in (("inner_corner", pb[np.argmax(pb[:, 0])]), ("outer_corner", pb[np.argmin(pb[:, 0])])):
    pts[nm] = int(skinset[np.argmin(np.linalg.norm(P0[skinset, :2] - tgt[:2], axis=1))])
print("== 1. ownership of the measured points ==")
out = {}
for nm, v in pts.items():
    r = dict(region_index=v, unity_vertex=int(ids[v]), classes=owner(v), island=int(isl[v]), rest_mm=P0[v].round(2).tolist(), D_mm=D[v].round(2).tolist(), in_lower_mask=bool(lower[v]), in_upper_mask=bool(upper[v]))
    out[nm] = r; print(nm, r)
# ---- graph on skin triangles (classes 0,2,3), welded by rest position so that separate islands are connected where they coincide ----
key = {}; rep = np.arange(n)
for v in range(n):
    k = tuple(np.round(P0[v] / 0.05).astype(int))
    if k in key: rep[v] = key[k]
    else: key[k] = v
adj = [dict() for _ in range(n)]
for t in T[cls != 1]:
    for a, b in ((0, 1), (1, 2), (2, 0)):
        u, w = rep[t[a]], rep[t[b]]
        if u != w: d = np.linalg.norm(P0[u] - P0[w]); adj[u][w] = d; adj[w][u] = d
def geodesic(src):
    dist = np.full(n, np.inf); h = []
    for s in src: dist[s] = 0; heapq.heappush(h, (0, s))
    while h:
        d, u = heapq.heappop(h)
        if d > dist[u]: continue
        for w, c in adj[u].items():
            if d + c < dist[w]: dist[w] = d + c; heapq.heappush(h, (d + c, w))
    return dist[rep]
# lower lid margin = lower-lid vertices whose rest y is the top of their column (the lid edge), front side
lm = np.where(lower & front & (P0[:, 1] > -1.5) & (P0[:, 1] < 4) & (vcls_m := np.array([3 in c or 0 in c for c in vcls])))[0]
# nearest-to-eyeball skin vertices below the eye: rest-y is highest under the eye
src = []
for x in np.arange(-14, 26, 2.0):
    m = np.where(lower & front & (np.abs(P0[:, 0] - x) < 1.5))[0]
    if len(m): src.append(rep[m[np.argmax(P0[m, 1])]])
src = sorted(set(int(s) for s in src))
G = geodesic(src)
print("geodesic sources", len(src), "reachable skin verts", int(np.isfinite(G[skinset]).sum()), "of", len(skinset))
# ---- 2. profile: along the cheek direction (below the lid) in a few x columns ----
SAMP = [0, 2, 5, 10, 15, 20, 25, 30]
prof = {}
print("== 2. displacement vs geodesic distance from the lower lid margin (front skin, columns by x) ==")
for xc in (-8, 0, 8, 16):
    cols = np.where(skinset.size and np.isin(np.arange(n), skinset) & front & (np.abs(P0[:, 0] - xc) < 2.5) & (P0[:, 1] < 4) & np.isfinite(G))[0]
    rows = []
    for g in SAMP:
        m = cols[np.abs(G[cols] - g) < (1.0 if g < 10 else 2.0)]
        if len(m) == 0: rows.append(None); continue
        d = D[m]; rows.append(dict(geo=g, n=len(m), dy=float(d[:, 1].mean()), dx=float(d[:, 0].mean()), dz=float(d[:, 2].mean()), tot=float(np.linalg.norm(d, axis=1).mean()),
                                  islands=sorted(set(int(i) for i in isl[m])), cls=sorted(set(owner(v) for v in m))))
    prof[str(xc)] = rows
    print(f"x={xc}:"); [print("   ", r if r is None else {k: (round(v, 2) if isinstance(v, float) else v) for k, v in r.items()}) for r in rows]
# gradient between neighbouring vertices (edge length-normalised displacement difference), by distance band
grad = []
for u in range(n):
    for w, c in adj[u].items():
        if u < w and c > 0.05 and np.isfinite(G[u]) and np.isfinite(G[w]): grad.append((0.5 * (G[u] + G[w]), np.linalg.norm(D[u] - D[w]) / c))
grad = np.array(grad)
print("== neighbour displacement gradient |dD|/edge (mean / p95 / max) by geodesic band ==")
gb = {}
for a, b in ((0, 5), (5, 10), (10, 15), (15, 20), (20, 30), (30, 45)):
    m = (grad[:, 0] >= a) & (grad[:, 0] < b)
    if m.sum(): gb[f"{a}-{b}"] = [round(float(grad[m, 1].mean()), 3), round(float(np.percentile(grad[m, 1], 95)), 3), round(float(grad[m, 1].max()), 3), int(m.sum())]; print(a, b, gb[f"{a}-{b}"])
# island continuity: coincident (welded) position pairs with different displacement, and the seam list
pair = []
for v in range(n):
    if rep[v] != v: pair.append((int(rep[v]), v, float(np.linalg.norm(D[rep[v]] - D[v])), int(isl[rep[v]]), int(isl[v])))
pair = [p for p in pair if p[3] != p[4]]
print("== coincident vertices from different islands:", len(pair), "; with |dD|>0.5mm:", sum(p[2] > 0.5 for p in pair), "max", max([p[2] for p in pair], default=0))
# region boundary: displacement of the vertices on the free edge of the region (where the region is cut out of the head)
ec_ = {}
for t in T:
    for a, b in ((0, 1), (1, 2), (2, 0)):
        k = tuple(sorted((int(rep[t[a]]), int(rep[t[b]])))); ec_[k] = ec_.get(k, 0) + 1
bnd = sorted(set(v for (a, b), c in ec_.items() if c == 1 for v in (a, b)))
bd = np.linalg.norm(D[bnd], axis=1); r_ = np.linalg.norm(P0[bnd, :2], axis=1)
far = np.array(bnd)[r_ > 38]
print("== region cut-out boundary: far verts (r>38mm) n", len(far), "|D| mean %.2f max %.2f mm" % (np.linalg.norm(D[far], axis=1).mean(), np.linalg.norm(D[far], axis=1).max()) if len(far) else "none")
# per-island stats of the skin that moves > 1 mm and sits below the lid (y < -5)
print("== skin below the lid (rest y < -5, front) by island ==")
isl_stats = {}
for i in sorted(set(isl[(P0[:, 1] < -5) & front & np.isin(np.arange(n), skinset)])):
    m = np.where((isl == i) & (P0[:, 1] < -5) & front & np.isin(np.arange(n), skinset))[0]
    isl_stats[int(i)] = dict(n=len(m), owner=sorted(set(owner(v) for v in m)), mean_dy=float(D[m, 1].mean()), max_dy=float(D[m, 1].max()), y_range=[float(P0[m, 1].min()), float(P0[m, 1].max())])
    print(i, isl_stats[int(i)])
json.dump(dict(points=out, profile=prof, gradient=gb, island_stats=isl_stats, coincident=dict(n=len(pair), over_half_mm=int(sum(p[2] > 0.5 for p in pair)))), open("tools/SuiyueHairV2/e12e/diag.json", "w"), indent=1)
