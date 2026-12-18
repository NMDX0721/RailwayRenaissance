# R8-L1 steps 2b/4: L1 checks (thickness, visible change, pre-existing A3 flips/self-intersections), stress tests, and the continuous 0..100 step-1 sweep.
# usage: blender -b --factory-startup -P c41_checks.py -- outdir [quick]
import sys, os, json, math, time, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from c41_geom import *
import c1_visibility as VIS
import c41_l1 as L1

out = sys.argv[sys.argv.index('--') + 1]
quick = 'quick' in sys.argv
sc = S.Scene()
W = Weld(sc)
ev = Eval(sc, W)
reg = Region(W)
V0, V1 = W.V0.copy(), W.V1.copy()
z = np.load(os.path.join(out, 'l1_displacement.npz'))
R0, R1 = V0 + z['d0'], V1 + z['d1']
mc = VIS.camera(sc)
R = {}
t0 = time.time()
lerp = lambda A, B, lv: A + (B - A) * lv / 100.0

# ---------------------------------------------------------------- 1. thickness and visible change
far_T = W.T['skin'][(W.dist[W.T['skin']].min(1) >= 3.0 * MM) & (W.dist[W.T['skin']].min(1) <= 12 * MM)]
moved = {lv: np.where(np.linalg.norm((z['d0'] if lv == 0 else z['d1']), axis=1) > 1e-7)[0] for lv in (0, 100)}
th = {}
for lv, (A, B) in ((0, (V0, R0)), (100, (V1, R1))):
    bv = C.bvh(A, far_T)
    bv2 = C.bvh(B, far_T)
    m = moved[lv]
    t_a = np.array([bv.find_nearest(Vector(A[v]))[3] for v in m]) / MM
    t_b = np.array([bv2.find_nearest(Vector(B[v]))[3] for v in m]) / MM
    th[str(lv)] = dict(moved=int(len(m)), min_lip_thickness_before_mm=round(float(t_a.min()), 2), min_after_mm=round(float(t_b.min()), 2),
                       median_before_mm=round(float(np.median(t_a)), 2), median_after_mm=round(float(np.median(t_b)), 2))
R['lip_thickness_at_moved_vertices'] = th
vis = {}
for lv, (A, B) in ((0, (V0, R0)), (100, (V1, R1))):
    s = sc.surfaces(lv)
    scene = {k: s[k] for k in ('skin', 'teeth_u', 'teeth_l', 'gum_u', 'gum_l')}
    scene['skin'] = (A, W.T['skin'])
    scene['skin'] = (A, W.T['skin'])
    # fold cav in so that the opening is closed on the inside as in the real model
    Vp, Tp, ids = VIS.pack(sc, {'skin': (A, W.T['skin']), 'cav': (A, W.T['cav']), 'teeth_u': s['teeth_u'], 'teeth_l': s['teeth_l'], 'gum_u': s['gum_u'], 'gum_l': s['gum_l']})
    bvs = C.bvh(Vp, Tp)
    m = moved[lv]
    d = (z['d0'] if lv == 0 else z['d1'])
    for vn, yaw in (('front', 0), ('q45', 45)):
        y = math.radians(yaw)
        pos = mc + VIS.DIST * np.array([-math.sin(y), -math.cos(y), 0.0])
        vv = []
        for v in m:
            dd = A[v] - pos
            dist = np.linalg.norm(dd)
            hit = bvs.ray_cast(Vector(pos), Vector(dd / dist), dist - 0.00003)
            if hit[0] is None:
                vv.append(v)
        vv = np.array(vv, int)
        # displacement seen in the image plane (perpendicular to the view direction)
        f = (mc - pos) / VIS.DIST
        perp = lambda vec: np.linalg.norm(vec - np.outer(vec @ f, f), axis=1) if vec.ndim > 1 else None
        vis[f'A{lv}_{vn}'] = dict(visible_moved_vertices=int(len(vv)),
                                  max_screen_plane_shift_mm=round(float((perp(d[vv]).max() if len(vv) else 0) / MM), 3),
                                  max_total_shift_of_visible_mm=round(float((np.linalg.norm(d[vv], axis=1).max() if len(vv) else 0) / MM), 3))
R['visible_change_of_moved_vertices'] = vis
print('CHK thickness', th, flush=True)
print('CHK visible', vis, flush=True)

# ---------------------------------------------------------------- 2. pre-existing A3 flips and self-intersections: where
T = reg.T
for name, (A, B) in {'A3': (V0, V1), 'L1': (R0, R1)}.items():
    rows = {}
    for lv in (0, 50, 100):
        V = lerp(A, B, lv)
        bv = C.bvh(V, T)
        tri_sets = [set(t) for t in T]
        pairs = [(a, b) for a, b in bv.overlap(bv) if a < b and not (tri_sets[a] & tri_sets[b])]
        loc = []
        for a, b in pairs:
            c = (V[T[a]].mean(0) + V[T[b]].mean(0)) / 2
            loc.append([round(float(c[0] / MM), 1), round(float((c[2] - C.Z0) / MM), 1), round(float(W.dist[T[a]].min() / MM), 1)])
        rows[str(lv)] = loc
    R.setdefault('self_intersection_locations_x_z_geo', {})[name] = rows
print('CHK selfint', {k: {lv: len(v) for lv, v in r.items()} for k, r in R['self_intersection_locations_x_z_geo'].items()}, flush=True)

# ---------------------------------------------------------------- 3. continuous sweep 0..100 step 1 (all metrics every level)
sw = {'A3': {}, 'L1': {}}
for name, (A, B) in {'A3': (V0, V1), 'L1': (R0, R1)}.items():
    for lv in range(0, 101):
        sw[name][str(lv)] = evaluate(ev, reg, A, B, [lv], include_clear=True)[str(lv)]
    mx = lambda k: max(v[k] for v in sw[name].values())
    print('CHK sweep', name, {k: mx(k) for k in ('skin_x_teeth_u', 'skin_x_teeth_l', 'skin_x_gum_u', 'skin_x_gum_l', 'skin_self_intersections', 'true_flip', 'fold_edges', 'ring_inside_teeth')}, 'min ring clear', min(v['ring_min_teeth_clear_mm'] for v in sw[name].values()), round(time.time() - t0), flush=True)
R['sweep_0_100_step1'] = sw
json.dump(R, open(os.path.join(out, 'l1_checks.json'), 'w'), indent=1)
print('CHK done')
