# R8-L2 step 2b: L2-A2 topology-preserving corner repair by constrained Laplacian untangling (the defect cluster = a folded double layer of the outer skin).
# usage: blender -b --factory-startup -P c42_l2a2.py -- outdir(data) [grid]
import sys, os, json, time, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from c42_common import *

out = os.path.abspath(sys.argv[sys.argv.index('--') + 1])
b = Base()
W, T = b.W, b.T
ringset = set(W.ring)
SAMPLE = list(range(0, 101, 5))
t0 = time.time()
# ---- defect cluster over all sampled levels (A3+L1 baseline)
bad_tris = set()
for lv in SAMPLE:
    V = b.lerp(b.R0, b.R1, lv)
    d = defects(b, V, lv, crown=False)
    for x, y in d['pairs']:
        bad_tris |= {x, y}
    for x, y in d['folds']:
        bad_tris |= {x, y}
    bad_tris |= set(d['flips'])
seed = {int(v) for i in bad_tris for v in T[i]} - ringset
print('L2A2 cluster tris', len(bad_tris), 'verts', len(seed), flush=True)


def dilate(S, k):
    S = set(S)
    for _ in range(k):
        S |= {int(u) for v in list(S) for u in W.A[v] if u not in ringset and b.corner[u]}
    return S


def untangle(R, S, lam, iters):
    X = R.copy()
    Sl = sorted(S)
    nb = {v: [u for u in W.A[v]] for v in Sl}
    for _ in range(iters):
        Y = X.copy()
        for v in Sl:
            Y[v] = (1 - lam) * X[v] + lam * X[nb[v]].mean(0)
        X = Y
    return X


def score(R0, R1, levels):
    tot = dict(pairs=0, flips=0, folds=0, crown=0)
    per = {}
    for lv in levels:
        V = b.lerp(R0, R1, lv)
        d = defects(b, V, lv)
        c = sum(len(v) for v in d['crown'].values())
        tot['pairs'] += len(d['pairs']); tot['flips'] += len(d['flips']); tot['folds'] += len(d['folds']); tot['crown'] += c
        per[lv] = (len(d['pairs']), len(d['flips']), len(d['folds']), c)
    return tot, per


base_tot, _ = score(b.R0, b.R1, SAMPLE)
print('L2A2 baseline', base_tot, flush=True)
grid = []
for ring_k in (0, 1, 2):
    S = dilate(seed, ring_k)
    for lam, iters in ((0.5, 20), (0.5, 80), (0.8, 200)):
        R0n, R1n = untangle(b.R0, S, lam, iters), untangle(b.R1, S, lam, iters)
        tot, per = score(R0n, R1n, SAMPLE)
        mv = max(float(np.linalg.norm(R0n - b.R0, axis=1).max()), float(np.linalg.norm(R1n - b.R1, axis=1).max())) / MM
        grid.append(dict(dilate=ring_k, lam=lam, iters=iters, verts=len(S), max_move_mm=round(mv, 3), **tot))
        print('L2A2 grid', grid[-1], round(time.time() - t0), flush=True)
json.dump(dict(baseline=base_tot, grid=grid, cluster_vertices=len(seed)), open(os.path.join(out, 'l2a2_grid.json'), 'w'), indent=1)
print('L2A2 done')
