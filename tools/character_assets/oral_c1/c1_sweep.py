# A = 0..100 step 1 geometric sampling + non-destructive future-pose stress test. Statistics and anomaly evidence only.
# usage: blender -b --factory-startup -P c1_sweep.py -- outdir
import sys, os, json, math, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import c1_common as C, c1_scene as S, c1_proxy as P, c1_visibility as VIS
from mathutils import Vector

MM = 0.001
STATES = ['Baseline', 'Vestibule', 'Full']
INTERIOR = {'Baseline': ['cav', 'tongue'], 'Vestibule': ['p_vest', 'tongue'], 'Full': ['p_vest', 'p_palate', 'p_soft', 'p_tongue', 'p_floor', 'p_oroph']}
DESIGN_LAPS = {frozenset(x) for x in [('p_vest', 'p_palate'), ('p_vest', 'p_soft'), ('p_vest', 'p_floor'), ('p_vest', 'p_oroph'), ('p_palate', 'p_soft'),
                                      ('p_soft', 'p_oroph'), ('p_floor', 'p_oroph'), ('p_floor', 'p_tongue')]}
out = sys.argv[sys.argv.index('--') + 1]
os.makedirs(out, exist_ok=True)
sc = S.Scene()
parts = P.build(sc)
mc = VIS.camera(sc)
vis_gum = {j: P.gum_zones(sc, j) for j in ('Upper', 'Lower')}

# reference junction ring (positions at A=0 / A=100) of the original bag and of the lining proxy
cav0, cav1, cavT, _, _ = P.original_part(sc, 'cav')
J0, J1 = parts['p_vest']['junction_ref']


def near_junction(points, level, r=2.5 * MM):
    J = J0 + (J1 - J0) * level / 100
    return np.array([np.min(((J - p) ** 2).sum(1)) < r * r for p in points], bool) if len(points) else np.zeros(0, bool)


def forbidden(surf):
    F = {'teeth_u': surf['teeth_u'], 'teeth_l': surf['teeth_l']}
    for j, k in (('Upper', 'gum_u'), ('Lower', 'gum_l')):
        V, T = surf[k]
        F[k + '_visible'] = (V, T[vis_gum[j][T].all(1)])
        F[k + '_base'] = (V, T[~vis_gum[j][T].all(1)])
    return F


def tri_normals(V, T):
    P3 = V[T]
    n = np.cross(P3[:, 1] - P3[:, 0], P3[:, 2] - P3[:, 0])
    return n, np.linalg.norm(n, axis=1)


def edges_of(T):
    return np.unique(np.sort(np.vstack([T[:, [0, 1]], T[:, [1, 2]], T[:, [2, 0]]]), axis=1), axis=0)


def outer_limits(surf):
    return C.bvh(*surf['skin'])


def poke_out(bv, V):
    """vertices that lie outside the outer skin: sideways (|x|) or in front of the face"""
    n, worst, where = 0, 0.0, None
    for p in V:
        s = 1.0 if p[0] >= 0 else -1.0
        h = bv.ray_cast(Vector((s * 0.15, p[1], p[2])), Vector((-s, 0, 0)), 0.3)
        d = 0.0
        if h[0] is not None:
            d = abs(p[0]) - abs(h[0].x)
        if d > 0.05 * MM:
            n += 1
            if d > worst:
                worst, where = d, p
    return n, round(worst / MM, 3), None if where is None else (where / MM).round(2).tolist()


