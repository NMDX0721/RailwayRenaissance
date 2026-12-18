import json, sys
exec(open("tools/SuiyueHairV2/e12f2/lib2.py", encoding="utf-8").read())
sys.path.insert(0, "tools/SuiyueHairV2/e12e"); import field
cn = np.where(cls == "eye", 1, 0)
HING = ix[188011]
mvec = marg_d & ~up_d
lowm = np.zeros(NV, bool); lowm[:] = marg_d & lo_d
def geo(src):
    w, G, Gf, skin = field.weights(P_REST, T, cn, src, 1.0, 6.0); return G
Gl = geo(lowm); Gu = geo(marg_d & up_d); Gh = geo(np.eye(NV, dtype=bool)[HING])
print("hinge", P_REST[HING].round(1), P_D0[HING].round(1), "moves", np.linalg.norm(P_D0[HING] - P_REST[HING]).round(3))
sm5 = lambda t: (lambda u: u * u * u * (u * (6 * u - 15) + 10))(np.clip(t, 0, 1))
def cand(side, dy, dz, g0, g1, a0, a1, a2, a3):
    G = Gl if side == "lower" else Gu
    mask = lo_d if side == "lower" else up_d
    perp = 1 - sm5((G - g0) / (g1 - g0)); along = sm5((Gh - a0) / (a1 - a0)) * (1 - sm5((Gh - a2) / (a3 - a2)))
    w = perp * along * mask
    d = np.zeros((NV, 3)); d[:, 1] = dy * w; d[:, 2] = dz * w; return d, w
def evaluate(d, tag, lo_w=85):
    P100 = P_D0 + d; out = {}
    tot = 0; row = {}
    for vn, yaw in VIEWS2.items():
        r = []
        for w in (50, 75, 90, 95, 96, 97, 98, 99, 100):
            a, *_ = eye_stats(pose(P100, w), yaw); r.append(round(a, 2))
        row[vn] = r
    print(tag, "maxmove %.2f" % np.linalg.norm(d, axis=1).max(), "verts", int((np.linalg.norm(d, axis=1) > 0.05).sum()))
    for vn in row: print("   ", vn, row[vn])
    return row
if __name__ == "__main__":
    print("weights 50,75,90,95,96,97,98,99,100")
    evaluate(np.zeros((NV, 3)), "D0")
    for tag, args in (("L dy+0.6", ("lower", 0.6, 0, 1.0, 6.0, 0.4, 2.0, 9.0, 13.0)), ("L dz+1.0", ("lower", 0, 1.0, 1.0, 6.0, 0.4, 2.0, 9.0, 13.0)),
                      ("L dy+0.6 dz+1.0", ("lower", 0.6, 1.0, 1.0, 6.0, 0.4, 2.0, 9.0, 13.0)), ("U dz-1.0", ("upper", 0, -1.0, 1.0, 6.0, 0.4, 2.0, 9.0, 13.0))):
        d, w = cand(*args); evaluate(d, tag)
