"""H2-B1 verification: leaks (surface first seen from behind), aperture / sclera coverage, new-face geometry, seam continuity.
Inputs: Library/E12H2 (renders + geo_F2/geo_H2). Outputs: leaks.json, aperture.json, geometry.json next to this script."""
import sys, json, math
sys.path.insert(0, "tools/SuiyueHairV2/e12h1")
import numpy as np
from PIL import Image
from scipy import ndimage
import lib
lib.LAB = "Library/E12H2"; lib.SUB.update({6: "wall", 7: "fill", 8: "skirt"})
from lib import load, camera, project, EC

OUT = "tools/SuiyueHairV2/e12h2"; SH = "Library/E12H2/shots"
YAWS = [0, 45, 60, 75, 85, -45, -60, -75]
STATES = [f"W{w}_B{b}" for w in (0, 85, 100) for b in (0, 25, 50, 75, 85, 90, 95, 100)] + [f"{p}_B{b}" for b in (0, 50, 100) for p in ("Smile44", "MouthA80")]
PX = 0.1 * 0.1   # mm2 per pixel (0.0999 mm/px at 700 px, fov 8, 0.5 m)
img = lambda f: np.array(Image.open(f"{SH}/{f}.png").convert("RGB")).astype(int)

def corner_box(yaw):
    """screen box of the outer-corner volume (x -20..-7, y -17..17, z -14..6 mm around the eye centre)"""
    c = np.array([[x, y, z] for x in (-20, -7) for y in (-17, 17) for z in (-14, 6)]) / 1000 + EC
    S, _ = project(c, camera(yaw)); lo = np.clip(S.min(0).astype(int), 0, 699); hi = np.clip(np.ceil(S.max(0)).astype(int), 1, 700)
    m = np.zeros((700, 700), bool); m[lo[1]:hi[1], lo[0]:hi[0]] = True; return m

def leaks():
    out = {}; boxes = {y: corner_box(y) for y in YAWS}
    for v in ("F2", "H2", "F2nb", "H2nb", "H2ns"):
        for s in STATES:
            for y in YAWS:
                lk = img(f"leak_{v}_{s}_y{y}"); red = (lk[..., 0] > 160) & (lk[..., 1] < 90) & (lk[..., 2] < 90)
                rec = dict(corner=round(float((red & boxes[y]).sum()) * PX, 2), all=round(float(red.sum()) * PX, 2))
                if v != "H2ns":
                    r = img(f"{v}_{s}_y{y}"); bg = np.abs(r - np.array([235, 235, 240])).sum(-1) <= 6
                    lab, n = ndimage.label(bg); border = set(lab[0]) | set(lab[-1]) | set(lab[:, 0]) | set(lab[:, -1])
                    enclosed = bg & ~np.isin(lab, list(border))
                    rec.update(bg_through=round(float((red & bg & boxes[y]).sum()) * PX, 2), bg_enclosed=round(float((enclosed & boxes[y]).sum()) * PX, 2))
                out[f"{v}|{s}|{y}"] = rec
        print(v, "leaks done", flush=True)
    json.dump(out, open(f"{OUT}/leaks.json", "w")); return out

def is_col(a, c): return (np.abs(a - np.array(c)).sum(-1) < 90)

def aperture():
    out = {}
    for s in STATES:
        for y in YAWS:
            a, b = img(f"flat_F2_{s}_y{y}"), img(f"flat_H2_{s}_y{y}"); box = corner_box(y)
            ea, eb = is_col(a, (0, 255, 0)), is_col(b, (0, 255, 0))
            lost, gained = ea & ~eb, eb & ~ea
            real = img(f"F2_{s}_y{y}"); white = (real.min(-1) > 150) & ((real.max(-1) - real.min(-1)) < 30) & ea     # eye white of the painted disc as F2 shows it
            rec = dict(eye_F2=round(float(ea.sum()) * PX, 1), eye_H2=round(float(eb.sum()) * PX, 1), lost=round(float(lost.sum()) * PX, 2), gained=round(float(gained.sum()) * PX, 2),
                       white_F2=round(float(white.sum()) * PX, 1), white_lost=round(float((white & lost).sum()) * PX, 2),
                       lost_by={n: round(float((lost & is_col(b, c)).sum()) * PX, 2) for n, c in (("wall", (0, 0, 255)), ("fill", (255, 255, 0)), ("skirt", (128, 0, 128)), ("skin", (153, 153, 153)))})
            # how far into the aperture the new faces reach (mm): distance of every lost pixel from the nearest non-eye pixel of F2
            rec["lost_depth_max"] = round(float(ndimage.distance_transform_edt(ea)[lost].max()) * 0.1, 2) if lost.any() else 0.0
            out[f"{s}|{y}"] = rec
    json.dump(out, open(f"{OUT}/aperture.json", "w")); return out

# ---------------------------------------------------------------- geometry
def seg_tri(P, Q, T, eps=1e-4):
    """does segment P[i]->Q[i] cross the interior of triangle T[j]?  -> (i, j) boolean matrix"""
    d = (Q - P)[:, None, :]; e1 = (T[:, 1] - T[:, 0])[None]; e2 = (T[:, 2] - T[:, 0])[None]
    h = np.cross(d, e2); a = (e1 * h).sum(-1)
    with np.errstate(all="ignore"):
        f = 1.0 / a; s = P[:, None, :] - T[None, :, 0, :]; u = f * (s * h).sum(-1); q = np.cross(s, np.broadcast_to(e1, s.shape)); v = f * (d * q).sum(-1); t = f * (e2 * q).sum(-1)
    return (np.abs(a) > 1e-9) & (u > eps) & (v > eps) & (u + v < 1 - eps) & (t > eps) & (t < 1 - eps)