def check(surf, ref, state, level):
    R = {}
    F = forbidden(surf)
    Fb = {k: C.bvh(*v) for k, v in F.items()}
    skin_bv = outer_limits(surf)
    names = [n for n in INTERIOR[state] if n in surf]
    own = {n: C.bvh(*surf[n]) for n in names}
    evidence = []
    for n in names:
        V, T = surf[n]
        cen = V[T].mean(1)
        r = {}
        Vc = V[np.unique(T)]
        # 1 illegal penetration of crowns / visible gingiva
        hit, base = {}, 0
        for k, bb in Fb.items():
            tris = sorted({i for i, _ in own[n].overlap(bb)})
            if k.endswith('_base'):
                base += len(tris)
            elif tris:
                forced = near_junction(cen[tris], level) if n in ('p_vest', 'cav') else np.zeros(len(tris), bool)
                hit[k] = dict(junction_forced=int(forced.sum()), other=int((~forced).sum()))
                evidence += [(n, k, (cen[i] / MM).round(2).tolist()) for i, f in zip(tris, forced) if not f]
        r['penetration'] = hit
        r['design_lap_gum_base_tris'] = base
        # 2 poke through the outer skin
        r['outside_skin_vertices'], r['outside_skin_max_mm'], where = poke_out(skin_bv, Vc)
        if where:
            evidence.append((n, 'outer_skin', where))
        # crossings with skin away from the lip junction
        tris = sorted({i for i, _ in own[n].overlap(skin_bv)})
        far = ~near_junction(cen[tris], level) if tris else np.zeros(0, bool)
        r['skin_crossing_tris_away_from_junction'] = int(far.sum())
        # 3 flips and 4 stretch against A=0
        V0 = ref[n][0]
        a, la = tri_normals(V, T)
        b, lb = tri_normals(V0, T)
        ok = (lb > 1e-10)
        r['flipped_tris'] = int(((np.einsum('ij,ij->i', a, b) < 0) & ok).sum())
        E = edges_of(T)
        l0 = np.linalg.norm(V0[E[:, 0]] - V0[E[:, 1]], axis=1)
        l1 = np.linalg.norm(V[E[:, 0]] - V[E[:, 1]], axis=1)
        m = l0 > 0.25 * MM
        q = l1[m] / l0[m]
        r['edge_ratio_max'] = round(float(q.max()), 3)
        r['edge_ratio_min'] = round(float(q.min()), 3)
        r['edges_over_2x'] = int((q > 2).sum())
        r['edges_under_0p4x'] = int((q < 0.4).sum())
        R[n] = r
    # penetrations between interior parts
    inter = {}
    for i, a_ in enumerate(names):
        for b_ in names[i + 1:]:
            n = len(own[a_].overlap(own[b_]))
            if n:
                inter[f'{a_}|{b_}'] = dict(tri_pairs=n, kind='design_lap' if frozenset((a_, b_)) in DESIGN_LAPS else ('baseline_overlap' if state == 'Baseline' or 'tongue' in (a_, b_) else 'illegal'))
    R['between_parts'] = inter
    # 5 interface separation
    sep = {}
    t = level / 100
    if state != 'Baseline':
        V = surf['p_vest'][0]
        sep['lining_to_lip_junction_mm'] = round(float(np.linalg.norm(V[parts['p_vest']['junction']] - (J0 + (J1 - J0) * t), axis=1).max() / MM), 4)
    if state == 'Full':
        for n, gum in (('p_palate', 'gum_u'), ('p_floor', 'gum_l')):
            V = surf[n][0]
            nv = 17
            nu = 13 if n == 'p_palate' else 11
            side = [i * nv for i in range(nu)] + [i * nv + nv - 1 for i in range(nu)]
            gb = C.bvh(*surf[gum])
            sep[f'{n}_seam_to_{gum}_mm'] = round(float(max(gb.find_nearest(Vector(V[i]))[3] for i in side) / MM), 3)
        V = surf['p_oroph'][0]
        NP = parts['p_oroph']['port_ring']
        sep['port_collar_to_lining_mm'] = round(float(max(own['p_vest'].find_nearest(Vector(p))[3] for p in V[2 * NP:]) / MM), 3)
        sep['soft_to_hard_palate_mm'] = round(float(np.linalg.norm(surf['p_soft'][0][:17] - surf['p_palate'][0][-17:], axis=1).max() / MM), 4)
    R['separation'] = sep
    return R, evidence


