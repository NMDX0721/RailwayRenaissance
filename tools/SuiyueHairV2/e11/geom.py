"""E1.1 geometry safety on the Unity-skinned world positions (Library/E11/geo_{C,B1,D}.bin).
Reports per blink state: triangle intersections by category and whether the intersection is visible, eyeball pixels / fragments left visible,
near-coplanar visible layers (depth-fight risk), flipped visible skin triangles and over-stretched edges.
Orthographic views: front, outer 45, inner 45. Hair and the other eye are not included (cropped to 45 mm around the left eye)."""
import struct, sys, json, numpy as np

ROOT = "D:/Unity Project/RailwayRenaissance/Library/E11/"
EC = np.array([-0.0481, 1.5451, 0.0595])
NAMES = {0: "skin", 1: "eye", 2: "eye", 3: "lash", 4: "backing", 5: "crease"}   # submesh 1 = disc(s): moving in C, right eye only in B1/D (cropped away)
VIEWS = {"front": 0.0, "outer45": -45.0, "inner45": 45.0}
PX = 0.1  # mm per pixel
STATES = ["B0", "B25", "B50", "B75", "B85", "B90", "B95", "B100", "Wide85_B100", "Smile44_B100", "MouthA80_B100"]


def load(name):
    f = open(ROOT + f"geo_{name}.bin", "rb").read(); o = 0
    def i32():
        nonlocal o; v = struct.unpack_from("<i", f, o)[0]; o += 4; return v
    n = i32(); ids = np.frombuffer(f, "<i4", n, o); o += 4 * n
    nt = i32(); T = np.frombuffer(f, "<i4", nt * 4, o).reshape(nt, 4); o += 16 * nt
    S = {}
    for _ in range(i32()):
        ln = f[o]; o += 1; key = f[o:o + ln].decode(); o += ln
        S[key] = (np.frombuffer(f, "<f4", n * 3, o).reshape(n, 3).astype(float) - EC) * 1000; o += 12 * n
    return ids, T[:, :3], np.array([NAMES[s] for s in T[:, 3]]), S


def view_coords(P, yaw):
    a = np.radians(yaw); d = np.array([np.sin(a), 0, np.cos(a)])           # toward the camera
    r = np.array([-np.cos(a), 0, np.sin(a)]); u = np.array([0, 1.0, 0])    # screen right / up
    return np.stack([P @ r, P @ u, P @ d], 1)


def raster(V, T, x0=-30, x1=30, y0=-22, y1=22):
    w, h = int((x1 - x0) / PX), int((y1 - y0) / PX)
    Z1 = np.full((h, w), -1e9); Z2 = Z1.copy(); I1 = np.full((h, w), -1); I2 = I1.copy()
    for ti, t in enumerate(T):
        a, b, c = V[t]
        u = (np.array([a[0], b[0], c[0]]) - x0) / PX; v = (y1 - np.array([a[1], b[1], c[1]])) / PX
        i0, i1 = max(0, int(np.ceil(u.min()))), min(w - 1, int(u.max())); j0, j1 = max(0, int(np.ceil(v.min()))), min(h - 1, int(v.max()))
        if i1 < i0 or j1 < j0: continue
        d = (u[1] - u[0]) * (v[2] - v[0]) - (u[2] - u[0]) * (v[1] - v[0])
        if abs(d) < 1e-9: continue
        X, Y = np.meshgrid(np.arange(i0, i1 + 1), np.arange(j0, j1 + 1))
        l1 = ((X - u[0]) * (v[2] - v[0]) - (u[2] - u[0]) * (Y - v[0])) / d; l2 = ((u[1] - u[0]) * (Y - v[0]) - (X - u[0]) * (v[1] - v[0])) / d
        ins = (l1 >= -1e-7) & (l2 >= -1e-7) & (l1 + l2 <= 1 + 1e-7)
        if not ins.any(): continue
        z = a[2] + l1 * (b[2] - a[2]) + l2 * (c[2] - a[2])
        s = (slice(j0, j1 + 1), slice(i0, i1 + 1)); z1, z2, i_1, i_2 = Z1[s], Z2[s], I1[s], I2[s]
        top = ins & (z > z1); sec = ins & ~top & (z > z2)
        z2[top] = z1[top]; i_2[top] = i_1[top]; z1[top] = z[top]; i_1[top] = ti
        z2[sec] = z[sec]; i_2[sec] = ti
    return Z1, I1, Z2, I2


