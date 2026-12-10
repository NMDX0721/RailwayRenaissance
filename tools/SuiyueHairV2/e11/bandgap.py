"""Band root check: for every station of the lash ribbon and every blink weight, the signed distance between the lid skin's lower edge
(first skin coverage found going down from far above) and the ribbon's top edge. >0 = eyeball visible between lid and lash (floating), <0 = ribbon tucked under / over the lid."""
import sys, struct, numpy as np
sys.path.insert(0, "D:/Unity Project/RailwayRenaissance/tools/SuiyueHairV2/e11")
from lib import *
R = load(); T = R["tri"]; S = R["S"]; ec = R["ec"]; ids = R["ids"]
name = sys.argv[1] if len(sys.argv) > 1 else "D"
P0 = (S["C0"][0] - ec) * 1000; P1 = (S["C100"][0] - ec) * 1000; idx = {int(u): i for i, u in enumerate(ids)}
b = open(ROOT + f"Library/E11/{name}.bin", "rb").read(); p = 0
n = struct.unpack_from("<i", b, p)[0]; p += 4
for k in range(n):
    P1[idx[struct.unpack_from("<i", b, p)[0]]] = (np.frombuffer(b, "<f4", 3, p + 4) - ec) * 1000; p += 28
m = struct.unpack_from("<i", b, p)[0]; p += 4; V0 = np.zeros((m, 3)); V1 = np.zeros((m, 3))
for k in range(m):
    V0[k] = (np.frombuffer(b, "<f4", 3, p) - ec) * 1000; V1[k] = (np.frombuffer(b, "<f4", 3, p + 12) - ec) * 1000; p += 36
M = m // 3
skin = T[T[:, 3] != 1, :3]
def lid_edge(P, x):
    tri = P[skin]; lo = np.minimum(np.minimum(tri[:, 0, 0], tri[:, 1, 0]), tri[:, 2, 0]); hi = np.maximum(np.maximum(tri[:, 0, 0], tri[:, 1, 0]), tri[:, 2, 0])
    spans = []
    for t in tri[(lo <= x) & (hi >= x)]:
        ys = [t[a, 1] + (x - t[a, 0]) / (t[(a + 1) % 3, 0] - t[a, 0]) * (t[(a + 1) % 3, 1] - t[a, 1]) for a in range(3) if (t[a, 0] - x) * (t[(a + 1) % 3, 0] - x) < 0]
        if len(ys) == 2: spans.append((min(ys), max(ys)))
    spans.sort(key=lambda s: -s[1]); low = 18.0
    for a, c in spans:
        if c >= low - 0.15 and a < low: low = a
    return low
out = {}
for w in (0, 25, 50, 75, 90, 100):
    P = P0 + (P1 - P0) * w / 100; V = V0 + (V1 - V0) * w / 100
    top = V[2 * M:]; g = np.array([lid_edge(P, v[0]) - v[1] for v in top]); out[w] = g
    bad = np.where(g > 0.25)[0]
    print(f"w{w:3d}: floating stations {len(bad):2d}/{M} (max gap {max(0, g.max()):.2f} mm){'  at x ' + str(np.round(top[bad, 0], 1).tolist()) if len(bad) else ''}; ribbon fully hidden under lid at {int(((np.array([lid_edge(P, v[0]) for v in V[:M]]) - V[:M, 1]) < -0.05).sum())} stations")
