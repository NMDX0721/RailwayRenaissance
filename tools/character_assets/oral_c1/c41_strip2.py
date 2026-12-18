# R8-L1 step 5b: strip vs the near skin (excluding triangles sharing the ring), visibility from the acceptance cameras, mean direction of the rows.
import sys, os, json, math, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from c41_geom import *
import c1_visibility as VIS
out = sys.argv[sys.argv.index('--') + 1]
sc = S.Scene(); W = Weld(sc); reg = Region(W); ev = Eval(sc, W)
z = np.load(os.path.join(out, 'l1_displacement.npz')); s = np.load(os.path.join(out, 'strip_rows.npz'))
R0, R1 = W.V0 + z['d0'], W.V1 + z['d1']
S0, S1, T = s['S0'], s['S1'], s['T']
n = S0.shape[1]
ring = np.array(W.ring)
mc = VIS.camera(sc)
res = {}
ringset = set(ring.tolist())
for lv in (0, 25, 50, 75, 100):
    Sx = (S0 + (S1 - S0) * lv / 100.0).reshape(-1, 3)
    Vl = R0 + (R1 - R0) * lv / 100.0
    bs = C.bvh(Sx, T)
    bk = C.bvh(Vl, reg.T)
    cnt = 0
    for a, b in bs.overlap(bk):
        sv = {int(ring[v]) for v in T[a] if v < n}          # strip vertices on the ring row = ring skin vertices
        if sv & set(int(x) for x in reg.T[b]):
            continue
        cnt += 1
    # visibility of strip triangle centroids
    cen = Sx[T].mean(1)
    scene = {'skin': (Vl, W.T['skin']), 'cav': (Vl, W.T['cav'])}
    cs = ev.level(lv).m
    Vp, Tp, ids = VIS.pack(sc, {'skin': (Vl, W.T['skin']), 'teeth_u': cs['teeth_u'], 'teeth_l': cs['teeth_l'], 'gum_u': cs['gum_u'], 'gum_l': cs['gum_l']})
    bv = C.bvh(Vp, Tp)
    vis = {}
    for vn, yaw in (('front', 0), ('q45', 45)):
        y = math.radians(yaw); pos = mc + VIS.DIST * np.array([-math.sin(y), -math.cos(y), 0.0])
        c = 0
        for p in cen:
            d = p - pos; dist = np.linalg.norm(d)
            if bv.ray_cast(Vector(pos), Vector(d / dist), dist - 0.00003)[0] is None:
                c += 1
        vis[vn] = c
    res[str(lv)] = dict(strip_x_near_skin_excluding_ring_neighbours=cnt, visible_strip_triangles=vis, triangles=int(len(T)))
    print('STP2', lv, res[str(lv)], flush=True)
mv = {}
for nm, SS, RR in (('A0', S0, R0), ('A100', S1, R1)):
    for r in range(1, SS.shape[0]):
        d = (SS[r] - SS[r - 1]) / MM
        mv[f'{nm}_row{r}_mean_step_xyz_mm'] = np.round(d.mean(0), 2).tolist()
        mv[f'{nm}_row{r}_lower_arc_mean_step_mm'] = np.round(d[R0[ring][:, 2] < mc[2]].mean(0), 2).tolist()
res['row_steps'] = mv
json.dump(res, open(os.path.join(out, 'strip_test2.json'), 'w'), indent=1)
