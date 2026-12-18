"""G1: 48-combination matrix (Unity-skinned F2 dump) and offline candidate simulation. Pose(b,e) is exactly linear (max error 0.0003 mm), so G1/G2 states are simulated as R0 + b*dB + e_eff*dW."""
import json, time
exec(open("tools/SuiyueHairV2/e12g1/lib3.py", encoding="utf-8").read())
R0 = G["M_B0_W0"]; dB = G["M_B100_W0"] - R0; dW = G["M_B0_W100"] - R0
_, weld = np.unique(np.round(S["B0"], 3), axis=0, return_inverse=True); weld = weld.ravel()
VS = {"front": 0.0, "outer45": -45.0, "inner45": 45.0, "side": -85.0}
lashv = np.unique(T[cls == "lash"]); lashv = lashv[np.argsort(R0[lashv, 0])]
def aperture(P):
    a, em, Zs, Is = eye_stats(P, 0.0); col = em.sum(0) * PX; return float(col.max())
def lash_shape(P):
    """centreline y(x) of the lash ribbon in 2 mm bins; returns (max |dy| vs same-b pure-Blink, max second difference)"""
    x = P[lashv, 0]; y = P[lashv, 1]; bins = np.arange(-17, 26, 2.0); m = [y[(x >= a) & (x < a + 2)].mean() if ((x >= a) & (x < a + 2)).any() else np.nan for a in bins]
    return np.array(m)
def state(b, e): return R0 + dB * b / 100.0 + dW * e / 100.0
def measure(P, ref=None, refpairs=None, full=True):
    r = {}
    for n, y in VS.items(): r["eye_" + n] = round(eye_stats(P, y)[0], 2)
    r["aperture"] = round(aperture(P), 2); ls = lash_shape(P); r["lash_y"] = [None if np.isnan(v) else round(float(v), 2) for v in ls]
    d2 = np.abs(np.diff(ls[~np.isnan(ls)], 2)); r["lash_bend"] = round(float(d2.max()), 2)
    if full:
        C, pt = intersections(P, T, cls, weld); r["pairs"] = int(len(C))
        if refpairs is not None:
            new = [(c, p) for c, p in zip(C.tolist(), pt) if tuple(c) not in refpairs]
            ras = {n: raster(view_coords(P, y), T) for n, y in VS.items()}
            r["new_vs_blink_only"] = len(new); r["new_visible"] = sum(1 for c, p in new if visible_point(p, c, ras))
    return r
def pairset(P): return {tuple(c) for c in intersections(P, T, cls, weld)[0].tolist()}
if __name__ == "__main__":
    t0 = time.time(); out = {"G0": {}}
    B = [0, 25, 50, 75, 85, 90, 95, 100]; W = [0, 25, 50, 75, 85, 100]
    for b in B:
        ref = pairset(G[f"M_B{b}_W0"])
        for e in W:
            P = G[f"M_B{b}_W{e}"]; out["G0"][f"{b}|{e}"] = measure(P, ref, ref)
            print("G0", b, e, {k: v for k, v in out["G0"][f"{b}|{e}"].items() if k != "lash_y"}, round(time.time() - t0), flush=True)
    json.dump(out, open("tools/SuiyueHairV2/e12g1/matrix_G0.json", "w"))
