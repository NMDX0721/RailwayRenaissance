import sys, json
sys.argv_ = sys.argv
exec(open("tools/SuiyueHairV2/e12f2/screen.py", encoding="utf-8").read().split('if __name__')[0])
VIEWS["side"] = -85.0
_, weld = np.unique(np.round(P_REST, 3), axis=0, return_inverse=True); weld = weld.ravel()
REF = {}
def pairs(d, ws=(50, 75, 100)):
    out = {}
    for w in ws:
        P = pose(P_D0 + d, w)
        if w not in REF: REF[w] = {tuple(c) for c in intersections(pose(P_D0, w), T, cls, weld)[0].tolist()}
        C, pt = intersections(P, T, cls, weld); ras = {n: raster(view_coords(P, y), T) for n, y in VIEWS.items()}
        new = [(c, p) for c, p in zip(C.tolist(), pt) if tuple(c) not in REF[w]]; nv = [(c, p) for c, p in new if visible_point(p, c, ras)]
        kinds = {}
        for c, p in nv: k = "-".join(sorted((cls[c[0]], cls[c[1]]))); kinds[k] = kinds.get(k, 0) + 1
        out[w] = (len(C), len(new), len(nv), kinds)
    return out
if __name__ == "__main__":
    for tag, par in json.loads(sys.argv[1]).items():
        d, info = build(par); print(tag, "moved", int((np.linalg.norm(d, axis=1) > 0.05).sum()), "max", np.linalg.norm(d, axis=1).max().round(2))
        for w, r in pairs(d).items(): print("   B%d pairs %d new %d newVisible %d %s" % ((w,) + r))

def where(d, w=100):
    P = pose(P_D0 + d, w); C, pt = intersections(P, T, cls, weld); ras = {n: raster(view_coords(P, y), T) for n, y in VIEWS.items()}
    mvv = np.linalg.norm(d, axis=1) > 0.01; rows = []
    for c, p in zip(C.tolist(), pt):
        if tuple(c) in REF.get(w, set()): continue
        v = visible_point(p, c, ras)
        if v: rows.append((round(float(p[0]), 1), round(float(p[1]), 1), round(float(p[2]), 1), cls[c[0]], cls[c[1]], int(isl_d[T[c[0]][0]]), int(isl_d[T[c[1]][0]]), v))
    return sorted(rows)

def both(tag, par):
    d, info = build(par); nm = int((np.linalg.norm(d, axis=1) > 0.05).sum()); print(tag, "moved", nm, "max", np.linalg.norm(d, axis=1).max().round(2))
    for vn, r in areas(d).items(): print("    area", vn, r)
    for w, r in pairs(d).items(): print("    B%d pairs %d new %d newVisible %d %s" % ((w,) + r))
    return d
