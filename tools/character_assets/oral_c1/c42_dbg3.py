import sys, os, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.argv = [sys.argv[0], '--', 'docs/for-ai/r8_l2/data']
exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'c42_l2a2.py')).read().split("base_tot, _ = score")[0])
S2 = dilate(seed, 2)
for iters in (20, 80):
    X = untangle(b.R0, S2, 0.5, iters)
    m = np.linalg.norm(X - b.R0, axis=1) / MM
    idx = np.array(sorted(S2))
    dseed = {v: min(np.linalg.norm(b.R0[v] - b.R0[s]) for s in seed) / MM for v in idx}
    print('DB3', iters, 'moved', int((m[idx] > 0.01).sum()), '>0.5', int((m[idx] > 0.5).sum()), '>1', int((m[idx] > 1).sum()), '>2', int((m[idx] > 2).sum()), 'seed max', round(float(max(m[v] for v in seed)), 2), 'outer(non-seed) max', round(float(max(m[v] for v in S2 - seed)), 2))
    top = idx[np.argsort(-m[idx])][:6]
    print('DB3 top', [(int(v), round(float(m[v]), 2), round(float(dseed[v]), 2), int(v in seed), np.round((b.R0[v]) / MM, 1).tolist(), np.round((X[v] - b.R0[v]) / MM, 1).tolist()) for v in top])
