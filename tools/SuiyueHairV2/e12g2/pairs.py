"""G2 P0: the intersections of G2c vs pure Blink vs G0 for Blink 75-95 % (1 % steps), fixed triangle set (the F2 lab dump). Writes pts_*.txt for the Unity full-mesh visibility test."""
import json, sys
exec(open("tools/SuiyueHairV2/e12g1/matrix.py", encoding="utf-8").read().split("if __name__ ==")[0])
def sstep(a, c, x): t = min(max((x - a) / (c - a), 0.0), 1.0); return t * t * (3 - 2 * t)
g2c = lambda b, e: e * (1 - sstep(0.45, 0.92, b))
vcls = np.array(["none"] * len(R0), dtype=object)
for c in ("skin", "eye", "lash", "backing", "crease"): vcls[np.unique(T[cls == c])] = c
def desc(t): return dict(cls=str(cls[t]), lab=str(LAB[t]), isl=sorted({int(isl_d[x]) for x in T[t]}))
out = {}; pts = {}
for b in range(75, 96):
    st = {"blink": state(b, 0), "G0": state(b, 85), "G2c": state(b, g2c(b / 100, 0.85) * 100)}; res = {}
    for k, P in st.items():
        C, pt = intersections(P, T, cls, weld); res[k] = (C, pt)
    sb = {tuple(c) for c in res["blink"][0].tolist()}; s0 = {tuple(c) for c in res["G0"][0].tolist()}
    rec = {"e_eff": round(g2c(b / 100, 0.85) * 100, 2), "pairs": {k: len(v[0]) for k, v in res.items()}}
    C, pt = res["G2c"]; new_b = [(c, p) for c, p in zip(C.tolist(), pt) if tuple(c) not in sb]; new_0 = [(c, p) for c, p in zip(C.tolist(), pt) if tuple(c) not in s0]
    rec["new_vs_blink"] = len(new_b); rec["new_vs_G0"] = len(new_0); rec["resolved_vs_G0"] = len(s0 - {tuple(c) for c in C.tolist()}); rec["resolved_vs_blink"] = len(sb - {tuple(c) for c in C.tolist()})
    rec["new_vs_blink_detail"] = [dict(A=desc(c[0]), B=desc(c[1]), at=[round(float(v), 2) for v in p]) for c, p in new_b]
    out[b] = rec; print(b, rec["e_eff"], rec["pairs"], "new vs blink", rec["new_vs_blink"], "vs G0", rec["new_vs_G0"], "resolved vs G0", rec["resolved_vs_G0"], flush=True)
    if b in (80, 85, 88, 90, 92):
        for k, (C_, pt_) in res.items(): pts[f"{k}_B{b}"] = pt_
json.dump(out, open("tools/SuiyueHairV2/e12g2/pairs.json", "w"))
for k, v in pts.items(): open(f"Library/E12G2/pts_{k}.txt", "w").write("\n".join(f"{p[0]:.4f} {p[1]:.4f} {p[2]:.4f}" for p in v) + "\n")
print("points written", len(pts))