def leaks(surf):
    res = {}
    for vn, yaw in (('front', 0), ('q45', 45), ('q-45', -45)):
        img, _ = VIS.render_ids(sc, surf, mc, yaw, 240, 135)
        res[vn] = [int((img == 2).sum()), int((img == 7).sum()), int(VIS.enclosed_holes(img).sum())]
    return res


def summarize(rows):
    """per part maxima over all samples, plus the first level at which each anomaly appears"""
    S_ = {}
    for lv, r in rows:
        for n, v in r.items():
            if n in ('between_parts', 'separation', 'leak'):
                continue
            s = S_.setdefault(n, {})
            def up(key, val, mode=max):
                if key not in s or mode(val, s[key][0]) != s[key][0]:
                    s[key] = (val, lv)
            up('penetration_other', sum(x['other'] for x in v['penetration'].values()))
            up('penetration_junction_forced', sum(x['junction_forced'] for x in v['penetration'].values()))
            for k in ('outside_skin_vertices', 'outside_skin_max_mm', 'skin_crossing_tris_away_from_junction', 'flipped_tris', 'edge_ratio_max', 'edges_over_2x', 'edges_under_0p4x'):
                up(k, v[k])
            up('edge_ratio_min', v['edge_ratio_min'], min)
    inter, sep, lk = {}, {}, {}
    for lv, r in rows:
        for k, v in r['between_parts'].items():
            if k not in inter or v['tri_pairs'] > inter[k]['max_tri_pairs']:
                inter[k] = dict(max_tri_pairs=v['tri_pairs'], at=lv, kind=v['kind'])
        for k, v in r['separation'].items():
            if k not in sep or v > sep[k][0]:
                sep[k] = (v, lv)
        for k, v in r.get('leak', {}).items():
            tot = sum(v)
            if k not in lk or tot > lk[k][0]:
                lk[k] = (tot, lv, v)
    return dict(parts=S_, between_parts=inter, separation_max_mm_and_level=sep, leak_max_px_level_detail=lk)


# ------------------------------------------------------------------ 0..100
result = {'levels': '0..100 step 1', 'states': {}}
for st in STATES:
    ref = P.state_surfaces(sc, 0, st)
    rows, ev = [], {}
    for lv in range(101):
        surf = P.state_surfaces(sc, lv, st)
        r, e = check(surf, ref, st, lv)
        r['leak'] = leaks(surf)
        rows.append((lv, r))
        if lv % 25 == 0 and e:
            ev[lv] = e[:600]
    result['states'][st] = dict(summary=summarize(rows), per_level={lv: r for lv, r in rows})
    json.dump(ev, open(os.path.join(out, f'evidence_{st}.json'), 'w'))
    print('SWEEP', st, 'done', flush=True)
json.dump(result, open(os.path.join(out, 'sweep_0_100.json'), 'w'), indent=0)
for st in STATES:
    s = result['states'][st]['summary']
    print('SUM', st)
    for n, v in s['parts'].items():
        print('SUM   ', n, {k: x for k, x in v.items() if x[0] not in (0, 0.0)})
    print('SUM    between', {k: (v['max_tri_pairs'], v['kind']) for k, v in s['between_parts'].items()})
    print('SUM    separation', s['separation_max_mm_and_level'])
    print('SUM    leak', s['leak_max_px_level_detail'])

# ------------------------------------------------------------------ future pose stress test (temporary, in memory only)
b = sc.body
hf = sc.head
region = np.unique(np.concatenate([b.faces[i] for i in hf]))
near = region[(np.abs(b.base[region, 0]) < 0.04) & (np.abs(b.base[region, 2] - mc[2]) < 0.025) & (b.base[region, 1] < -0.04)]
isnear = np.zeros(len(b.base), bool)
isnear[near] = True
E = set()
for i in hf:
    f = b.faces[i]
    for u, v in zip(f, f[1:] + f[:1]):
        if isnear[u] and isnear[v]:
            E.add((min(u, v), max(u, v)))
