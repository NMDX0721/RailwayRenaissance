# R8-L1 step 4: geometric-compatibility stress tests (NOT a Mouth_A V2 design): moderate mouth-corner width change and vertical opening change,
# on the A3 geometry and on L1, static (same repaired shape) and re-solved (repair re-run for the posed shape).
# usage: blender -b --factory-startup -P c41_stress.py -- outdir
import sys, os, json, math, time, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from c41_geom import *
import c1_visibility as VIS
import c41_l1 as L1

out = sys.argv[sys.argv.index('--') + 1]
sc = S.Scene()
W = Weld(sc)
ev = Eval(sc, W)
reg = Region(W)
V0, V1 = W.V0.copy(), W.V1.copy()
z = np.load(os.path.join(out, 'l1_displacement.npz'))
R0, R1 = V0 + z['d0'], V1 + z['d1']
mc = VIS.camera(sc)
lerp = lambda A, B, lv: A + (B - A) * lv / 100.0
t0 = time.time()


def wfield(V, k):
    wx = 1 - P.smooth01((np.abs(V[:, 0]) - 24 * MM) / (16 * MM))
    wz = 1 - P.smooth01((np.abs(V[:, 2] - mc[2]) - 12 * MM) / (13 * MM))
    wy = 1 - P.smooth01((V[:, 1] + 0.055) / 0.02)
    o = V.copy()
    o[:, 0] *= 1 + (k - 1) * wx * wz * wy
    return o


def metrics(A, B, lvs):
    r = evaluate(ev, reg, A, B, lvs)
    return {lv: {k: v[k] for k in ('skin_x_teeth_u', 'skin_x_teeth_l', 'skin_x_gum_u', 'skin_x_gum_l', 'skin_self_intersections', 'true_flip', 'ring_inside_teeth', 'ring_min_teeth_clear_mm')} for lv, v in r.items()}


def bad(m, ref):
    return any(m[k] > ref[k] for k in ('skin_x_teeth_u', 'skin_x_teeth_l', 'skin_x_gum_u', 'skin_x_gum_l', 'skin_self_intersections', 'true_flip', 'ring_inside_teeth'))


R = {'note': 'k = lateral width scale of skin/cav around the lips (teeth/gum not widened), j = Mouth_A extrapolation; compatibility stress tests only, not a Mouth_A V2 design, no preferred target'}
# ---- thickness of the lip at the ring (distance to the far skin surface), before/after
far_T = W.T['skin'][(W.dist[W.T['skin']].min(1) >= 4.0 * MM) & (W.dist[W.T['skin']].min(1) <= 12 * MM)]
ring = np.array(W.ring)
th = {}
for lv, (A, B) in ((0, (V0, R0)), (100, (V1, R1))):
    a = np.array([C.bvh(V0 if lv == 0 else V1, far_T).find_nearest(Vector((V0 if lv == 0 else V1)[v]))[3] for v in ring]) / MM
    b = np.array([C.bvh(B, far_T).find_nearest(Vector(B[v]))[3] for v in ring]) / MM
    th[f'A{lv}'] = dict(ring_to_far_skin_before_min_mm=round(float(a.min()), 2), median_before_mm=round(float(np.median(a)), 2),
                        after_min_mm=round(float(b.min()), 2), after_median_mm=round(float(np.median(b)), 2),
                        lower_arc_before_median=round(float(np.median([a[i] for i, v in enumerate(ring) if V0[v][2] < mc[2]])), 2),
                        lower_arc_after_median=round(float(np.median([b[i] for i, v in enumerate(ring) if V0[v][2] < mc[2]])), 2))
R['lip_thickness_at_ring'] = th
print('STR thickness', th, flush=True)
# ---- static stress
ks = [0.9, 0.95, 1.0, 1.05, 1.1, 1.15]
js = [0.8, 0.9, 1.0, 1.1, 1.2]
R['static'] = {'A3': {}, 'L1': {}}
for name, (A, B) in {'A3': (V0, V1), 'L1': (R0, R1)}.items():
    ref = metrics(A, B, [0, 100])
    for k in ks:
        Ak, Bk = wfield(A, k), wfield(B, k)
        R['static'][name][f'k={k}'] = metrics(Ak, Bk, [0, 50, 100])
    for j in js:
        Vj = lerp(A, B, 100 * j)
        R['static'][name][f'j={j}'] = metrics(Vj, Vj, [100 * j])
    print('STR static', name, round(time.time() - t0), flush=True)


def firstbad(name, keys, key_levels):
    ref = R['static'][name]['k=1.0'] if key_levels == 'k' else R['static'][name]['j=1.0']
    out_ = {}
    for key in keys:
        m = R['static'][name][key]
        out_[key] = {lv: dict(inter=m[lv]['skin_x_teeth_l'] + m[lv]['skin_x_gum_l'] + m[lv]['skin_x_teeth_u'] + m[lv]['skin_x_gum_u'], ring_inside=m[lv]['ring_inside_teeth'], min_clear=m[lv]['ring_min_teeth_clear_mm']) for lv in m}
    return out_


R['static_summary'] = {n: {**firstbad(n, [f'k={k}' for k in ks], 'k'), **firstbad(n, [f'j={j}' for j in js], 'j')} for n in ('A3', 'L1')}
for n in ('A3', 'L1'):
    print('STR summary', n, {k: {lv: (x['inter'], x['ring_inside'], x['min_clear']) for lv, x in v.items()} for k, v in R['static_summary'][n].items()}, flush=True)
# ---- re-solved L1 (repair re-run for the posed shape): how much displacement it needs and whether it closes
R['re_solved'] = {}
cases = [('k=0.9', 0, wfield(V0, 0.9), 0), ('k=0.9', 100, wfield(V1, 0.9), 100), ('k=1.1', 0, wfield(V0, 1.1), 0), ('k=1.1', 100, wfield(V1, 1.1), 100),
         ('j=0.8', 80, lerp(V0, V1, 80), 80), ('j=0.9', 90, lerp(V0, V1, 90), 90), ('j=1.1', 110, lerp(V0, V1, 110), 110), ('j=1.2', 120, lerp(V0, V1, 120), 120)]
for name, lv, Vp, level in cases:
    d, hist = L1.solve_end(ev, W, reg, level, Vp)
    m = np.linalg.norm(d, axis=1)
    r = evaluate(ev, reg, Vp + d, Vp + d, [level])[str(level)]
    base = evaluate(ev, reg, Vp, Vp, [level])[str(level)]
    R['re_solved'][f'{name}@A{lv}'] = dict(moved=int((m > 1e-7).sum()), max_mm=round(float(m.max() / MM), 3), over_1mm=int((m > 1 * MM).sum()), rounds_used=len(hist),
                                          unrepaired={k: base[k] for k in ('skin_x_teeth_u', 'skin_x_teeth_l', 'skin_x_gum_l', 'ring_inside_teeth', 'ring_min_teeth_clear_mm')},
                                          repaired={k: r[k] for k in ('skin_x_teeth_u', 'skin_x_teeth_l', 'skin_x_gum_l', 'ring_inside_teeth', 'ring_min_teeth_clear_mm')})
    print('STR resolve', name, lv, R['re_solved'][f'{name}@A{lv}'], round(time.time() - t0), flush=True)
json.dump(R, open(os.path.join(out, 'stress_compat.json'), 'w'), indent=1)
print('STR done')
