"""Layer mismatch: vertices of DIFFERENT skin pieces that coincide on screen at rest (<1 mm in x,y; <3 mm in depth) - how far apart do they end up when closed?"""
import sys, struct, numpy as np
sys.path.insert(0, "D:/Unity Project/RailwayRenaissance/tools/SuiyueHairV2/e11")
from lib import *
R = load(); T = R["tri"]; S = R["S"]; ec = R["ec"]; ids = R["ids"]; isl = R["isl"]
P0 = (S["C0"][0] - ec) * 1000; P1 = (S["C100"][0] - ec) * 1000
def design(name):
    b = open(ROOT + f"Library/E11/{name}.bin", "rb").read(); n = struct.unpack_from("<i", b)[0]; P = P1.copy(); idx = {int(u): i for i, u in enumerate(ids)}
    for k in range(n):
        o = 4 + k * 28; u = struct.unpack_from("<i", b, o)[0]; P[idx[u]] = (np.frombuffer(b, "<f4", 3, o + 4) - ec) * 1000
    return P
Pd = design(sys.argv[1] if len(sys.argv) > 1 else "D")
skin = np.zeros(len(ids), bool); skin[np.unique(T[(T[:, 3] == 0) | (T[:, 3] == 3), :3])] = True
up = np.where(skin & ((P1 - P0)[:, 1] < -3) & (np.abs(P0[:, 0]) < 22))[0]
pairs = []
for i in up:
    d = np.linalg.norm(P0[up, :2] - P0[i, :2], axis=1); m = up[(d < 1.0) & (isl[up] != isl[i]) & (np.abs(P0[up, 2] - P0[i, 2]) < 3)]
    pairs += [(i, j) for j in m if i < j]
pairs = np.array(pairs)
for name, P in (("C", P1), ("D", Pd)):
    D = P - P0; e = np.linalg.norm((D[pairs[:, 0]] - D[pairs[:, 1]])[:, :2], axis=1)
    print(f"{name}: {len(pairs)} cross-layer pairs, on-screen slip at 100 %: median {np.median(e):.2f} mm, p90 {np.percentile(e, 90):.2f}, max {e.max():.2f}")
