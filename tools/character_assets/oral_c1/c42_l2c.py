# R8-L2 step 3c: L2-C = L2-B2 flipped topology + constrained local untangle (pull-back mu). Reports defects per candidate on levels 0..100 step 5.
import sys, os, json, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
out = os.path.abspath(sys.argv[sys.argv.index('--') + 1])
sys.argv = [sys.argv[0], '--', out]
exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'c42_l2a2.py')).read().split("base_tot, _ = score")[0])
J = json.load(open(os.path.join(out, 'l2b2_flips.json')))
Tfull = np.array(J['tris'])          # contains only the local triangles (Vloc); merge with the untouched rest
Tn = np.vstack([T[[i for i in range(len(T)) if not all(int(v) in set(np.unique(Tfull)) for v in T[i])]], Tfull])
Tn = np.array(Tn)
bn = retopo(b, Tn)


def untangle_pb(R, S, lam, mu, iters):
    X = R.copy(); Sl = sorted(S); nb = {v: list(W.A[v]) for v in Sl}
    for _ in range(iters):
        Y = X.copy()
        for v in Sl:
            Y[v] = X[v] + lam * (X[nb[v]].mean(0) - X[v]) + mu * (R[v] - X[v])
        X = Y
    return X


def score2(bb, R0, R1):
    tot = dict(pairs=0, flips=0, folds=0, crown=0)
    for lv in SAMPLE:
        d = defects(bb, b.lerp(R0, R1, lv), lv)
        tot['pairs'] += len(d['pairs']); tot['flips'] += len(d['flips']); tot['folds'] += len(d['folds']); tot['crown'] += sum(len(v) for v in d['crown'].values())
    return tot


res = []
cl = {int(v) for t in Tfull for v in t if b.corner[int(v)]} - ringset
for k in (0, 1):
    S = dilate(cl, k)
    for lam, mu, iters in ((0.3, 0.2, 40), (0.5, 0.1, 40)):
        R0n, R1n = untangle_pb(b.R0, S, lam, mu, iters), untangle_pb(b.R1, S, lam, mu, iters)
        t = score2(bn, R0n, R1n)
        mv = max(np.linalg.norm(R0n - b.R0, axis=1).max(), np.linalg.norm(R1n - b.R1, axis=1).max()) / MM
        res.append(dict(dilate=k, lam=lam, mu=mu, iters=iters, max_move_mm=round(float(mv), 3), **t))
        print('L2C', res[-1], flush=True)
json.dump(res, open(os.path.join(out, 'l2c_grid.json'), 'w'), indent=1)
