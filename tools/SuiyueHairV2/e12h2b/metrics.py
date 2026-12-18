"""H2-B2 measurements. Five separate quantities - none of them is "the hole area":
  m1 enclosed   real Cull Back materials: background pixels completely surrounded by the head
  m2 outline    real materials: background pixels connected to the outside background AND whose ray first meets a back face
                (a notch / see-through gap on the contour)
  m3 backface   diagnostic: every pixel whose first hit (no culling) is a back face, whether or not the game view shows anything odd
  m4 under      eyeball disc seen although the same disc point is covered by skin in the front view (looking in under a lid)
  m5 extra      normal eye white of F2 (not of kind m4) that the candidate's NEW faces now cover
All inside two screen boxes: 'old' = H2-B1's corner volume (independent control), 'wide' = covers every new face.
  python metrics.py <render dir> <geo dir> <out.json> V1,V2,... [leak|full]"""
import sys, json, math
sys.path.insert(0, "tools/SuiyueHairV2/e12h1")
import numpy as np
from PIL import Image
from scipy import ndimage
import lib
from lib import camera, project, EC

YAWS = [0, 45, 60, 75, 85, -45, -50, -55, -60, -65, -70, -75]
STATES = [f"W{w}_B{b}" for w in (0, 85, 100) for b in (0, 25, 50, 75, 85, 90, 95, 100)] + [f"{p}_B{b}" for b in (0, 50, 100) for p in ("Smile44", "MouthA80")]
PX = 0.01                                     # mm2 per pixel
BOXES = dict(old=((-20, -7), (-17, 17), (-14, 6)), wide=((-20, -2), (-18, 17), (-14, 9)))

def box(yaw, which):
    (x0, x1), (y0, y1), (z0, z1) = BOXES[which]
    c = np.array([[x, y, z] for x in (x0, x1) for y in (y0, y1) for z in (z0, z1)]) / 1000 + EC
    S, _ = project(c, camera(yaw)); lo = np.clip(S.min(0).astype(int), 0, 699); hi = np.clip(np.ceil(S.max(0)).astype(int), 1, 700)
    m = np.zeros((700, 700), bool); m[lo[1]:hi[1], lo[0]:hi[0]] = True; return m

def states_in(d, v):
    import os
    return [s for s in STATES if os.path.exists(f"{d}/leak_{v}_{s}_y0.png")]

def img(d, f): return np.array(Image.open(f"{d}/{f}.png").convert("RGB")).astype(int)
def red_of(a): return (a[..., 0] > 160) & (a[..., 1] < 90) & (a[..., 2] < 90)
def is_col(a, c): return np.abs(a - np.array(c)).sum(-1) < 90

def leaks(d, variants):
    out = {}; B = {(y, w): box(y, w) for y in YAWS for w in BOXES}
    for v in variants:
        for s in states_in(d, v):
            for y in YAWS:
                real = img(d, f"{v}_{s}_y{y}"); red = red_of(img(d, f"leak_{v}_{s}_y{y}"))
                bg = np.abs(real - np.array([235, 235, 240])).sum(-1) <= 6
                lab, _ = ndimage.label(bg); border = set(lab[0]) | set(lab[-1]) | set(lab[:, 0]) | set(lab[:, -1])
                enclosed = bg & ~np.isin(lab, list(border)); outline = red & bg & ~enclosed
                out[f"{v}|{s}|{y}"] = {w: [round(float((x & B[y, w]).sum()) * PX, 2) for x in (enclosed, outline, red)] for w in BOXES}
        print(v, "done", flush=True)
    return out

def skin_cover(m, state):
    """front (orthographic, along -z) coverage test against the front-facing skin of one geometry"""
    P = m["states"][state]; T = P[m["tri"][m["sub"] == 0]]
    a, b, c = T[:, 0], T[:, 1], T[:, 2]
    n = np.cross(b - a, c - a); keep = (n[:, 2] > 0) & (np.abs(T[:, :, 0] - EC[0]).max(1) < 0.04) & (np.abs(T[:, :, 1] - EC[1]).max(1) < 0.04)
    T = T[keep]; res = 0.0001                                   # 0.1 mm grid in XY, 70 x 70 mm
    n_ = 700; Z = np.full((n_, n_), -np.inf); org = EC[:2] - 0.035
    for t in T:
        p = (t[:, :2] - org) / res; lo = np.floor(p.min(0)).astype(int); hi = np.ceil(p.max(0)).astype(int)
        x0, y0 = max(lo[0], 0), max(lo[1], 0); x1, y1 = min(hi[0], n_ - 1), min(hi[1], n_ - 1)
        if x1 < x0 or y1 < y0: continue
        X, Y = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
        ar = (p[1, 0] - p[0, 0]) * (p[2, 1] - p[0, 1]) - (p[1, 1] - p[0, 1]) * (p[2, 0] - p[0, 0])
        if abs(ar) < 1e-9: continue
        w0 = ((p[2, 0] - p[1, 0]) * (Y - p[1, 1]) - (p[2, 1] - p[1, 1]) * (X - p[1, 0])) / ar
        w1 = ((p[0, 0] - p[2, 0]) * (Y - p[2, 1]) - (p[0, 1] - p[2, 1]) * (X - p[2, 0])) / ar
        w2 = 1 - w0 - w1; inside = (w0 >= 0) & (w1 >= 0) & (w2 >= 0)
        z = w0 * t[0, 2] + w1 * t[1, 2] + w2 * t[2, 2]
        sl = (slice(y0, y1 + 1), slice(x0, x1 + 1)); Z[sl] = np.where(inside & (z > Z[sl]), z, Z[sl])
    return Z, org, res

