# R8-C1.1 / 03-A.1 step 1: segment-wise diagnosis of the lip junction ring (frozen A3 geometry, read only).
# usage: blender -b --factory-startup -P c11_ring.py -- outdir
import sys, os, json, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import c1_common as C, c1_scene as S, c1_proxy as P
from mathutils import Vector

MM = 0.001
out = sys.argv[sys.argv.index('--') + 1]
os.makedirs(out, exist_ok=True)
sc = S.Scene()


def ordered_ring(T):
    import collections
    ec = collections.Counter(tuple(sorted(e)) for a, b, c in T for e in ((a, b), (b, c), (c, a)))
    adj = collections.defaultdict(list)
    for (a, b), n in ec.items():
        if n == 1:
            adj[a].append(b)
            adj[b].append(a)
    start = min(adj)
    loop, prev, cur = [start], None, start
    while True:
        nxt = [v for v in adj[cur] if v != prev and v not in loop]
        if not nxt:
            break
        prev, cur = cur, nxt[0]
        loop.append(cur)
    return loop


V0, V1, T, uv, _ = P.original_part(sc, 'cav')
ring = ordered_ring(T)
assert len(ring) == 69
c = V0[ring].mean(0)
ang = np.degrees(np.arctan2(V0[ring][:, 2] - c[2], V0[ring][:, 0] - c[0]))   # +x (character left) = 0, up = +90


def inside(bv, p):
    """ray parity majority along +x, +y, +z (closed meshes)"""
    votes = 0
    for d in ((1, 0.013, 0.007), (0.011, 1, 0.017), (0.005, 0.019, 1)):
        n, o = 0, Vector(p)
        dv = Vector(d).normalized()
        for _ in range(40):
            h = bv.ray_cast(o, dv, 0.3)
            if h[0] is None:
                break
            n += 1
            o = h[0] + dv * 1e-6
        votes += n % 2
    return votes >= 2


def seg_label(a):
    if 35 <= a <= 145:
        return 'upper_arc'
    if -145 <= a <= -35:
        return 'lower_arc'
    return 'corner_left(+x)' if abs(a) < 35 else 'corner_right(-x)'


res = {'ring_vertices': 69, 'definition': 'boundary of the original oral bag where it meets the perioral skin (A3 body mesh vertices)', 'levels': {}}
anom = {}
for lv in (0, 50, 100):
    surf = sc.surfaces(lv)
    skin_bv = C.bvh(*surf['skin'])
    bvs = {k: C.bvh(*surf[k]) for k in ('teeth_u', 'teeth_l', 'gum_u', 'gum_l')}
    cav_bv = C.bvh(sc.body.at(lv), sc.btris['cav'])
    Vr = (V0 + (V1 - V0) * lv / 100)
    rows = []
    for k, vi in enumerate(ring):
        p = Vr[vi]
        row = dict(i=k, angle=round(float(ang[k]), 1), seg=seg_label(float(ang[k])), pos_mm=(p / MM).round(2).tolist())
        row['inside'] = [n for n, bv in bvs.items() if inside(bv, p)]
        row['dist_mm'] = {n: round(float(bv.find_nearest(Vector(p))[3] / MM), 2) for n, bv in bvs.items()}
        h = skin_bv.ray_cast(Vector(p) + Vector((0, -0.02e-3, 0)), Vector((0, -1, 0)), 0.1)
        row['skin_front_mm'] = None if h[0] is None else round(float(h[3] / MM + 0.02), 2)     # distance in front of the ring to the outer skin surface
        # tooth / gum front surface along the same -Y ray (how far the crown sits in front of the ring)
        fr = {}
        for n, bv in bvs.items():
            hh = bv.ray_cast(Vector(p) + Vector((0, 4e-3, 0)), Vector((0, -1, 0)), 0.1)
            fr[n] = None if hh[0] is None else round(float((hh[0].y - p[1]) / MM), 2)
        row['crown_front_y_minus_ring_y_mm'] = fr
        rows.append(row)
    # intersecting triangles per ring segment: A3 skin x teeth/gum, original bag x teeth/gum
    def tri_hits(V, Tt, bvn):
        bv = C.bvh(V, Tt)
        return sorted({i for i, _ in bv.overlap(bvs[bvn])})
    cen = lambda V, Tt: V[Tt].mean(1)
    near_idx = lambda pts: np.array([int(np.argmin(((Vr[ring] - q) ** 2).sum(1))) for q in pts])
    skin_near = [i for i, q in enumerate(cen(*surf['skin'])) if np.min(((Vr[ring] - q) ** 2).sum(1)) < (3 * MM) ** 2]
    skin_sub = surf['skin'][1][skin_near]
    cnt = {}
    for src, (Vv, Tt) in (('A3_skin', (surf['skin'][0], skin_sub)), ('old_bag', (surf['cav'][0], surf['cav'][1]))):
        for bn in ('teeth_u', 'teeth_l', 'gum_u', 'gum_l'):
            hits = tri_hits(Vv, Tt, bn)
            if hits:
                idx = near_idx(cen(Vv, Tt)[hits])
                for h_i, ix in zip(hits, idx):
                    cnt.setdefault(rows[ix]['seg'], {}).setdefault(f'{src}x{bn}', 0)
                    cnt[rows[ix]['seg']][f'{src}x{bn}'] += 1
                    anom.setdefault((lv, f'{src}x{bn}'), []).append((cen(Vv, Tt)[h_i] / MM).round(2).tolist())
    res['levels'][str(lv)] = dict(ring=rows, intersections_by_segment=cnt)
    segs = {}
    for r in rows:
        s = segs.setdefault(r['seg'], dict(vertices=0, inside_lower_teeth=0, inside_lower_gum=0, inside_upper=0, min_dist_lower_mm=99, crown_in_front_max_mm=0))
        s['vertices'] += 1
        s['inside_lower_teeth'] += 'teeth_l' in r['inside']
        s['inside_lower_gum'] += 'gum_l' in r['inside']
        s['inside_upper'] += ('teeth_u' in r['inside']) or ('gum_u' in r['inside'])
        s['min_dist_lower_mm'] = min(s['min_dist_lower_mm'], r['dist_mm']['teeth_l'], r['dist_mm']['gum_l'])
        for n in ('teeth_l', 'gum_l', 'teeth_u', 'gum_u'):
            v = r['crown_front_y_minus_ring_y_mm'][n]
            if v is not None and v < 0:
                s['crown_in_front_max_mm'] = max(s['crown_in_front_max_mm'], -v)
    res['levels'][str(lv)]['segments'] = segs
    print('RING', lv, json.dumps(segs))
json.dump(res, open(os.path.join(out, 'ring_diagnosis.json'), 'w'), indent=1)
json.dump({f'{k[0]}|{k[1]}': v for k, v in anom.items()}, open(os.path.join(out, 'ring_anomaly_points.json'), 'w'))
print('RING done')