def crossings(A, B):
    """pairs (i of A, j of B) whose triangles really pass through each other"""
    hit = np.zeros((len(A), len(B)), bool)
    for k in range(3):
        hit |= seg_tri(A[:, k], A[:, (k + 1) % 3], B)
        hit |= seg_tri(B[:, k], B[:, (k + 1) % 3], A).T
    return hit

def geometry():
    m = load("H2"); sub = m["sub"]; names = np.array([lib.SUB[s] for s in sub]); tri = m["tri"]
    rest = (m["states"]["W0_B0"] - EC) * 1000
    weld = np.unique(np.round(rest * 1000).astype(int), axis=0, return_inverse=True)[1].ravel()
    new = np.nonzero(np.isin(names, ["wall", "fill", "skirt"]))[0]
    near = np.nonzero(np.linalg.norm(rest[tri].mean(1) - np.array([-12, 0, -5]), axis=1) < 26)[0]
    out = {}
    def normals(P, ids):
        T = P[tri[ids]]; n = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]); L = np.linalg.norm(n, axis=1); return n / np.maximum(L, 1e-12)[:, None], L / 2
    n0, a0 = normals(rest, new)
    edges0 = np.stack([np.linalg.norm(rest[tri[new][:, i]] - rest[tri[new][:, (i + 1) % 3]], axis=1) for i in range(3)], 1)
    for s in STATES:
        P = (m["states"][s] - EC) * 1000
        n, a = normals(P, new)
        edges = np.stack([np.linalg.norm(P[tri[new][:, i]] - P[tri[new][:, (i + 1) % 3]], axis=1) for i in range(3)], 1)
        ratio = edges / np.maximum(edges0, 0.05)
        flipped = ((n * n0).sum(1) < 0) & (a > 0.01) & (a0 > 0.01)
        rec = dict(flipped={k: int((flipped & (names[new] == k)).sum()) for k in ("wall", "fill", "skirt")},
                   collapsed=int(((a < 0.005) & (a0 >= 0.005)).sum()), max_edge_mm=round(float(edges.max()), 2), max_stretch=round(float(ratio.max()), 2), area=round(float(a.sum()), 1))
        cross = {}
        T = P[tri]
        for k in ("wall", "fill", "skirt"):
            mine = new[names[new] == k]
            if not len(mine): continue
            hit = crossings(T[mine], T[near])
            share = np.array([[len(set(weld[tri[i]]) & set(weld[tri[j]])) > 0 for j in near] for i in mine]) if s == STATES[0] else shared[k]
            if s == STATES[0]: shared[k] = share
            hit &= ~share
            partners = names[near][np.nonzero(hit)[1]]
            cross[k] = {p: int((partners == p).sum()) for p in np.unique(partners)}
        rec["crossing_pairs"] = cross
        out[s] = rec
        print(s, rec["flipped"], rec["max_stretch"], cross, flush=True)
    # seams: every wall vertex that copies a sheet vertex must stay on it in every state
    sheet = np.nonzero(names == "skin")[0]; sheet_v = np.unique(tri[sheet])
    wall_v = np.unique(tri[names == "wall"])
    d0 = np.linalg.norm(rest[wall_v][:, None] - rest[sheet_v][None], axis=2); match = d0.argmin(1); exact = d0.min(1) < 1e-3
    worst = max(float(np.linalg.norm(((m["states"][s] - EC) * 1000)[wall_v[exact]] - ((m["states"][s] - EC) * 1000)[sheet_v[match[exact]]], axis=1).max()) for s in STATES)
    # the interpolated ones (upper corner, notch): distance to the nearest sheet edge
    E = np.array([[t[i], t[(i + 1) % 3]] for t in tri[np.isin(names, ["skin", "fill"])] for i in range(3)])
    def dist_to_edges(P, q):
        a, b = P[E[:, 0]], P[E[:, 1]]; ab = b - a; t = np.clip(((q - a) * ab).sum(1) / np.maximum((ab * ab).sum(1), 1e-12), 0, 1); return float(np.linalg.norm(a + t[:, None] * ab - q, axis=1).min())
    loose = wall_v[~exact]; gap = max([dist_to_edges((m["states"][s] - EC) * 1000, ((m["states"][s] - EC) * 1000)[v]) for s in STATES for v in loose] + [0.0])
    out["seam"] = dict(wall_vertices=int(len(wall_v)), exact_copies=int(exact.sum()), max_drift_exact_mm=round(worst, 5), interpolated=int((~exact).sum()), max_gap_interpolated_mm=round(gap, 3))
    print(out["seam"])
    json.dump(out, open(f"{OUT}/geometry.json", "w"), indent=1)

shared = {}
if __name__ == "__main__":
    what = sys.argv[1:] or ["geometry", "leaks", "aperture"]
    for w in what: {"geometry": geometry, "leaks": leaks, "aperture": aperture}[w]()
