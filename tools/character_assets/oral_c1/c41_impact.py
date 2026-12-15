# R8-L1 step 3: what L1 does to the 20 Body shape keys, UV and skin weights (L1 is vertex displacement only: no topology change).
# usage: blender -b --factory-startup -P c41_impact.py -- outdir
import sys, os, json, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from c41_geom import *

out = sys.argv[sys.argv.index('--') + 1]
sc = S.Scene()
W = Weld(sc)
ev = Eval(sc, W)
reg = Region(W)
z = np.load(os.path.join(out, 'l1_displacement.npz'))
V0, V1 = W.V0, W.V1
R0, R1 = V0 + z['d0'], V1 + z['d1']
ob = sc.objs['Suiyue_Body']
me = ob.data
M = np.array(ob.matrix_world)[:3, :3]
kb = me.shape_keys.key_blocks
R = {'shape_keys': [k.name for k in kb], 'key_count_including_basis': len(kb), 'vertex_count': len(me.vertices), 'polygon_count': len(me.polygons),
     'topology_change': 'none (vertex displacement only): vertex/face counts, UV coordinates and vertex-group weights are unchanged by construction'}
basis = np.array([v.co for v in kb['Basis'].data])
moved_w = np.where((np.linalg.norm(z['d0'], axis=1) > 1e-7) | (np.linalg.norm(z['d1'], axis=1) > 1e-7))[0]
moved_body = sorted({v for w in moved_w for v in W.groups[w]})
R['moved_weld_vertices'] = int(len(moved_w))
R['moved_body_vertices_incl_uv_seam_duplicates'] = int(len(moved_body))
# ---- skin weights of the moved vertices
vgn = {g.index: g.name for g in ob.vertex_groups}
agg = {}
for v in moved_body:
    for g in me.vertices[v].groups:
        agg.setdefault(vgn[g.group], []).append(g.weight)
R['moved_vertices_skin_groups'] = {k: dict(vertices=len(w), mean_weight=round(float(np.mean(w)), 3), min_weight=round(float(np.min(w)), 3)) for k, w in sorted(agg.items(), key=lambda kv: -len(kv[1]))}
# ---- every other key moves the moved vertices how much, and does the repaired lip still clear the crowns at weight 1
per = {}
for k in kb:
    if k.name == 'Basis':
        continue
    dl = np.array([v.co for v in k.data]) - basis
    dw = (dl @ M.T)
    dwel = np.zeros((len(W.V0), 3))
    for w in range(len(W.V0)):
        dwel[w] = dw[W.groups[w][0]]
    mv = np.linalg.norm(dwel[moved_w], axis=1)
    row = dict(max_delta_on_moved_mm=round(float(mv.max() / MM), 3), moved_vertices_over_0p2mm=int((mv > 0.2 * MM).sum()))
    if k.name != 'Mouth_A':
        a3 = evaluate(ev, reg, V0 + dwel, V0 + dwel, [0], include_clear=True)['0']
        l1 = evaluate(ev, reg, R0 + dwel, R0 + dwel, [0], include_clear=True)['0']
        row['A3_at_weight1'] = {x: a3[x] for x in ('skin_x_teeth_u', 'skin_x_teeth_l', 'skin_x_gum_l', 'ring_inside_teeth', 'ring_min_teeth_clear_mm')}
        row['L1_at_weight1'] = {x: l1[x] for x in ('skin_x_teeth_u', 'skin_x_teeth_l', 'skin_x_gum_l', 'ring_inside_teeth', 'ring_min_teeth_clear_mm')}
    per[k.name] = row
    print('IMP', k.name, row, flush=True)
R['per_key'] = per
json.dump(R, open(os.path.join(out, 'l1_impact_shapekeys.json'), 'w'), indent=1)
print('IMP done', R['moved_vertices_skin_groups'])
