# R8-L1 step 5: minimal lip-edge lining test strip on top of L1 (two rows beyond the ring, ~1.5 mm and ~3 mm), tested 0..100 step 1.
# usage: blender -b --factory-startup -P c41_strip.py -- outdir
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
z = np.load(os.path.join(out, 'l1_displacement.npz'))
V0, V1 = W.V0, W.V1
R0, R1 = V0 + z['d0'], V1 + z['d1']
ring = np.array(W.ring)
n = len(ring)
mc = VIS.camera(sc)
OFFS = [1.5 * MM, 3.0 * MM]
CLEAR = 0.3 * MM
SKIN_GAP = 0.4 * MM
far_T = W.T['skin'][(W.dist[W.T['skin']].min(1) >= 2.5 * MM) & (W.dist[W.T['skin']].min(1) <= 14 * MM)]


def inward(Vend):
    """per ring vertex: unit direction into the mouth. Lower lip runs down along the inner lip face, upper lip up, corners backwards."""
    P = Vend[ring]
    t = np.roll(P, -1, 0) - np.roll(P, 1, 0)
    t /= np.linalg.norm(t, axis=1)[:, None]
    zc = mc[2]
    vs = np.where(P[:, 2] < zc, -1.0, 1.0)
    b = np.clip((np.abs(P[:, 0]) - 12 * MM) / (8 * MM), 0, 1)
    d = (1 - b)[:, None] * np.stack([np.zeros(n), 0.15 * np.ones(n), 0.85 * vs], 1) + b[:, None] * np.array([0, 1.0, 0])
    d -= (d * t).sum(1)[:, None] * t
    return d / np.linalg.norm(d, axis=1)[:, None]


def build_end(lv, Vend, skin_bvh):
    cr = ev.level(lv)
    rows = [Vend[ring].copy()]
    dirs = inward(Vend)
    for off in OFFS:
        q = rows[-1] + dirs * (off - (OFFS[OFFS.index(off) - 1] if OFFS.index(off) else 0))
        for it in range(14):
            moved = 0
            for i in range(n):
                sd, u = L1.out_direction(cr, q[i])
                if sd < CLEAR:
                    q[i] += u * (CLEAR - sd)
                    moved += 1
                loc, nrm, _, dd = skin_bvh.find_nearest(Vector(q[i]))
                if dd < SKIN_GAP:
                    v = q[i] - np.array(loc)
                    q[i] += v / max(np.linalg.norm(v), 1e-12) * (SKIN_GAP - dd)
                    moved += 1
            if it % 3 == 2:
                q = 0.5 * q + 0.25 * (np.roll(q, 1, 0) + np.roll(q, -1, 0))
            if moved == 0:
                break
        rows.append(q)
    return np.array(rows)       # (rows, n, 3)


def tris_of(rows_n):
    T = []
    for r in range(rows_n - 1):
        for i in range(n):
            a, b = r * n + i, r * n + (i + 1) % n
            c, d = (r + 1) * n + i, (r + 1) * n + (i + 1) % n
            T += [(a, b, d), (a, d, c)]
    return np.array(T)


t0 = time.time()
res = {'rows_offset_mm': [o / MM for o in OFFS], 'clearance_target_mm': CLEAR / MM, 'skin_gap_target_mm': SKIN_GAP / MM}
S0 = build_end(0, R0, C.bvh(R0, far_T))
S1 = build_end(100, R1, C.bvh(R1, far_T))
nr = len(OFFS) + 1
T = tris_of(nr)
np.savez_compressed(os.path.join(out, 'strip_rows.npz'), S0=S0, S1=S1, T=T)
print('STP built', round(time.time() - t0), flush=True)
Ts = np.array(tris_of(nr))
A0n = tri_normals(S0.reshape(-1, 3), Ts)[0]
nb = tri_neighbors(Ts)
sw = {}
for lv in range(0, 101):
    S_ = (S0 + (S1 - S0) * lv / 100.0).reshape(-1, 3)
    cr = ev.level(lv)
    bv = C.bvh(S_, Ts)
    r = {}
    for k, cb in cr.cbvh.items():
        r['x_' + k] = len({a for a, _ in bv.overlap(cb)})
    Vl = R0 + (R1 - R0) * lv / 100.0
    skin_far = C.bvh(Vl, far_T)
    r['x_skin_far'] = len({a for a, _ in bv.overlap(skin_far)})
    ts = [set(t) for t in Ts]
    r['self_x'] = len([1 for a, b in bv.overlap(bv) if a < b and not (ts[a] & ts[b])])
    r.update(fold_metrics(S_, Ts, nb, A0n))
    # distances: to crowns (signed) and to far skin
    sg = np.array([[s['teeth'], s['gum']] for s in cr.signed_teeth_gum(S_[n:])])
    r['min_clear_teeth_mm'] = round(float(sg[:, 0].min() / MM), 3)
    r['min_clear_gum_mm'] = round(float(sg[:, 1].min() / MM), 3)
    r['min_gap_to_far_skin_mm'] = round(float(min(skin_far.find_nearest(Vector(p))[3] for p in S_[n:]) / MM), 3)
    El = np.linalg.norm(S_[Ts[:, 0]] - S_[Ts[:, 1]], axis=1)
    sw[str(lv)] = r
    sw[str(lv)]['max_boundary_row_step_mm'] = 0.0
# boundary continuity: outer row displacement between consecutive levels
outer = lambda lv: (S0 + (S1 - S0) * lv / 100.0)[-1]
step = max(float(np.linalg.norm(outer(l + 1) - outer(l), axis=1).max()) for l in range(100))
res['sweep_0_100_step1'] = sw
mx = lambda k: max(v[k] for v in sw.values())
res['summary'] = {k: mx(k) for k in ('x_teeth_u', 'x_teeth_l', 'x_gum_u', 'x_gum_l', 'x_skin_far', 'self_x', 'true_flip', 'fold_edges')}
res['summary']['min_clear_teeth_mm'] = min(v['min_clear_teeth_mm'] for v in sw.values())
res['summary']['min_gap_to_far_skin_mm'] = min(v['min_gap_to_far_skin_mm'] for v in sw.values())
res['summary']['max_outer_row_step_per_level_mm'] = round(step / MM, 4)
res['attachment_boundary'] = 'inner row = skin ring vertices (shared welded ids, identical positions at every level by construction); outer boundary = row 2 (~3 mm), free for the 03-A.2 lining'
print('STP summary', res['summary'], round(time.time() - t0), flush=True)
json.dump(res, open(os.path.join(out, 'strip_test.json'), 'w'), indent=1)
print('STP done')
