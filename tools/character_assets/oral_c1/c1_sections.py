# True-geometry section drawings (surface ∩ plane only; no caps, no fills) + spatial measurements.
# usage: blender -b --factory-startup -P c1_sections.py -- outdir [states...]   (writes .npz segments, plotted by c1_plot.py)
import sys, os, json, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import c1_common as C
import c1_scene as S
from mathutils import Vector

out = sys.argv[sys.argv.index('--') + 1]
os.makedirs(out, exist_ok=True)
sc = S.Scene()

# ---------------- plane positions from the actual tooth centroids
tu = {t['fdi']: t for t in sc.teeth['Suiyue_Teeth_Upper']}
y_of = lambda a, b: float((tu[a]['c'][1] + tu[b]['c'][1]) / 2)
PLANES = {
    'sagittal_mid': (0, 0.00035),
    'coronal_front': (1, y_of(11, 21)),
    'coronal_canine_premolar': (1, (y_of(13, 23) + y_of(14, 24)) / 2),
    'coronal_first_molar': (1, y_of(16, 26)),
    'transverse_upper_crowns': (2, C.Z0 + 0.0020),
    'transverse_lower_crowns': (2, C.Z0 - 0.0030),
}


def export_segments(state):
    for lv in C.LEVELS:
        import c1_proxy
        surf = c1_proxy.state_surfaces(sc, lv, state)
        for name, (ax, val) in PLANES.items():
            d = {k: S.plane_segments(V, T, ax, val) for k, (V, T) in surf.items()}
            np.savez_compressed(os.path.join(out, f'{state}_{name}_A{lv:03d}.npz'), **d)


states = sys.argv[sys.argv.index('--') + 2:] or ['Baseline']
for st in states:
    export_segments(st)
json.dump({k: {'axis': 'xyz'[a], 'value_mm': round(v * 1000, 3)} for k, (a, v) in PLANES.items()},
          open(os.path.join(out, 'planes.json'), 'w'), indent=1)
print('SEC done', states)

if 'Baseline' not in states:
    raise SystemExit

# ---------------- measurements (baseline only)
M = {'units': 'mm', 'z_ref_occlusal_mm': C.Z0 * 1000, 'levels': {}}


def vol_capped(V, T):
    """signed volume with boundary loops fan-capped (diagnostic cap, estimate only)"""
    W, ids = {}, {}
    for t in T:
        for v in t:
            ids[v] = W.setdefault(tuple(np.round(V[v] * 1e6).astype(int)), len(W))
    P = np.zeros((len(W), 3))
    for v, i in ids.items():
        P[i] = V[v]
    F = [tuple(ids[v] for v in t) for t in T]
    F = list({tuple(sorted(f)): f for f in F}.values())
    de = {}
    for f in F:
        for a, b in zip(f, f[1:] + f[:1]):
            de[(a, b)] = de.get((a, b), 0) + 1
    bnd = [(a, b) for (a, b) in de if (b, a) not in de]
    vol = sum(np.dot(P[a], np.cross(P[b], P[c])) for a, b, c in F)
    if bnd:
        c0 = P[[a for a, b in bnd]].mean(0)
        vol += sum(np.dot(P[b], np.cross(P[a], c0)) for a, b in bnd)
    return abs(vol) / 6 * 1e9, len(bnd)


def buccal_clearance(surf, jaw):
    """per tooth: sample the outward-facing crown vertices, ray outward (away from the arch centre, horizontal) to the body surface"""
    Vb = surf['skin'][0]
    Tb = np.vstack([surf['skin'][1], surf['cav'][1]])
    bv = C.bvh(Vb, Tb)
    n = 'Suiyue_Teeth_Upper' if jaw == 'U' else 'Suiyue_Teeth_Lower'
    V = surf['teeth_u' if jaw == 'U' else 'teeth_l'][0]
    centre = np.array([0.0, tu[16]['c'][1] + 0.004, 0.0])
    res = {}
    for t in sc.teeth[n]:
        P = V[t['verts']]
        c = P.mean(0)
        d = np.array([c[0] - centre[0], c[1] - centre[1], 0.0])
        d /= np.linalg.norm(d)
        proj = (P - c) @ d
        outer = P[proj > np.percentile(proj, 85)]
        dist, miss, outside = [], 0, 0
        for p in outer:
            h = bv.ray_cast(Vector(p), Vector(d), 0.08)
            hin = bv.ray_cast(Vector(p), Vector(-d), 0.004)
            if h[0] is None:
                miss += 1
                continue
            dist.append(h[3] * 1000)
            if hin[0] is not None and hin[3] < 0.0015:
                outside += 1                      # a body surface lies just inside the sample: tooth pokes through / past it
        res[t['fdi']] = dict(min=round(min(dist), 2) if dist else None, median=round(float(np.median(dist)), 2) if dist else None,
                             rays=len(outer), no_surface=miss, body_surface_within_1p5mm_inward=outside)
    return res


for lv in C.LEVELS:
    surf = sc.surfaces(lv)
    L = {}
    L['tooth_to_lip_cheek_upper'] = buccal_clearance(surf, 'U')
    L['tooth_to_lip_cheek_lower'] = buccal_clearance(surf, 'L')
    V, T = surf['cav']
    P = V[np.unique(T)]
    L['cavity_bbox'] = [np.round(P.min(0) * 1000, 2).tolist(), np.round(P.max(0) * 1000, 2).tolist()]
    L['cavity_volume_ml_est'], L['cavity_open_edges'] = vol_capped(V, T)
    L['cavity_volume_ml_est'] = round(L['cavity_volume_ml_est'] / 1000, 3)
    tv, _ = vol_capped(*surf['tongue'])
    L['tongue_volume_ml'] = round(tv / 1000, 3)
    # intersections of frozen oral meshes with body surfaces (pre-existing baseline defects)
    I = {}
    for bk in ('skin', 'cav', 'tongue'):
        bb = C.bvh(*surf[bk])
        for ok in ('teeth_u', 'teeth_l', 'gum_u', 'gum_l'):
            I[f'{ok}x{bk}'] = len(bb.overlap(C.bvh(*surf[ok])))
    L['baseline_triangle_intersections'] = I
    # posterior space: rays from the back wall of the cavity
    bv = C.bvh(*surf['cav'])
    ys = {}
    for dz in (-6, -2, 2, 6):
        h = bv.ray_cast(Vector((0.0004, -0.055, C.Z0 + dz / 1000)), Vector((0, 1, 0)), 0.1)
        ys[dz] = round(h[0].y * 1000, 2) if h[0] is not None else None
    L['cavity_back_wall_y_by_dz'] = ys
    M['levels'][lv] = L
json.dump(M, open(os.path.join(out, 'space_measurements.json'), 'w'), indent=1)
for lv in (0, 100):
    L = M['levels'][lv]
    print('MEAS A', lv, 'cav', L['cavity_bbox'], 'vol', L['cavity_volume_ml_est'], 'tongue', L['tongue_volume_ml'], 'back', L['cavity_back_wall_y_by_dz'])
    print('MEAS   intersections', {k: v for k, v in L['baseline_triangle_intersections'].items() if v})
    print('MEAS   upper clearance', {k: (v['min'], v['median'], v['no_surface'], v['body_surface_within_1p5mm_inward']) for k, v in L['tooth_to_lip_cheek_upper'].items() if k < 20})
    print('MEAS   lower clearance', {k: (v['min'], v['median'], v['no_surface'], v['body_surface_within_1p5mm_inward']) for k, v in L['tooth_to_lip_cheek_lower'].items() if k >= 40})
