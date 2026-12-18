# R8-C1.1: Blender side of the figures: ring section segments, ID-mask renders of key states, candidate proxy OBJ files (A0 / A100).
# usage: blender -b --factory-startup -P c11_figs_export.py -- segdir objdir
import sys, os, json, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import c1_common as C, c1_scene as S, c1_proxy as P, c1_visibility as VIS, c11_lining as L, c11_cands as CD

MM = 0.001
seg, objd = sys.argv[sys.argv.index('--') + 1:][:2]
os.makedirs(seg, exist_ok=True)
os.makedirs(objd, exist_ok=True)
sc = S.Scene()
env = L.Env(sc)
mc = VIS.camera(sc)
cands = CD.make_all(sc, env)
bag = cands['ORIG']['bag']
# ---- sections through the lower lip ring
for lv in (0, 100):
    s = sc.surfaces(lv)
    for xmm in (0.35, 8.0, -8.0):
        d = {k: S.plane_segments(*s[k], 0, xmm * MM) for k in ('skin', 'teeth_u', 'teeth_l', 'gum_u', 'gum_l')}
        for n in ('ORIG', 'C35', 'B'):
            c = cands[n]
            V = c['V0'] * (1 - lv / 100.0) + c['V1'] * lv / 100.0
            d['lining_' + n] = S.plane_segments(V, c['T'], 0, xmm * MM)
            ring = V[c['junction']]
            d['ring_' + n] = ring[np.abs(ring[:, 0] - xmm * MM) < 1.2 * MM]
        np.savez_compressed(os.path.join(seg, f'ringsec_x{xmm:+.2f}_A{lv:03d}.npz'), **d)
print('FIG sections done', flush=True)
# ---- ID renders
for lv in (100,):
    c = cands['C35']
    Vc = c['V0'] * (1 - lv / 100.0) + c['V1'] * lv / 100.0
    states = {'Baseline_oldbag': P.state_surfaces(sc, lv, 'Baseline'), 'Full_R03A': P.state_surfaces(sc, lv, 'Full')}
    f = P.state_surfaces(sc, lv, 'Full')
    f['p_vest'] = (Vc, c['T'])
    states['Full_C35'] = f
    for nm, surf in states.items():
        for vn, yaw in (('front', 0), ('q45', 45)):
            img, depth = VIS.render_ids(sc, surf, mc, yaw)
            np.savez_compressed(os.path.join(seg, f'id_{nm}_{vn}_A{lv:03d}.npz'), id=img)
            print('FIG id', nm, vn, flush=True)
# ---- proxy OBJ files
for n in ('A', 'B', 'C35'):
    c = cands[n]
    for lv, V in ((0, c['V0']), (100, c['V1'])):
        with open(os.path.join(objd, f'Lining_{n}_A{lv:03d}.obj'), 'w') as fh:
            fh.write(f'# R8-C1.1 candidate {n} ({CD.NOTES[n]}), Mouth_A={lv}, Blender world metres (Z up, face -Y), isolated experimental proxy, not for the runtime\n')
            for v in V:
                fh.write('v %.6f %.6f %.6f\n' % tuple(v))
            for t in c['T']:
                fh.write('f %d %d %d\n' % (t[0] + 1, t[1] + 1, t[2] + 1))
print('FIG done')