def components(mask):
    h, w = mask.shape; seen = np.zeros_like(mask); out = []
    for j, i in zip(*np.nonzero(mask)):
        if seen[j, i]: continue
        stack = [(j, i)]; seen[j, i] = True; n = 0
        while stack:
            a, b = stack.pop(); n += 1
            for p, q in ((a + 1, b), (a - 1, b), (a, b + 1), (a, b - 1)):
                if 0 <= p < h and 0 <= q < w and mask[p, q] and not seen[p, q]: seen[p, q] = True; stack.append((p, q))
        out.append(n * PX * PX)
    return sorted(out, reverse=True)


def candidate_pairs(P, T, cls):
    lo = P[T].min(1); hi = P[T].max(1); cell = 2.0; grid = {}
    for i in range(len(T)):
        a = np.floor(lo[i] / cell).astype(int); b = np.floor(hi[i] / cell).astype(int)
        for x in range(a[0], b[0] + 1):
            for y in range(a[1], b[1] + 1):
                for z in range(a[2], b[2] + 1): grid.setdefault((x, y, z), []).append(i)
    pairs = set()
    for L in grid.values():
        L = np.array(L)
        I, J = np.triu_indices(len(L), 1); A, B = L[I], L[J]
        keep = np.all(lo[A] <= hi[B], 1) & np.all(lo[B] <= hi[A], 1) & ~((cls[A] == cls[B]) & (cls[A] != "skin"))
        pairs.update(zip(A[keep].tolist(), B[keep].tolist()))
    return np.array(sorted(pairs)) if pairs else np.zeros((0, 2), int)


def edge_hits(E0, E1, Tr, eps=1e-6):
    """segment (E0,E1) vs triangle Tr, vectorised; strict interior so shared/touching vertices do not count"""
    d = E1 - E0; e1 = Tr[:, 1] - Tr[:, 0]; e2 = Tr[:, 2] - Tr[:, 0]; p = np.cross(d, e2); det = (e1 * p).sum(1)
    ok = np.abs(det) > 1e-9; inv = np.where(ok, 1 / np.where(ok, det, 1), 0); s = E0 - Tr[:, 0]
    u = (s * p).sum(1) * inv; q = np.cross(s, e1); v = (d * q).sum(1) * inv; t = (e2 * q).sum(1) * inv
    hit = ok & (u > eps) & (v > eps) & (u + v < 1 - eps) & (t > 1e-4) & (t < 1 - 1e-4)
    return hit, E0 + d * t[:, None]


def intersections(P, T, cls, weld):
    C = candidate_pairs(P, T, cls)
    if len(C) == 0: return C, np.zeros((0, 3))
    shared = np.array([len(set(weld[T[a]]) & set(weld[T[b]])) > 0 for a, b in C]); C = C[~shared]
    hit = np.zeros(len(C), bool); pt = np.zeros((len(C), 3))
    for A, B in ((C[:, 0], C[:, 1]), (C[:, 1], C[:, 0])):
        for k in range(3):
            h, p = edge_hits(P[T[A, k]], P[T[A, (k + 1) % 3]], P[T[B]])
            new = h & ~hit; pt[new] = p[new]; hit |= h
    return C[hit], pt[hit]


def visible_point(pt, pair, rasters):
    out = []
    for name, yaw in VIEWS.items():
        v = view_coords(pt[None], yaw)[0]; Z1 = rasters[name][0]
        i = int(round((v[0] + 30) / PX)); j = int(round((22 - v[1]) / PX))
        if 0 <= j < Z1.shape[0] and 0 <= i < Z1.shape[1] and v[2] >= Z1[j, i] - 0.12: out.append(name)
    return out


