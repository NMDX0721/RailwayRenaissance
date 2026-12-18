# R8-C1.1 step 1b: where the frozen A3 geometry itself is in conflict (read only): lip skin x lower crowns / gum, crown embedding depth, ring deficit spec.
# usage: blender -b --factory-startup -P c11_a3zone.py -- outdir
import sys, os, json, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import c1_common as C, c1_scene as S, c1_proxy as P, c11_lining as L
from mathutils import Vector

MM = 0.001
out = sys.argv[sys.argv.index('--') + 1]
os.makedirs(out, exist_ok=True)
sc = S.Scene()
env = L.Env(sc)
res = {'method': 'A3 skin triangles of the head overlapped with the lower crowns / visible lower gum; crown and gum vertices that lie inside the A3 skin volume and their depth below the skin surface', 'levels': {}}
pts = {}
for lv in (0, 25, 50, 75, 100):
    e = env.get(lv)
    s = e['surf']
    skin_bv = e['skin']
    r = {}
    for k in ('teeth_l', 'gum_l', 'teeth_u', 'gum_u'):
        tris = sorted({i for i, _ in skin_bv.overlap(C.bvh(*s[k]))})
        cen = s['skin'][0][s['skin'][1][tris]].mean(1) / MM if tris else np.zeros((0, 3))
        r[f'skin_tris_x_{k}'] = len(tris)
        if len(tris):
            r[f'skin_x_{k}_bbox_mm'] = [np.round(cen.min(0) - [0, 0, C.Z0 / MM], 1).tolist(), np.round(cen.max(0) - [0, 0, C.Z0 / MM], 1).tolist()]
            pts[f'{lv}|skin_x_{k}'] = np.round(cen, 2).tolist()
    # crown vertices embedded in the lip volume
    emb = {}
    for k in ('teeth_l', 'gum_l'):
        V, T = s[k]
        used = np.unique(T)
        depth = []
        where = []
        for v in used:
            p = V[v]
            if L.inside_skin(skin_bv, p):
                depth.append(skin_bv.find_nearest(Vector(p))[3] / MM)
                where.append(p / MM)
        emb[k] = dict(vertices_inside_skin_volume=len(depth), max_depth_below_skin_surface_mm=round(float(max(depth)), 2) if depth else 0.0,
                      bbox_mm=[np.round(np.min(where, 0) - [0, 0, C.Z0 / MM], 1).tolist(), np.round(np.max(where, 0) - [0, 0, C.Z0 / MM], 1).tolist()] if where else None)
        if where:
            pts[f'{lv}|embedded_{k}'] = np.round(where, 2).tolist()
    r['crown_vertices_embedded_in_A3_skin_volume'] = emb
    res['levels'][str(lv)] = r
    print('A3Z', lv, json.dumps({k: v for k, v in r.items() if k.startswith('skin_tris')}), json.dumps({k: (v['vertices_inside_skin_volume'], v['max_depth_below_skin_surface_mm']) for k, v in emb.items()}), flush=True)
# ring deficit spec (hypothetical local repair, in memory only)
bag = L.Bag(sc)
V0, V1, spec = L.repair_ring(bag, env)
res['hypothetical_ring_repair_spec'] = spec
print('A3Z spec', json.dumps(spec))
json.dump(res, open(os.path.join(out, 'a3_conflict_zone.json'), 'w'), indent=1)
json.dump(pts, open(os.path.join(out, 'a3_conflict_points.json'), 'w'))