def eyeball_points(m, state, yaw, mask):
    """3D points of the eyeball disc at the given screen pixels (ray cast against the disc triangles only)"""
    P = m["states"][state]; T = P[m["tri"][m["sub"] == 2]]; cam = camera(yaw)
    ys, xs = np.nonzero(mask); k = cam["k"]
    dirs = cam["f"][None] + ((xs + 0.5 - 350) / k)[:, None] * cam["r"][None] - ((ys + 0.5 - 350) / k)[:, None] * cam["u"][None]
    best = np.full(len(xs), np.inf)
    S, _ = project(P, cam); tri = m["tri"][m["sub"] == 2]; lo = S[tri].min(1); hi = S[tri].max(1)
    px = np.stack([xs + 0.5, ys + 0.5], 1)
    for i, t in enumerate(T):
        sel = np.nonzero((px[:, 0] >= lo[i, 0] - 1) & (px[:, 0] <= hi[i, 0] + 1) & (px[:, 1] >= lo[i, 1] - 1) & (px[:, 1] <= hi[i, 1] + 1))[0]
        if not len(sel): continue
        e1, e2 = t[1] - t[0], t[2] - t[0]; d = dirs[sel]; h = np.cross(d, e2); a = h @ e1
        with np.errstate(all="ignore"):
            f = 1 / a; s = cam["pos"] - t[0]; u = f * (h @ s); q = np.cross(s, e1); vv = f * (d @ q); tt = f * (e2 @ q)
        ok = (np.abs(a) > 1e-14) & (u >= -1e-6) & (vv >= -1e-6) & (u + vv <= 1 + 1e-6) & (tt > 0) & (tt < best[sel])
        best[sel[ok]] = tt[ok]
    pts = cam["pos"] + dirs * np.where(np.isfinite(best), best, 0)[:, None]
    return ys, xs, pts, np.isfinite(best)

def under_mask(m, state, yaw, eye, cover):
    Z, org, res = cover
    ys, xs, pts, ok = eyeball_points(m, state, yaw, eye)
    ij = np.floor((pts[:, :2] - org) / res).astype(int); ij = np.clip(ij, 0, len(Z) - 1)
    covered = ok & (Z[ij[:, 1], ij[:, 0]] > pts[:, 2] + 0.00005)
    out = np.zeros_like(eye); out[ys[covered], xs[covered]] = True; return out

def eye(d, geo, variants):
    lib.LAB = geo; G = {v: lib.load(v) for v in variants}; out = {}; B = {(y, w): box(y, w) for y in YAWS for w in BOXES}
    for s in STATES:
        cover = skin_cover(G["F2"], s); F2 = {}
        for y in YAWS:
            a = img(d, f"flat_F2_{s}_y{y}"); ea = is_col(a, (0, 255, 0))
            real = img(d, f"F2_{s}_y{y}"); white = (real.min(-1) > 150) & ((real.max(-1) - real.min(-1)) < 30) & ea
            F2[y] = (ea, white, under_mask(G["F2"], s, y, ea, cover))
        for v in variants:
            for y in YAWS:
                ea, white, under0 = F2[y]; b = img(d, f"flat_{v}_{s}_y{y}"); eb = is_col(b, (0, 255, 0))
                under = under0 if v == "F2" else under_mask(G[v], s, y, eb, cover)     # "covered in front view" always judged by the F2 skin
                new = is_col(b, (0, 0, 255)) | is_col(b, (255, 255, 0)) | is_col(b, (128, 0, 128))
                lost = ea & ~eb; extra = white & ~under0 & new & ~eb
                out[f"{v}|{s}|{y}"] = {w: dict(under=round(float((under & B[y, w]).sum()) * PX, 2), extra=round(float((extra & B[y, w]).sum()) * PX, 2),
                                             eye=round(float((eb & B[y, w]).sum()) * PX, 1), lost=round(float((lost & B[y, w]).sum()) * PX, 2),
                                             white_lost=round(float((lost & white & B[y, w]).sum()) * PX, 2)) for w in BOXES}
                if y == 0:
                    out[f"{v}|{s}|{y}"]["front_all"] = dict(eye=round(float(eb.sum()) * PX, 1), lost=round(float(lost.sum()) * PX, 2),
                        white_lost=round(float((lost & white).sum()) * PX, 2), depth=round(float(ndimage.distance_transform_edt(ea)[lost].max()) * 0.1, 2) if lost.any() else 0.0)
        print(s, "eye done", flush=True)
    return out

if __name__ == "__main__":
    d, geo, fn, variants = sys.argv[1], sys.argv[2], sys.argv[3], sys.argv[4].split(",")
    kind = sys.argv[5] if len(sys.argv) > 5 else "leak"
    res = leaks(d, variants) if kind == "leak" else eye(d, geo, [v for v in variants if not v.endswith("nb")])
    json.dump(res, open(fn, "w"))