def main():
    result = {}
    for name in ("C", "B1", "D"):
        ids, T, cls, S = load(name)
        _, weld = np.unique(np.round(S["B0"], 3), axis=0, return_inverse=True); weld = weld.ravel()
        base_pairs = None; base_normals = None
        for st in STATES:
            P = S[st]; ras = {n: raster(view_coords(P, y), T) for n, y in VIEWS.items()}
            C, pt = intersections(P, T, cls, weld)
            keys = {tuple(c) for c in C.tolist()}
            if base_pairs is None: base_pairs = keys
            cat = {}
            for (a, b), p in zip(C.tolist(), pt):
                k = "-".join(sorted((cls[a], cls[b])))
                e = cat.setdefault(k, {"all": 0, "new": 0, "new_visible": 0, "where": []})
                e["all"] += 1
                if (a, b) not in base_pairs:
                    e["new"] += 1
                    if visible_point(p, (a, b), ras): e["new_visible"] += 1; e["where"].append(p.round(1).tolist())
            for e in cat.values():
                w = np.array(e.pop("where"))
                if len(w): e["visible_bbox_x_y"] = [[float(w[:, 0].min()), float(w[:, 0].max())], [float(w[:, 1].min()), float(w[:, 1].max())]]
            row = {"intersections": cat}
            for vn in VIEWS:
                Z1, I1, Z2, I2 = ras[vn]
                c1 = np.where(I1 >= 0, cls[np.maximum(I1, 0)], ""); c2 = np.where(I2 >= 0, cls[np.maximum(I2, 0)], "")
                comp = components(c1 == "eye")
                near = (I1 >= 0) & (I2 >= 0) & (Z1 - Z2 < 0.05) & (c1 != c2)
                nk = {}
                for a, b in zip(c1[near], c2[near]):
                    k = "-".join(sorted((a, b))); nk[k] = nk.get(k, 0) + PX * PX
                row[vn] = {"eye_visible_mm2": round(float(sum(comp)), 1), "eye_pieces": len(comp), "eye_fragments_lt1mm2": sum(1 for x in comp if x < 1),
                           "near_coplanar_mm2": {k: round(v, 2) for k, v in nk.items()}}
            # flips and stretch on skin triangles visible from the front
            n = np.cross(P[T[:, 1]] - P[T[:, 0]], P[T[:, 2]] - P[T[:, 0]]); area = np.linalg.norm(n, axis=1)
            if base_normals is None: base_normals = n
            vis = np.unique(ras["front"][1]); vis = vis[vis >= 0]; vis = vis[cls[vis] == "skin"]
            flip = vis[((view_coords(n[vis], 0)[:, 2] * view_coords(base_normals[vis], 0)[:, 2]) < 0) & (area[vis] > 0.05)]
            E = np.concatenate([T[vis][:, [0, 1]], T[vis][:, [1, 2]], T[vis][:, [2, 0]]])
            l0 = np.linalg.norm(S["B0"][E[:, 0]] - S["B0"][E[:, 1]], axis=1); l = np.linalg.norm(P[E[:, 0]] - P[E[:, 1]], axis=1)
            row["front_visible_skin"] = {"flipped_tris": int(len(flip)), "edges_stretched_over_5x_and_over_4mm": int(((l > 5 * l0) & (l > 4)).sum())}
            result.setdefault(name, {})[st] = row
            f = row["front"]
            print(f"{name:3s} {st:14s} eye {f['eye_visible_mm2']:7.1f} mm2 pieces {f['eye_pieces']} frag {f['eye_fragments_lt1mm2']} | "
                  + " ".join(f"{k}:{v['all']}/{v['new']}/{v['new_visible']}" for k, v in sorted(cat.items()))
                  + f" | coplanar {f['near_coplanar_mm2']} | flip {len(flip)} stretch {row['front_visible_skin']['edges_stretched_over_5x_and_over_4mm']}", flush=True)
    json.dump(result, open(ROOT + "geom.json", "w"), indent=1)


main()
