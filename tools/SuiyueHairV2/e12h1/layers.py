"""H1: structural layers of the left eye. Skin (submesh 0) is split by welded-mesh island and by what Blink does to the triangle."""
import numpy as np, sys
sys.path.insert(0, "tools/SuiyueHairV2/e12h1")
from lib import *

COL = {"face": (150, 150, 155), "lid_up": (60, 120, 235), "lid_low": (240, 200, 40), "sheet_up": (0, 200, 220), "island": (255, 0, 255),
       "eyeball": (40, 180, 70), "eye_rest": (20, 90, 40), "lash": (250, 140, 20), "backing": (220, 30, 140), "crease": (120, 60, 30)}

def classify(m):
    P0 = (m["states"]["W0_B0"] - EC) * 1000; P1 = (m["states"]["W0_B100"] - EC) * 1000
    _, w = np.unique(np.round(P0 * 1000).astype(int), axis=0, return_inverse=True); w = w.ravel()
    par = np.arange(w.max() + 1)
    def fd(x):
        while par[x] != x:
            par[x] = par[par[x]]; x = par[x]
        return x
    for (a, b, c), s in zip(m["tri"], m["sub"]):
        if SUB[s] == "skin": par[fd(w[a])] = fd(w[b]); par[fd(w[b])] = fd(w[c])
    root = np.array([fd(w[t[0]]) if SUB[s] == "skin" else -1 for t, s in zip(m["tri"], m["sub"])])
    size = {r: int((root == r).sum()) for r in set(root) if r >= 0}
    order = sorted(size, key=lambda r: -size[r]); island = {r: i for i, r in enumerate(order)}
    dy = (P1 - P0)[:, 1][m["tri"]].mean(1)
    lay = []
    for i, s in enumerate(m["sub"]):
        n = SUB[s]
        if n == "skin":
            if dy[i] < -0.5: n = "lid_up"
            elif dy[i] > 0.5: n = "lid_low"
            else: n = "face"
            if size[root[i]] < 40: n = "island"
        lay.append(n)
    m["layer"] = np.array(lay); m["isl"] = np.array([island.get(r, -1) for r in root]); m["islsize"] = [size[r] for r in order]; m["dy"] = dy; m["weld"] = w
    return m

def colour(m, T, shade=None):
    img = np.full(T.shape + (3,), 235, np.uint8)
    for name, c in COL.items():
        sel = (T >= 0) & (m["layer"][np.maximum(T, 0)] == name); img[sel] = c
    return img
