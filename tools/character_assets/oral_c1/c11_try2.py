import sys, os, json, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import c1_common as C, c1_scene as S, c1_proxy as P, c11_lining as L
sc = S.Scene(); env = L.Env(sc); bag = L.Bag(sc); lin = P.build_lining(sc)
MM = 0.001
cands = {'R03A': dict(V0=lin['V0'], V1=lin['V1'], T=lin['T'], junction=lin['junction'], bag=bag), 'C': L.build(sc, env, 'C')}
T = bag.T
for n, c in cands.items():
    V = c['V1']; V0 = c['V0']
    a, la = L.tri_normals(V, T); b, lb = L.tri_normals(V0, T)
    fl = np.where((np.einsum('ij,ij->i', a, b) < 0) & (lb > 1e-10))[0]
    cen = V[T[fl]].mean(1) / MM
    print('FLIP', n, len(fl), 'x', cen[:, 0].min().round(1), cen[:, 0].max().round(1), 'y', cen[:, 1].min().round(1), cen[:, 1].max().round(1), 'z-Z0', (cen[:, 2].min() - C.Z0 / MM).round(1), (cen[:, 2].max() - C.Z0 / MM).round(1),
          'geo_from_ring_mm', np.round(np.percentile(bag.dist[T[fl]].min(1) / MM, [0, 50, 100]), 1))
    # is the flip present in the original bag between levels? compare with bag only
    E = np.unique(np.sort(np.vstack([T[:, [0, 1]], T[:, [1, 2]], T[:, [2, 0]]]), axis=1), axis=0)
    q = np.linalg.norm(V[E[:, 0]] - V[E[:, 1]], axis=1) / np.maximum(np.linalg.norm(V0[E[:, 0]] - V0[E[:, 1]], axis=1), 1e-9)
    qb = np.linalg.norm(bag.V1[E[:, 0]] - bag.V1[E[:, 1]], axis=1) / np.maximum(np.linalg.norm(bag.V0[E[:, 0]] - bag.V0[E[:, 1]], axis=1), 1e-9)
    big = np.where(q > 2)[0]
    print('EDGE', n, 'over2x', len(big), 'of which also over2x in the original bag', int((qb[big] > 2).sum()), 'baseline total over2x', int((qb > 2).sum()))
    mid = V[E[big]].mean(1) / MM
    print('EDGE  at x', np.round(np.percentile(mid[:, 0], [0, 50, 100]), 1), 'y', np.round(np.percentile(mid[:, 1], [0, 50, 100]), 1), 'z-Z0', np.round(np.percentile(mid[:, 2] - C.Z0 / MM, [0, 50, 100]), 1))
    d0 = np.linalg.norm(c['V0'] - bag.V0, axis=1) / MM; d1 = np.linalg.norm(c['V1'] - bag.V1, axis=1) / MM
    print('PUSH', n, 'max A0', d0.max().round(2), 'A100', d1.max().round(2), 'verts>1mm', int((d0 > 1).sum()), int((d1 > 1).sum()), 'max |d1-d0|', (np.linalg.norm((c['V1'] - bag.V1) - (c['V0'] - bag.V0), axis=1).max() / MM).round(2))
