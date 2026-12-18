# R8-C1.1 step 2: candidate evaluation (5 levels), continuous 0..100 detection (adaptive), future-pose stress / critical states.
# usage: blender -b --factory-startup -P c11_run.py -- outdir [quick]
import sys, os, json, time, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import c1_common as C, c1_scene as S, c1_proxy as P, c1_visibility as VIS, c11_lining as L, c11_cands as CD

MM = 0.001
out = sys.argv[sys.argv.index('--') + 1]
quick = 'quick' in sys.argv
os.makedirs(out, exist_ok=True)
sc = S.Scene()
env = L.Env(sc)
mc = VIS.camera(sc)
t0 = time.time()
cands = CD.make_all(sc, env)
print('RUN built', list(cands), round(time.time() - t0), flush=True)
KEYS = ('pen_ring_zone', 'pen_other', 'pen_other_a3_forced', 'pen_other_unforced', 'skin_cross_other', 'outside_skin_vertices', 'outside_skin_max_mm',
        'flipped_vs_A0', 'flipped_vs_original_bag', 'edge_ratio_max', 'edge_ratio_min', 'edges_over_2x', 'boundary_to_skin_mm')
short = lambda r: {k: r[k] for k in KEYS}

# ------------------------------------------------------------------ 1. five levels
result = {'notes': CD.NOTES, 'info': {n: {k: v for k, v in c['info'].items() if k != 'note'} for n, c in cands.items()}, 'five_levels': {}, 'anomaly_points': {}}
for n, c in cands.items():
    result['five_levels'][n] = {}
    for lv in C.LEVELS:
        r = L.evaluate(c, env, lv)
        result['five_levels'][n][str(lv)] = short(r)
        if lv in (0, 50, 100):
            result['anomaly_points'][f'{n}|{lv}'] = r['pen_points']
    print('RUN 5lv', n, {lv: (v['pen_ring_zone'], v['pen_other_unforced'], v['flipped_vs_A0'], v['edge_ratio_max']) for lv, v in result['five_levels'][n].items()}, flush=True)

# ------------------------------------------------------------------ 2. continuous 0..100: cheap metrics at every level, BVH metrics adaptively
def cheap(c, lv):
    T = c['T']
    V = c['V0'] * (1 - lv / 100.0) + c['V1'] * lv / 100.0
    a, _ = L.tri_normals(V, T)
    b, lb = L.tri_normals(c['V0'], T)
    E = np.unique(np.sort(np.vstack([T[:, [0, 1]], T[:, [1, 2]], T[:, [2, 0]]]), axis=1), axis=0)
    l0 = np.linalg.norm(c['V0'][E[:, 0]] - c['V0'][E[:, 1]], axis=1)
    l1 = np.linalg.norm(V[E[:, 0]] - V[E[:, 1]], axis=1)
    m = l0 > 0.25 * MM
    return dict(flipped_vs_A0=int(((np.einsum('ij,ij->i', a, b) < 0) & (lb > 1e-10)).sum()), edge_ratio_max=round(float((l1[m] / l0[m]).max()), 3), edges_over_2x=int((l1[m] / l0[m] > 2).sum()))


PRED = {'first_flip': lambda r, r0: r['flipped_vs_A0'] > 0,
        'first_unforced_crown_penetration_increase': lambda r, r0: r['pen_other_unforced'] > r0['pen_other_unforced'],
        'first_skin_crossing': lambda r, r0: r['skin_cross_other'] > r0['skin_cross_other'],
        'first_skin_poke_out': lambda r, r0: r['outside_skin_vertices'] > 0}
cache = {}


def full(c, n, lv):
    if (n, lv) not in cache:
        cache[(n, lv)] = L.evaluate(c, env, lv)
    return cache[(n, lv)]


sweep = {}
names = ['ORIG', 'R03A', 'A', 'B', 'C35'] if not quick else ['C35']
for n in names:
    c = cands[n]
    row = {'cheap_every_level': {lv: cheap(c, lv) for lv in range(101)}, 'adaptive': {}}
    r0 = full(c, n, 0)
    coarse = list(range(0, 101, 10))
    for pn, pf in PRED.items():
        first = None
        prev = 0
        for lv in coarse[1:]:
            if pf(full(c, n, lv), r0):
                first = lv
                break
            prev = lv
        if first is None:
            row['adaptive'][pn] = None
            continue
        lo, hi = prev, first
        while hi - lo > 1:
            mid = (lo + hi) // 2
            if pf(full(c, n, mid), r0):
                hi = mid
            else:
                lo = mid
        row['adaptive'][pn] = hi
    row['levels_evaluated_with_bvh'] = sorted(l for (nn, l) in cache if nn == n)
    row['max_over_samples'] = {k: max(full(c, n, l)[k] for l in row['levels_evaluated_with_bvh']) for k in ('pen_ring_zone', 'pen_other_unforced', 'skin_cross_other', 'outside_skin_vertices', 'flipped_vs_A0', 'edge_ratio_max', 'edges_over_2x')}
    sweep[n] = row
    print('RUN sweep', n, row['adaptive'], row['max_over_samples'], flush=True)
result['sweep'] = sweep
json.dump(result, open(os.path.join(out, 'candidates_eval.json'), 'w'))

# ------------------------------------------------------------------ 3. stress / critical states (temporary, in memory)
b = sc.body


