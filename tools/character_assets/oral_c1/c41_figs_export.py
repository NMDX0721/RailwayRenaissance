# R8-L1: Blender side of the figures + experimental asset export (patch json, OBJ of the lip region and strip).
# usage: blender -b --factory-startup -P c41_figs_export.py -- datadir segdir assetdir
import sys, os, json, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from c41_geom import *
import c1_visibility as VIS

data, seg, asset = [os.path.abspath(a) for a in sys.argv[sys.argv.index('--') + 1:][:3]]
for d in (seg, asset):
    os.makedirs(d, exist_ok=True)
sc = S.Scene(); W = Weld(sc); ev = Eval(sc, W); reg = Region(W)
z = np.load(os.path.join(data, 'l1_displacement.npz')); s = np.load(os.path.join(data, 'strip_rows.npz'))
V0, V1 = W.V0, W.V1
R0, R1 = V0 + z['d0'], V1 + z['d1']
mc = VIS.camera(sc)
ring = np.array(W.ring)
nR = len(ring)
# ---------------- section segments
for lv, (A, B, SS) in ((0, (V0, R0, s['S0'])), (100, (V1, R1, s['S1']))):
    cr = ev.level(lv)
    for xmm in (0.35, 18.0, -18.0):
        d = {k: S.plane_segments(*cr.m[k], 0, xmm * MM) for k in ('teeth_u', 'teeth_l', 'gum_u', 'gum_l')}
        d['skin_A3'] = S.plane_segments(A, W.T['skin'], 0, xmm * MM)
        d['skin_L1'] = S.plane_segments(B, W.T['skin'], 0, xmm * MM)
        d['cav_old_bag_A3'] = S.plane_segments(A, W.T['cav'], 0, xmm * MM)
        d['strip'] = S.plane_segments(SS.reshape(-1, 3), s['T'], 0, xmm * MM)
        near = ring[np.abs(A[ring][:, 0] - xmm * MM) < 1.6 * MM]
        d['ring_A3'] = A[near]
        d['ring_L1'] = B[near]
        np.savez_compressed(os.path.join(seg, f'sec_x{xmm:+.2f}_A{lv:03d}.npz'), **d)
# ---------------- clearance maps
for nm, (A, B) in (('A3', (V0, V1)), ('L1', (R0, R1))):
    m = clearance_map(ev, reg, A, B, (0, 100))
    np.savez_compressed(os.path.join(seg, f'clear_{nm}.npz'), **m)
    # displacement map for L1 plotted from the patch
# ---------------- experimental assets
moved_w = np.where((np.linalg.norm(z['d0'], axis=1) > 1e-7) | (np.linalg.norm(z['d1'], axis=1) > 1e-7))[0]
rows = []
for w in moved_w:
    rows.append(dict(weld=int(w), body_vertices=[int(v) for v in W.groups[w]], base_mm=[round(float(x / MM), 4) for x in V0[w]],
                     d_A0_mm=[round(float(x / MM), 4) for x in z['d0'][w]], d_A100_mm=[round(float(x / MM), 4) for x in z['d1'][w]]))
json.dump(dict(description='R8-L1 / 04-A L1 minimal repair patch for Suiyue_Body (Blender world axes, Z up, mm; face -Y). Apply: Basis += d_A0 and every non-Mouth_A key += d_A0 '
                           '(their deltas stay as authored); Mouth_A += d_A100 (so the Mouth_A delta becomes delta + d_A100 - d_A0). All body vertices that share a weld position get the same delta. '
                           'Topology, UV and skin weights are not touched. Experimental, not applied to any shipped asset.',
               source_fbx_sha256=C.FBX_SHA, moved_weld_vertices=int(len(moved_w)), vertices=rows), open(os.path.join(asset, 'Suiyue_Body_L1_patch.json'), 'w'))
T = reg.T
used = np.unique(T)
remap = -np.ones(len(V0), int); remap[used] = np.arange(len(used))
for nm, X in (('A3_A000', V0), ('A3_A100', V1), ('L1_A000', R0), ('L1_A100', R1)):
    with open(os.path.join(asset, f'LipRegion_{nm}.obj'), 'w') as fh:
        fh.write('# R8-L1 lip region (skin triangles within 8 mm geodesic of the lip ring), Blender world metres, experimental\n')
        for v in used:
            fh.write('v %.6f %.6f %.6f\n' % tuple(X[v]))
        for t in remap[T]:
            fh.write('f %d %d %d\n' % (t[0] + 1, t[1] + 1, t[2] + 1))
for nm, SS in (('A000', s['S0']), ('A100', s['S1'])):
    with open(os.path.join(asset, f'LipEdgeStrip_{nm}.obj'), 'w') as fh:
        fh.write('# R8-L1 minimal lip-edge lining test strip (row 0 = L1 ring), Blender world metres, experimental, 3 rows x %d columns\n' % nR)
        for v in SS.reshape(-1, 3):
            fh.write('v %.6f %.6f %.6f\n' % tuple(v))
        for t in s['T']:
            fh.write('f %d %d %d\n' % (t[0] + 1, t[1] + 1, t[2] + 1))
print('FIGX done')
