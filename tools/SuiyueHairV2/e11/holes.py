"""Find see-through holes: orthographic coverage of (moving skin) + (static eyeball) from several yaw angles for each blink weight.
Writes Library/E11/backing.bin = rest-pose skin triangles that must be duplicated behind (static backing) to close them."""
import sys, struct, numpy as np
sys.path.insert(0, "D:/Unity Project/RailwayRenaissance/tools/SuiyueHairV2/e11")
from lib import *
R = load(); T = R["tri"]; S = R["S"]; ec = R["ec"]; ids = R["ids"]
P0_ = (S["C0"][0] - ec) * 1000; PD = (S["C100"][0] - ec) * 1000; _idx = {int(u): i for i, u in enumerate(ids)}
_b = open(ROOT + "Library/E11/D.bin", "rb").read()
for _k in range(struct.unpack_from("<i", _b)[0]):
    _o = 4 + _k * 28; PD[_idx[struct.unpack_from("<i", _b, _o)[0]]] = (np.frombuffer(_b, "<f4", 3, _o + 4) - ec) * 1000
P = {"C0": P0_}
for _w in (25, 50, 75, 90, 100): P[f"C{_w}"] = P0_ + (PD - P0_) * _w / 100.0   # candidate D skin (keys named C* for brevity)
STEP = 0.2; xr = np.arange(-30, 34, STEP); yr = np.arange(-24, 26, STEP)
def cover(tris_pos, yaw):
    c, s = np.cos(np.radians(yaw)), np.sin(np.radians(yaw))
    cov = np.zeros((len(yr), len(xr)), bool)
    for tri in tris_pos:
        u = tri[:, 0] * c + tri[:, 2] * s; v = tri[:, 1]
        i0 = max(0, int(np.ceil((u.min() - xr[0]) / STEP))); i1 = min(len(xr) - 1, int((u.max() - xr[0]) / STEP))
        j0 = max(0, int(np.ceil((v.min() - yr[0]) / STEP))); j1 = min(len(yr) - 1, int((v.max() - yr[0]) / STEP))
        if i1 < i0 or j1 < j0: continue
        X, Y = np.meshgrid(xr[i0:i1 + 1], yr[j0:j1 + 1]); d = (u[1] - u[0]) * (v[2] - v[0]) - (u[2] - u[0]) * (v[1] - v[0])
        if abs(d) < 1e-9: continue
        a = ((X - u[0]) * (v[2] - v[0]) - (u[2] - u[0]) * (Y - v[0])) / d; b = ((u[1] - u[0]) * (Y - v[0]) - (X - u[0]) * (v[1] - v[0])) / d
        cov[j0:j1 + 1, i0:i1 + 1] |= (a >= -1e-6) & (b >= -1e-6) & (a + b <= 1 + 1e-6)
    return cov
skin = T[:, 3] != 1; eye = T[:, 3] == 1
YAWS = (0, -35, 35)
need = np.zeros(skin.sum(), bool); sk_tris = np.where(skin)[0]
def pts_of(mask, yaw):
    jj, ii = np.where(mask); return np.c_[xr[ii], yr[jj]]
for yaw in YAWS:
    rest = cover(P["C0"][T[:, :3]], yaw)
    c, s = np.cos(np.radians(yaw)), np.sin(np.radians(yaw))
    for w in ("C25", "C50", "C75", "C90", "C100"):
        cov = cover(np.concatenate([P[w][T[skin, :3]], P["C0"][T[eye, :3]]]), yaw)
        hole = rest & ~cov
        h = pts_of(hole, yaw)
        h = h[(np.abs(h[:, 0]) < 32) & (np.abs(h[:, 1]) < 16)]
        print(f"yaw {yaw:4d} {w:5s}: see-through area {len(h) * STEP * STEP:6.2f} mm2")
        if not len(h): continue
        for n, k in enumerate(sk_tris):
            if need[n]: continue
            tri = P["C0"][T[k, :3]]; cen = np.array([tri[:, 0].mean() * c + tri[:, 2].mean() * s, tri[:, 1].mean()])
            if np.min(((h - cen) ** 2).sum(1)) < 4.5 ** 2 and tri[:, 2].mean() > -16: need[n] = True
sel = sk_tris[need]
open(ROOT + "Library/E11/backing.bin", "wb").write(struct.pack("<i", len(sel)) + ids[T[sel, :3]].astype("<i4").tobytes())
print("backing triangles", len(sel))
# re-check with the backing (pushed 1.5 mm into the head)
for yaw in YAWS:
    rest = cover(P["C0"][T[:, :3]], yaw); back = P["C0"][T[sel, :3]] + np.array([0, 0, -1.2]); out = []
    for w in ("C25", "C50", "C75", "C90", "C100"):
        cov = cover(np.concatenate([P[w][T[skin, :3]], P["C0"][T[eye, :3]], back]), yaw); h = pts_of(rest & ~cov, yaw); h = h[(np.abs(h[:, 0]) < 32) & (np.abs(h[:, 1]) < 16)]
        out.append(round(len(h) * STEP * STEP, 2))
    print(f"yaw {yaw:4d} remaining see-through mm2 at 25..100: {out}")
