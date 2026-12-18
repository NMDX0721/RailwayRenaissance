import sys, os, json, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from c41_l1 import *
sc = S.Scene(); W = Weld(sc); ev = Eval(sc, W); reg = Region(W)
V0, V1 = W.V0.copy(), W.V1.copy()
z = np.load('docs/for-ai/r8_l1/data/l1_displacement.npz')
for name, (A, B) in {'base': (V0, V1), 'L1': (V0 + z['d0'], V1 + z['d1'])}.items():
    for lv in (0, 100):
        V = A + (B - A) * lv / 100
        cr = ev.level(lv); bv = C.bvh(V, reg.T)
        for k in ('teeth_l', 'gum_l', 'teeth_u'):
            ids = sorted({a for a, _ in bv.overlap(cr.cbvh[k])})
            rows = []
            for a in ids:
                t = reg.T[a]; c = V[t].mean(0)
                el = max(np.linalg.norm(V[t[i]] - V[t[(i + 1) % 3]]) for i in range(3)) / MM
                rows.append((round(float(c[0] / MM), 1), round(float((c[2] - C.Z0) / MM), 1), round(float(W.dist[t].min() / MM), 2), round(float(W.dist[t].max() / MM), 2), round(el, 2), int(sum(1 for v in t if v in set(W.ring)))))
            print('DBG', name, lv, k, len(ids), rows[:14], flush=True)
