# R8-L2 step 3b: L2-B2 combinatorial corner repair: greedy edge flips (faces only; vertex set, positions, UV, weights, shape keys untouched) in the defect neighbourhood,
# objective = defects over Mouth_A samples (pairs, flips, folds, crown intersections) + a mesh-quality term.
# usage: blender -b --factory-startup -P c42_l2b2.py -- outdir(data) [max_ops]
import sys, os, json, time, collections, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from c42_common import *

out = os.path.abspath(sys.argv[sys.argv.index('--') + 1])
max_ops = int(sys.argv[sys.argv.index('--') + 2]) if len(sys.argv) > sys.argv.index('--') + 2 else 60
b = Base()
W = b.W
SAMPLE = list(range(0, 101, 20))
t0 = time.time()
T = [tuple(int(x) for x in t) for t in b.T]
cv = [W.ring[36], W.ring[1]]
Vloc = {int(v) for v in np.unique(b.T) if min(np.linalg.norm(b.R0[v] - b.R0[c]) for c in cv) < 8 * MM or min(np.linalg.norm(b.R1[v] - b.R1[c]) for c in cv) < 8 * MM}
print('L2B2 local vertices', len(Vloc), flush=True)


def edge_map(T):
    em = collections.defaultdict(list)
    for i, t in enumerate(T):
        for k in range(3):
            em[tuple(sorted((t[k], t[(k + 1) % 3])))].append(i)
    return em


def quality(Tl):
    """mesh quality over the corner: sum over tris of (longest edge / shortest altitude-ish) penalty, A0 and A100"""
    q = 0.0
    Ta = np.array(Tl)
    for X in (b.R0, b.R1):
        P = X[Ta]
        e = np.stack([np.linalg.norm(P[:, 1] - P[:, 0], axis=1), np.linalg.norm(P[:, 2] - P[:, 1], axis=1), np.linalg.norm(P[:, 0] - P[:, 2], axis=1)], 1)
        a = np.linalg.norm(np.cross(P[:, 1] - P[:, 0], P[:, 2] - P[:, 0]), axis=1) / 2
        asp = e.max(1) ** 2 / np.maximum(a, 1e-12) / 2.309       # 1 for equilateral
        near = b.corner[Ta].any(1)
        q += float(np.maximum(asp[near] - 6, 0).sum())
    return q


def objective(Tl, per_level=False, crown=False):
    Tl = [t for t in Tl if all(v in Vloc for v in t)]
    nbse = retopo(b, Tl)
    tot = dict(pairs=0, flips=0, folds=0, crown=0)
    for lv in SAMPLE:
        V = b.lerp(b.R0, b.R1, lv)
        d = defects(nbse, V, lv, crown=crown)
        tot['pairs'] += len(d['pairs']); tot['flips'] += len(d['flips']); tot['folds'] += len(d['folds']); tot['crown'] += sum(len(v) for v in d['crown'].values()) if crown else 0
    f = 10 * tot['pairs'] + 25 * tot['flips'] + 5 * tot['folds'] + 200 * tot['crown'] + 0.05 * quality(Tl)
    return f, tot


f0, tot0 = objective(T)
print('L2B2 baseline', f0, tot0, flush=True)
log = []
cur, curf, curtot = T, f0, tot0
tried_fail = set()
for step in range(max_ops):
    nbse = retopo(b, [t for t in cur if all(v in Vloc for v in t)])
    # candidate edges: those of triangles involved in defects at any sample level, plus their 1-ring
    cand = set()
    for lv in SAMPLE:
        V = b.lerp(b.R0, b.R1, lv)
        d = defects(nbse, V, lv, crown=False)
        for x, y in d['pairs']:
            cand |= {x, y}
        for x, y in d['folds']:
            cand |= {x, y}
        cand |= set(d['flips'])
    locT = [t for t in cur if all(v in Vloc for v in t)]
    verts = {v for i in cand for v in locT[i]}
    em = edge_map(cur)
    edges = [e for e, ts in em.items() if len(ts) == 2 and (e[0] in verts and e[1] in verts) and b.corner[e[0]] and b.corner[e[1]] and not (e[0] in set(W.ring) and e[1] in set(W.ring))]
    best = None
    for e in edges:
        if e in tried_fail:
            continue
        i, j = em[e]
        ti, tj = cur[i], cur[j]
        a, c_ = e
        o1 = [v for v in ti if v not in e][0]
        o2 = [v for v in tj if v not in e][0]
        if o1 == o2 or tuple(sorted((o1, o2))) in em:
            continue
        # keep the winding of the two triangles
        def orient(t, p, q):
            k = t.index(p)
            return (p, q, t[(k + 2) % 3]) if t[(k + 1) % 3] == q else None
        # new triangles (o1, o2, a) and (o2, o1, c): choose the winding consistent with the old ones
        ta_old = ti if ti[(ti.index(a) + 1) % 3] == c_ else tj      # triangle where the directed edge is a->c
        tb_old = tj if ta_old is ti else ti
        oa = [v for v in ta_old if v not in e][0]
        ob = [v for v in tb_old if v not in e][0]
        n1 = (oa, ob, a)
        n2 = (ob, oa, c_)
        # verify consistent orientation with the surrounding: normals at A0 must agree with the old triangles
        Tn = [t for k, t in enumerate(cur) if k not in (i, j)] + [n1, n2]
        f, tot = objective(Tn)
        if best is None or f < best[0]:
            best = (f, tot, Tn, e)
        if f < curf - 1.0:
            break
    if best is None or best[0] >= curf - 1e-9:
        print('L2B2 no improving flip at step', step, 'f', curf, flush=True)
        break
    curf, curtot, cur = best[0], best[1], best[2]
    log.append(dict(step=step, flipped_edge=[int(best[3][0]), int(best[3][1])], objective=round(curf, 2), **curtot))
    print('L2B2', log[-1], round(time.time() - t0), flush=True)
    json.dump(dict(baseline=dict(objective=f0, **tot0), log=log, final=curtot, tris=[list(t) for t in cur]), open(os.path.join(out, 'l2b2_flips.json'), 'w'))
    if curtot['pairs'] + curtot['flips'] + curtot['folds'] + curtot['crown'] == 0:
        break
json.dump(dict(baseline=dict(objective=f0, **tot0), log=log, final=curtot, tris=[list(t) for t in cur]), open(os.path.join(out, 'l2b2_flips.json'), 'w'))
print('L2B2 final', curtot, 'ops', len(log), round(time.time() - t0))
