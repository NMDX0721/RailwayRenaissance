# R8-L1 step 1: re-audit of the lower-lip conflict (inherited from 03-A.1): classifier robustness, true crown penetration vs tissue overlap vs uncertain, local clearance map.
# usage: blender -b --factory-startup -P c41_audit.py -- outdir
import sys, os, json, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from c41_common import *
import bpy

out = sys.argv[sys.argv.index('--') + 1]
os.makedirs(out, exist_ok=True)
sc = S.Scene()
W = Weld(sc)
R = {'ring_vertices': len(W.ring), 'skin_used_vertices': int(len(W.used))}
# ---- mesh closedness (classifier prerequisite)
s0 = sc.surfaces(0)
R['mesh_reports'] = {k: mesh_report(*s0[k]) for k in ('teeth_u', 'teeth_l', 'gum_u', 'gum_l')}
R['mesh_reports']['skin_head_crop'] = mesh_report(*s0['skin'])
R['mesh_reports']['cav_original_bag'] = mesh_report(*s0['cav'])
for k, v in R['mesh_reports'].items():
    print('AUD mesh', k, v, flush=True)
# ---- conflict candidates: ring vertices and the 37-vertex repair list (re-derived with winding numbers instead of parity)
res = {}
for lv in (0, 50, 100):
    cr = Crowns(sc, lv)
    V = W.at(lv)
    ring = np.array(W.ring)
    sg = cr.signed_teeth_gum(V[ring])
    env_bv = {k: cr.bvh[k] for k in ('teeth_l', 'gum_l')}
    rows = []
    for i, v in enumerate(ring):
        p = V[v]
        votes_t = classify_ray(cr.bvh['teeth_l'], p)
        votes_g = classify_ray(cr.bvh['gum_l'], p)
        wt = winding(*cr.m['teeth_l'], [p])[0]
        wg = winding(*cr.m['gum_l'], [p])[0]
        dt, dg = sg[i]['teeth'], sg[i]['gum']
        # nearest-normal sign classifier for comparison
        sgn_n = {}
        for k in ('teeth_l', 'gum_l'):
            loc, n, _, d = cr.bvh[k].find_nearest(Vector(p))
            sgn_n[k] = (Vector(p) - loc).dot(n) < 0
        rows.append(dict(i=i, vid=int(v), x=round(float(p[0] / MM), 2), y=round(float(p[1] / MM), 2), z=round(float(p[2] / MM - C.Z0 / MM), 2),
                         teeth_signed_mm=round(dt / MM, 3), gum_signed_mm=round(dg / MM, 3), wn_teeth=round(float(wt), 3), wn_gum=round(float(wg), 3),
                         ray_votes_teeth=votes_t, ray_votes_gum=votes_g, normal_sign_inside_teeth=bool(sgn_n['teeth_l']), normal_sign_inside_gum=bool(sgn_n['gum_l'])))
    res[str(lv)] = rows
    inside_t = [r for r in rows if r['wn_teeth'] > 0.5 or r['wn_teeth'] < -0.5]
    inside_g = [r for r in rows if abs(r['wn_gum']) > 0.5]
    disagree = [r for r in rows if (abs(r['wn_teeth']) > 0.5) != (r['ray_votes_teeth'] >= 2) or (abs(r['wn_gum']) > 0.5) != (r['ray_votes_gum'] >= 2)
                or (abs(r['wn_teeth']) > 0.5) != r['normal_sign_inside_teeth'] or (abs(r['wn_gum']) > 0.5) != r['normal_sign_inside_gum']]
    frac = [r for r in rows if 0.1 < abs(r['wn_teeth']) < 0.9 or 0.1 < abs(r['wn_gum']) < 0.9]
    print('AUD ring', lv, 'inside teeth(wn)', len(inside_t), 'inside gum(wn)', len(inside_g), 'classifier disagreement', len(disagree), 'fractional wn', len(frac), flush=True)
R['ring_rows'] = res
json.dump(R, open(os.path.join(out, 'audit_ring.json'), 'w'), indent=1)
print('AUD done')
