import sys, os, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from c42_common import *
b = Base(); W, T = b.W, b.T
V = b.R0
d = defects(b, V, 0, crown=False)
cv = W.ring[36]
cp = V[cv]
print('DB2 corner ring vertex', cv, np.round((cp) / MM, 2).tolist(), 'ring idx37/35 pos', np.round((V[W.ring[37]] - cp) / MM, 2).tolist(), np.round((V[W.ring[35]] - cp) / MM, 2).tolist())
ringset = set(W.ring)
n = d['n']
for (a, c_) in d['pairs']:
    if V[T[a]].mean(0)[0] < 0:
        continue
    ca, cb = V[T[a]].mean(0), V[T[c_]].mean(0)
    # penetration depth: signed distances of b's vertices to plane a and a's to plane b
    da = [np.dot(V[v] - ca, n[a]) for v in T[c_]]
    db = [np.dot(V[v] - cb, n[c_]) for v in T[a]]
    print('DB2 pair', a, c_, 'n.n', round(float(np.dot(n[a], n[c_])), 2), 'rel_a(mm)', np.round((ca - cp) / MM, 1).tolist(), 'rel_b', np.round((cb - cp) / MM, 1).tolist(),
          'ringverts', sum(int(v in ringset) for v in list(T[a]) + list(T[c_])), 'geo', round(float(W.dist[T[a]].min() / MM), 1), round(float(W.dist[T[c_]].min() / MM), 1),
          'planes', np.round(np.array(da) / MM, 2).tolist(), np.round(np.array(db) / MM, 2).tolist(), 'cls', [str(S_) for S_ in []])
print('DB2 folds', [(a, c_, np.round((V[T[a]].mean(0) - cp) / MM, 1).tolist(), round(float(np.dot(n[a], n[c_])), 2)) for a, c_ in d['folds'] if V[T[a]].mean(0)[0] > 0])
# skin faces around corner: classes of the triangles (uv class) is unavailable on welded; list valence/vertices within 3 mm of the corner vertex
near = [v for v in np.unique(T) if np.linalg.norm(V[v] - cp) < 2.5 * MM]
print('DB2 near verts', len(near), [(int(v), np.round((V[v] - cp) / MM, 1).tolist(), int(v in ringset), round(float(W.dist[v] / MM), 2)) for v in near][:40])
