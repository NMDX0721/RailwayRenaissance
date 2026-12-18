"""F3-A step 1: F2's new crossings at Blink 100 - which triangles / layers, which are visible from the four fixed cameras. Run from the repo root with python -I."""
exec(open("tools/SuiyueHairV2/e12f1/common.py", encoding="utf-8").read())
VIEWS["side"] = -85.0
ids2, T2, cls2, S2 = load("F2")
_, weld = np.unique(np.round(S["B0"], 3), axis=0, return_inverse=True); weld = weld.ravel()
C0, P0_ = intersections(S["B100"], T, cls, weld); k0 = {tuple(c) for c in C0.tolist()}
C, pt = intersections(S2["B100"], T, cls, weld); ras = {n: raster(view_coords(S2["B100"], y), T) for n, y in VIEWS.items()}
mvv = np.linalg.norm(S2["B100"] - S["B100"], axis=1) > 0.01
new = [(c, p) for c, p in zip(C.tolist(), pt) if tuple(c) not in k0]
print("new pairs", len(new))
for c, p in new:
    a, b = c; vis = visible_point(p, c, ras)
    desc = lambda t: f"tri{t} cls {cls[t]} lab '{LAB[t]}' verts {[int(ids[x]) for x in T[t]]} isl {[int(isl_d[x]) for x in T[t]]} moved {[bool(mvv[x]) for x in T[t]]}"
    print("  at", p.round(2), "visible in", vis); print("    A:", desc(a)); print("    B:", desc(b))