def width_field(V, k):
    wx = 1 - P.smooth01((np.abs(V[:, 0]) - 24 * MM) / (16 * MM))
    wz = 1 - P.smooth01((np.abs(V[:, 2] - mc[2]) - 12 * MM) / (13 * MM))
    wy = 1 - P.smooth01((V[:, 1] + 0.055) / 0.02)
    o = V.copy()
    o[:, 0] *= 1 + (k - 1) * wx * wz * wy
    return o


pe_cache = {}


def posed_e(k, j):
    if (k, j) not in pe_cache:
        e = dict(env.get(100 * j))
        V, T = e['surf']['skin']
        e['skin'] = C.bvh(width_field(V, k), T)
        pe_cache[(k, j)] = e
    return pe_cache[(k, j)]


def static_eval(c, k, j, level=None):
    lv = 100 * j if level is None else level
    V = width_field(c['V0'] * (1 - j) + c['V1'] * j, k)
    return L.evaluate(c, env, lv, V_override=V, e_override=posed_e(k, j), ref0=width_field(c['V0'], k))


def bad(r, r0):
    return (r['pen_other_unforced'] > r0['pen_other_unforced'] or r['flipped_vs_A0'] > r0['flipped_vs_A0'] or r['outside_skin_vertices'] > 0
            or r['skin_cross_other'] > r0['skin_cross_other'])


def why(r, r0):
    w = []
    if r['pen_other_unforced'] > r0['pen_other_unforced']:
        w.append('crown_penetration')
    if r['flipped_vs_A0'] > r0['flipped_vs_A0']:
        w.append('flipped_triangles')
    if r['outside_skin_vertices'] > 0:
        w.append('skin_poke_out')
    if r['skin_cross_other'] > r0['skin_cross_other']:
        w.append('skin_crossing')
    return w


def critical(c, axis, direction, lo_bound, hi_bound):
    ref = static_eval(c, 1.0, 1.0)
    f = lambda x: static_eval(c, x, 1.0) if axis == 'k' else static_eval(c, 1.0, x)
    step = 0.05
    last_ok, x = 1.0, 1.0
    while True:
        x = round(x + direction * step, 4)
        if (direction < 0 and x < lo_bound - 1e-9) or (direction > 0 and x > hi_bound + 1e-9):
            return dict(critical=None, searched=[lo_bound, hi_bound], note='no anomaly in the searched range')
        r = f(x)
        if bad(r, ref):
            lo, hi = last_ok, x
            for _ in range(5):
                mid = (lo + hi) / 2
                if bad(f(mid), ref):
                    hi = mid
                else:
                    lo = mid
            r_hi = f(hi)
            return dict(critical=round(hi, 4), last_supported=round(lo, 4), reasons=why(r_hi, ref), at_critical=short(r_hi))
        last_ok = x


stress = {'method': 'static: the existing A0/A100 lining shape key is evaluated under a temporary lateral width scale k of skin and lining (teeth/gum not widened) and a Mouth_A extrapolation j; '
                    'critical = first state with a new crown penetration, flip, skin crossing or poke-out compared with the unstressed (k=1, j=1) state',
          'axes': {'k': 'mouth width scale around the lips (test setting, not a verified mouth shape)', 'j': 'Mouth_A extrapolation (j=1 is A100)'},
          'current_Mouth_A_range': {'A': [0, 100], 'tested_every_level': True}, 'static': {}, 're_solved': {}}
for n in (['A', 'B', 'C35'] if not quick else ['C35']):
    c = cands[n]
    stress['static'][n] = {'k_down': critical(c, 'k', -1, 0.6, 1.4), 'k_up': critical(c, 'k', +1, 0.6, 1.4),
                           'j_down': critical(c, 'j', -1, 0.5, 1.3), 'j_up': critical(c, 'j', +1, 0.5, 1.3)}
    print('RUN stress', n, json.dumps({k: (v.get('critical'), v.get('reasons')) for k, v in stress['static'][n].items()}), flush=True)


class PosedEnv(L.Env):
    def __init__(self, k, j):
        super().__init__(sc)
        self.k, self.j = k, j

    def get(self, level):
        if level == 100:
            return posed_e(self.k, self.j)
        e = dict(env.get(0))
        V, T = e['surf']['skin']
        e['skin'] = C.bvh(width_field(V, self.k), T)
        return e


def resolve(k, j):
    bag = L.Bag(sc)
    bag.V0 = width_field(bag.V0, k)
    bag.V1 = width_field(bag.V0 * 0 + (L.Bag(sc).V0 * (1 - j) + L.Bag(sc).V1 * j), k)
    pe = PosedEnv(k, j)
    E0, E1, st = L.inflate_C(bag, pe, bag.V0, bag.V1, seam_ramp=0.35)
    c = dict(V0=E0, V1=E1, T=bag.T, junction=bag.B, bag=bag, info=st)
    r = {lv: short(L.evaluate(c, pe, lv)) for lv in (0, 100)}
    return r


if not quick:
    for k, j in ((0.8, 1.0), (0.85, 1.0), (0.9, 1.0), (0.95, 1.0), (1.2, 1.0), (1.0, 0.6), (1.0, 0.75), (1.0, 0.9), (1.0, 1.1), (1.0, 1.2), (0.8, 0.75), (1.2, 1.1)):
        stress['re_solved'][f'C35_k{k}_j{j}'] = resolve(k, j)
        print('RUN resolve', k, j, {lv: (v['pen_other_unforced'], v['flipped_vs_original_bag'], v['edge_ratio_max']) for lv, v in stress['re_solved'][f'C35_k{k}_j{j}'].items()}, flush=True)
json.dump(stress, open(os.path.join(out, 'stress_critical.json'), 'w'), indent=1)
print('RUN done', round(time.time() - t0))
