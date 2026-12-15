"""E1.2-F1 shared loader: D0 lab mesh (Unity-skinned world positions, mm relative to the left-eye centre; x+ = nose, y up, z = viewer), per-triangle structure labels."""
import sys, numpy as np
sys.path.insert(0, "tools/SuiyueHairV2/e11")
exec(open("tools/SuiyueHairV2/e11/geom.py", encoding="utf-8").read().replace("\nmain()\n", "\n"))
from lib import load as load_region
ids, T, cls, S = load("D0"); ix = {int(i): k for k, i in enumerate(ids)}; NV = len(ids)
reg = load_region(); rid = reg["ids"]; rT = reg["tri"]; rcls = rT[:, 3]
lz = np.load("Library/E11/lids_E12B.npz")
up_d = np.zeros(NV, bool); lo_d = np.zeros(NV, bool); marg_d = np.zeros(NV, bool); sheet_d = np.zeros(NV, bool); isl_d = np.full(NV, -1)
rd = np.array([ix.get(int(i), -1) for i in rid])
for r, d in enumerate(rd):
    if d < 0: continue
    up_d[d] = lz["upper"][r]; lo_d[d] = lz["lower"][r]; isl_d[d] = reg["isl"][r]
for t in rT:
    for v in t[:3]:
        if rd[v] >= 0:
            if t[3] == 3: marg_d[rd[v]] = True
            if t[3] == 2: sheet_d[rd[v]] = True
# per-triangle structure
SK = np.where(cls == "skin")[0]
def tri_label():
    lab = np.array(cls, dtype=object)
    for t in SK:
        a = T[t]; nu = up_d[a].sum(); nl = lo_d[a].sum(); nm = marg_d[a].sum(); ns = sheet_d[a].all()
        lab[t] = "sheet" if ns else "upper lid" if nu >= 2 and nl == 0 else "lower lid" if nl >= 2 and nu == 0 else "margin/end wall" if nm >= 1 else "other skin"
    return lab
LAB = tri_label()
COL = {"eye": (0, 200, 220), "upper lid": (60, 120, 255), "lower lid": (0, 190, 80), "margin/end wall": (255, 150, 0), "sheet": (150, 150, 150), "other skin": (222, 184, 135), "lash": (255, 40, 40), "backing": (150, 60, 190), "crease": (230, 220, 40)}
def ortho(P, yaw):
    a = np.radians(yaw); d = np.array([np.sin(a), 0, np.cos(a)]); r = np.array([-np.cos(a), 0, np.sin(a)]); u = np.array([0, 1.0, 0]); return r, u, d
def unproject(X, Y, Zv, yaw):
    r, u, d = ortho(None, yaw); return X[:, None] * r + Y[:, None] * u + Zv[:, None] * d
X0, X1, Y0, Y1 = -30, 30, -22, 22
def pix2mm(j, i): return X0 + (i + 0.5) * PX, Y1 - (j + 0.5) * PX
