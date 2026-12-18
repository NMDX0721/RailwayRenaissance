# R8-L1 step 2: L1 minimal geometry repair (vertex displacement only; topology, UV, skin weights and the other 19 shape keys untouched).
# usage: blender -b --factory-startup -P c41_l1.py -- outdir
import sys, os, json, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from c41_geom import *

MARGIN = 0.2 * MM


def propagate(W, src_ids, src_vec, G):
    """multi-source geodesic propagation over the skin graph: every vertex takes the vector of its nearest source, scaled by a cosine falloff over G"""
    n = len(W.V0)
    dist = np.full(n, 1e9)
    own = np.full(n, -1)
    h = []
    for s in src_ids:
        dist[s] = 0.0
        own[s] = s
        h.append((0.0, s))
    heapq.heapify(h)
    while h:
        d, v = heapq.heappop(h)
        if d > dist[v] or d > G:
            continue
        for u in W.A[v]:
            nd = d + float(np.linalg.norm(W.V0[u] - W.V0[v]))
            if nd < dist[u] and nd <= G:
                dist[u] = nd
                own[u] = own[v]
                heapq.heappush(h, (nd, u))
    out = np.zeros((n, 3))
    m = own >= 0
    wgt = 0.5 * (1 + np.cos(np.pi * np.minimum(dist, G) / G))
    for v in np.where(m)[0]:
        out[v] = src_vec[own[v]] * wgt[v]
    return out, dist


def out_direction(cr, p):
    best = None
    for k in ('teeth_l', 'gum_l', 'teeth_u', 'gum_u'):
        loc, n, _, d = cr.bvh[k].find_nearest(Vector(p))
        inside = abs(winding(*cr.m[k], [p])[0]) > 0.5 if d < 0.0015 else False
        sd = -d if inside else d
        vec = (np.array(loc) - p) if inside else (p - np.array(loc))
        if best is None or sd < best[0]:
            best = (sd, vec / max(np.linalg.norm(vec), 1e-12))
    return best


def solve_end(ev, W, reg, lv, V, margin=MARGIN, gmax=8.0 * MM, rounds=40, smooth_g=4.0 * MM):
    """vertex-only repair: samples = region vertices, triangle edge midpoints and centroids; every sample closer than `margin` to the crowns pushes its
    vertices out along the crown outward direction; the displacement field is Laplacian-smoothed between rounds (ring and far field are not special-cased)."""
    cr = ev.level(lv)
    T = reg.T
    aff = np.where(W.dist <= gmax)[0]
    d = np.zeros((len(W.V0), 3))
    nbrs = {int(v): [u for u in W.A[v] if W.dist[u] <= gmax] for v in aff}
    hist = []
    for it in range(rounds):
        Vn = V + d
        push = np.zeros_like(d)
        cnt = 0
        near = lambda p: min(cr.bvh[k].find_nearest(Vector(p))[3] for k in cr.bvh) < margin + 0.0015
        # vertices
        samples = [(p, (int(v),)) for v, p in zip(aff, Vn[aff])]
        # midpoints and centroids
        P3 = Vn[T]
        mids = np.concatenate([(P3[:, 0] + P3[:, 1]) / 2, (P3[:, 1] + P3[:, 2]) / 2, (P3[:, 2] + P3[:, 0]) / 2, P3.mean(1)])
        idxs = [(t[0], t[1]) for t in T] + [(t[1], t[2]) for t in T] + [(t[2], t[0]) for t in T] + [tuple(t) for t in T]
        samples += [(p, tuple(int(x) for x in ix)) for p, ix in zip(mids, idxs)]
        best = {}
        for p, ix in samples:
            if not near(p):
                continue
            sd, u = out_direction(cr, p)
            if sd < margin:
                cnt += 1
                dv = u * (margin - sd)
                for v in ix:
                    if v not in best or np.linalg.norm(dv) > np.linalg.norm(best[v]):
                        best[v] = dv
        hist.append(cnt)
        if cnt == 0:
            break
        for v, dv in best.items():
            d[v] += dv
        for _ in range(2 if it < rounds // 2 else 0):
            d2 = d.copy()
            for v in aff:
                if W.dist[v] > smooth_g:
                    continue
                nb = nbrs[int(v)]
                if nb:
                    d2[v] = 0.6 * d[v] + 0.4 * np.mean(d[nb], axis=0)
            d = d2
    return d, hist


if __name__ == '__main__':
    out = sys.argv[sys.argv.index('--') + 1]
    os.makedirs(out, exist_ok=True)
    sc = S.Scene()
    W = Weld(sc)
    ev = Eval(sc, W)
    reg = Region(W)
    V0, V1 = W.V0.copy(), W.V1.copy()
    res = {'baseline': evaluate(ev, reg, V0, V1, (0, 25, 50, 75, 100))}
    print('L1 baseline', {lv: (r['skin_x_teeth_u'], r['skin_x_teeth_l'], r['skin_x_gum_l'], r['skin_self_intersections'], r['true_flip'], r['ring_inside_teeth']) for lv, r in res['baseline'].items()}, flush=True)
    d0, h0 = solve_end(ev, W, reg, 0, V0)
    d1, h1 = solve_end(ev, W, reg, 100, V1)
    dist = W.dist
    u0, u1 = h0, h1
    L1_0, L1_1 = V0 + d0, V1 + d1
    res['L1'] = evaluate(ev, reg, L1_0, L1_1, (0, 25, 50, 75, 100))
    mag0, mag1 = np.linalg.norm(d0, axis=1), np.linalg.norm(d1, axis=1)
    res['L1_displacement'] = dict(ring_vertices_needing_repair=[u0, u1], moved_vertices=[int((mag0 > 1e-7).sum()), int((mag1 > 1e-7).sum())],
                                  max_mm=[round(float(mag0.max() / MM), 3), round(float(mag1.max() / MM), 3)])
    print('L1 result', {lv: (r['skin_x_teeth_u'], r['skin_x_teeth_l'], r['skin_x_gum_l'], r['skin_self_intersections'], r['true_flip'], r['ring_inside_teeth'], r['ring_min_teeth_clear_mm']) for lv, r in res['L1'].items()}, res['L1_displacement'], flush=True)
    json.dump(res, open(os.path.join(out, 'l1_eval.json'), 'w'), indent=1)
    np.savez_compressed(os.path.join(out, 'l1_displacement.npz'), d0=d0, d1=d1, dist=dist)
