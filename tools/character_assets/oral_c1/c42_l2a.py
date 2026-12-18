# R8-L2 step 2: L2-A topology-preserving corner repair on top of A3+L1. Corner vertices (|x|>14 mm) get an additive displacement e0/e1 (A0/A100 ends),
# solved against all levels 0,10..100 at once; pairs are separated along their own normals, flips/folds relaxed, L1 crown clearance kept.
# usage: blender -b --factory-startup -P c42_l2a.py -- outdir(data) [maxround]
import sys, os, json, time, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from c42_common import *

out = os.path.abspath(sys.argv[sys.argv.index('--') + 1])
rounds = int(sys.argv[sys.argv.index('--') + 2]) if len(sys.argv) > sys.argv.index('--') + 2 else 60
b = Base()
W, T = b.W, b.T
STEP, CAP_STEP, CAP_TOT, CLEAR = 0.06 * MM, 0.15 * MM, 0.6 * MM, 0.2 * MM
LV = list(range(0, 101, 10))
mask = b.corner
nbrs = {int(v): [u for u in W.A[v] if mask[u]] for v in np.where(mask)[0]}
e0 = np.zeros_like(b.R0)
e1 = np.zeros_like(b.R1)
t0 = time.time()
hist = []
for it in range(rounds):
    P0 = np.zeros_like(e0)
    P1 = np.zeros_like(e1)
    tot = dict(pairs=0, flips=0, folds=0, crown=0)
    for lv in LV:
        t = lv / 100.0
        V = b.lerp(b.R0 + e0, b.R1 + e1, lv)
        d = defects(b, V, lv)
        push = np.zeros_like(V)
        cen = V[T].mean(1)
        for x, y in d['pairs']:
            for p, q in ((x, y), (y, x)):
                nn = d['n'][p]
                s = np.sign(np.dot(cen[p] - cen[q], nn)) or 1.0
                for v in T[p]:
                    if mask[v]:
                        push[v] += s * nn * STEP
        tot['pairs'] += len(d['pairs'])
        # flips and folds: relax towards the neighbour mean
        bad = set(d['flips']) | {a for a, _ in d['folds']} | {c for _, c in d['folds']}
        tot['flips'] += len(d['flips'])
        tot['folds'] += len(d['folds'])
        vs = {int(v) for i in bad for v in T[i]}
        for v in vs:
            if mask[v] and nbrs[v]:
                push[v] += 0.5 * (V[nbrs[v]].mean(0) - V[v])
        # keep the L1 crown clearance: corner vertices closer than CLEAR to the crowns are pushed out
        cr = b.ev.level(lv)
        close = 0
        for v in np.where(mask)[0]:
            if min(cr.bvh[k].find_nearest(Vector(V[v]))[3] for k in cr.bvh) < CLEAR + 0.0008:
                sd, u = L1.out_direction(cr, V[v])
                if sd < CLEAR:
                    push[v] += u * (CLEAR - sd)
                    close += 1
        tot['crown'] += close
        P0 += (1 - t) * push
        P1 += t * push
    nl = len(LV)
    for P, e in ((P0, e0), (P1, e1)):
        m = np.linalg.norm(P, axis=1)
        sc_ = np.minimum(1.0, CAP_STEP / np.maximum(m, 1e-12))
        e += P * sc_[:, None] / max(1.0, nl / 4)
    # smooth the displacement field and cap
    for e in (e0, e1):
        e2 = e.copy()
        for v, nb in nbrs.items():
            if nb:
                e2[v] = 0.8 * e[v] + 0.2 * e[nb].mean(0)
        e[:] = e2
        m = np.linalg.norm(e, axis=1)
        e *= np.minimum(1.0, CAP_TOT / np.maximum(m, 1e-12))[:, None]
    hist.append(dict(round=it, **tot, max_e0_mm=round(float(np.linalg.norm(e0, axis=1).max() / MM), 3), max_e1_mm=round(float(np.linalg.norm(e1, axis=1).max() / MM), 3)))
    print('L2A', hist[-1], round(time.time() - t0), flush=True)
    if tot['pairs'] + tot['flips'] + tot['folds'] + tot['crown'] == 0:
        break
np.savez_compressed(os.path.join(out, 'l2a_displacement.npz'), e0=e0, e1=e1)
json.dump(hist, open(os.path.join(out, 'l2a_history.json'), 'w'), indent=1)
print('L2A done')
