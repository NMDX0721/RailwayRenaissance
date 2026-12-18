# R8-L2 step 2c: L2-A3 = Laplacian untangling with a pull-back to the original position (limits the move), grid over weights.
import sys, os, json, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
out = os.path.abspath(sys.argv[sys.argv.index('--') + 1])
sys.argv = [sys.argv[0], '--', out]
exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'c42_l2a2.py')).read().split("base_tot, _ = score")[0])


def untangle_pb(R, S, lam, mu, iters):
    X = R.copy()
    Sl = sorted(S)
    nb = {v: list(W.A[v]) for v in Sl}
    for _ in range(iters):
        Y = X.copy()
        for v in Sl:
            Y[v] = X[v] + lam * (X[nb[v]].mean(0) - X[v]) + mu * (R[v] - X[v])
        X = Y
    return X


grid = []
for k in (2, 3):
    S = dilate(seed, k)
    for lam, mu, iters in ((0.5, 0.05, 80), (0.5, 0.15, 80), (0.5, 0.3, 80), (0.3, 0.1, 200)):
        R0n, R1n = untangle_pb(b.R0, S, lam, mu, iters), untangle_pb(b.R1, S, lam, mu, iters)
        tot, per = score(R0n, R1n, SAMPLE)
        d = max(np.linalg.norm(R0n - b.R0, axis=1).max(), np.linalg.norm(R1n - b.R1, axis=1).max()) / MM
        m = np.linalg.norm(R0n - b.R0, axis=1) / MM
        grid.append(dict(dilate=k, lam=lam, mu=mu, iters=iters, verts=len(S), max_move_mm=round(float(d), 3), over_1mm_A0=int((m > 1).sum()), **tot))
        print('L2A3', grid[-1], flush=True)
json.dump(grid, open(os.path.join(out, 'l2a3_grid.json'), 'w'), indent=1)