E = np.array(sorted(E))
l0 = np.linalg.norm(b.base[E[:, 0]] - b.base[E[:, 1]], axis=1)
E, l0 = E[l0 > 0.3 * MM], l0[l0 > 0.3 * MM]


def width_field(V, k):
    wx = 1 - P.smooth01((np.abs(V[:, 0]) - 24 * MM) / (16 * MM))
    wz = 1 - P.smooth01((np.abs(V[:, 2] - mc[2]) - 12 * MM) / (13 * MM))
    wy = 1 - P.smooth01((V[:, 1] + 0.055) / 0.02)
    out_ = V.copy()
    out_[:, 0] *= 1 + (k - 1) * wx * wz * wy
    return out_


def body_stretch(k, j):
    V = width_field(b.base + b.a * j, k)
    return float((np.linalg.norm(V[E[:, 0]] - V[E[:, 1]], axis=1) / l0).max())


s100 = body_stretch(1.0, 1.0)
LIMIT = 1.10


def limit(fn, start, step, bound):
    v = start
    while abs(v + step - start) <= bound + 1e-9 and fn(v + step) <= s100 * LIMIT:
        v += step
    return round(v, 3)


kmin = limit(lambda k: body_stretch(k, 1.0), 1.0, -0.01, 0.20)
kmax = limit(lambda k: body_stretch(k, 1.0), 1.0, 0.01, 0.20)
jmax = limit(lambda j: body_stretch(1.0, j), 1.0, 0.01, 0.30)
jmin = 0.75
print('STRESS body perioral max edge stretch at A100', round(s100, 3), 'width range', kmin, kmax, 'jaw range', jmin, jmax)


def posed(state, k, j):
    t_levels = P.state_surfaces(sc, 100 * j, state)           # linear extrapolation of Mouth_A
    out_ = {}
    for n, (V, T) in t_levels.items():
        if n in ('skin', 'cav', 'p_vest'):
            V = width_field(V, k)
        out_[n] = (V, T)
    return out_


stress = {'method': 'temporary in-memory deformation: lateral scale k of lips / skin / lining around the mouth, Mouth_A extrapolated by j; teeth, gums and internal organs are not widened',
          'body_stretch_at_A100': round(s100, 3), 'allowed_factor': LIMIT, 'width_k': [kmin, 1.0, kmax], 'jaw_j': [jmin, 1.0, jmax], 'cases': {}}
for st in ('Baseline', 'Vestibule', 'Full'):
    ref = P.state_surfaces(sc, 0, st)
    for k in (kmin, 1.0, kmax):
        for j in (jmin, 1.0, jmax):
            surf = posed(st, k, j)
            r, _ = check(surf, ref, st, 100 * j)
            if k != 1.0 and st != 'Baseline':                  # the junction itself is widened: separation must be measured against the widened ring
                V = surf['p_vest'][0]
                ring = width_field(J0 + (J1 - J0) * j, k)
                r['separation']['lining_to_lip_junction_mm'] = round(float(np.linalg.norm(V[parts['p_vest']['junction']] - ring, axis=1).max() / MM), 4)
            r['leak'] = leaks(surf)
            stress['cases'][f'{st}_k{k}_j{j}'] = r
            summ = summarize([(100 * j, r)])
            print('STRESS', st, k, j, 'pen_other', {n: v['penetration_other'][0] for n, v in summ['parts'].items() if v['penetration_other'][0]},
                  'out', {n: v['outside_skin_max_mm'][0] for n, v in summ['parts'].items() if v['outside_skin_vertices'][0]},
                  'flip', {n: v['flipped_tris'][0] for n, v in summ['parts'].items() if v['flipped_tris'][0]},
                  'illegal_pairs', {n: v['max_tri_pairs'] for n, v in summ['between_parts'].items() if v['kind'] == 'illegal'},
                  'leak', {n: v[0] for n, v in summ['leak_max_px_level_detail'].items() if v[0]})
json.dump(stress, open(os.path.join(out, 'stress_future_poses.json'), 'w'), indent=0)
print('SWEEP all done')
