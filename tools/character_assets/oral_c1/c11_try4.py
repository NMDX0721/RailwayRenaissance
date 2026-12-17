import sys, os, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import c1_common as C, c1_scene as S, c11_lining as L
from mathutils import Vector
sc = S.Scene(); env = L.Env(sc); MM = 0.001
c = L.build(sc, env, 'C'); bag = c['bag']; T = bag.T
lv = 100; e = env.get(lv)
V = c['V1']
own = C.bvh(V, T)
hit = sorted({i for i, _ in own.overlap(e['crown']['gum_l_visible'])} | {i for i, _ in own.overlap(e['crown']['teeth_l'])})
N = L.P.vertex_normals(V, T)
sg = 1.0 if np.einsum('ij,ij->i', N, V - V.mean(0)).sum() >= 0 else -1.0
for t in hit:
    cen = V[T[t]].mean(0)
    if bag.dist[T[t]].min() < 3 * MM:
        continue
    n = np.cross(V[T[t][1]] - V[T[t][0]], V[T[t][2]] - V[T[t][0]]); n /= np.linalg.norm(n)
    h = e['skin'].ray_cast(Vector(cen), Vector((0, -1, 0)), 0.1)
    hd = e['skin'].ray_cast(Vector(cen), Vector((0, 0, -1)), 0.1)
    loc, nn, _, dd = e['gum_l' if False else 'teeth_l'].find_nearest(Vector(cen))
    print('PEN', np.round((cen - [0, 0, C.Z0]) / MM, 1), 'tri n', np.round(n * sg, 2), 'push h', round(float(np.linalg.norm(V[T[t]] .mean(0) - c['bag'].V1[T[t]].mean(0)) / MM), 2),
          'skin ahead(-y) mm', None if h[0] is None else round(h[3] / MM, 2), 'skin below mm', None if hd[0] is None else round(hd[3] / MM, 2), 'geo', round(bag.dist[T[t]].min() / MM, 1))
