# R8-L2 step 1: baseline signature check and root-cause diagnosis of the mouth-corner defects (A3 + L1 working baseline).
# usage: blender -b --factory-startup -P c42_diag.py -- outdir(data)   (reads ../r8_l1/data/l1_displacement.npz)
import sys, os, json, hashlib, collections, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from c41_geom import *

out = os.path.abspath(sys.argv[sys.argv.index('--') + 1])
os.makedirs(out, exist_ok=True)
L1D = os.path.join(os.path.dirname(os.path.dirname(out)), 'r8_l1', 'data')
sc = S.Scene()
W = Weld(sc)
reg = Region(W)
z = np.load(os.path.join(L1D, 'l1_displacement.npz'))
patch = json.load(open(os.path.join(os.path.dirname(L1D), 'assets', 'Suiyue_Body_L1_patch.json')))
R = {}
# ---------------- topology signature + patch index check
me = sc.objs['Suiyue_Body'].data
h = hashlib.sha256()
h.update(np.array([len(me.vertices), len(me.polygons)], dtype=np.int64).tobytes())
h.update(np.array([len(p.vertices) for p in me.polygons], dtype=np.int32).tobytes())
h.update(np.array([v for p in me.polygons for v in p.vertices], dtype=np.int32).tobytes())
R['topology_signature'] = dict(vertices=len(me.vertices), polygons=len(me.polygons), sha256_face_connectivity=h.hexdigest(), fbx_sha256=C.FBX_SHA[:16])
bad = 0
for r in patch['vertices']:
    w = r['weld']
    if not np.allclose(W.V0[w] / MM, r['base_mm'], atol=1e-3) or sorted(W.groups[w]) != sorted(r['body_vertices']):
        bad += 1
    if not np.allclose(z['d0'][w] / MM, r['d_A0_mm'], atol=1e-3):
        bad += 1
R['l1_patch_check'] = dict(patch_vertices=len(patch['vertices']), mismatches=bad, source_fbx_sha256_matches=patch['source_fbx_sha256'] == C.FBX_SHA)
print('DGN signature', R['topology_signature'], R['l1_patch_check'], flush=True)
R0, R1 = W.V0 + z['d0'], W.V1 + z['d1']
T = reg.T
lerp = lambda A, B, lv: A + (B - A) * lv / 100.0
ringset = set(W.ring)
# ---------------- non-manifold / connectivity
em = collections.defaultdict(list)
for i, t in enumerate(T):
    for a, b in ((t[0], t[1]), (t[1], t[2]), (t[2], t[0])):
        em[tuple(sorted((a, b)))].append(i)
nm = [(e, ts) for e, ts in em.items() if len(ts) > 2]
R['non_manifold_edges_in_region'] = [dict(edge=[int(e[0]), int(e[1])], tris=len(ts), x_mm=round(float(W.V0[list(e)].mean(0)[0] / MM), 1), z_mm=round(float((W.V0[list(e)].mean(0)[2] - C.Z0) / MM), 1)) for e, ts in nm]
print('DGN nonmanifold', R['non_manifold_edges_in_region'], flush=True)
# ---------------- per level defects
def pairs_of(V):
    bv = C.bvh(V, T)
    ts = [set(t) for t in T]
    return sorted({(int(a), int(b)) for a, b in bv.overlap(bv) if a < b and not (ts[a] & ts[b])})


levels = (0, 25, 50, 75, 100)
P_ = {lv: pairs_of(lerp(R0, R1, lv)) for lv in levels}
allp = sorted(set(sum(P_.values(), [])))
R['self_intersection_pairs'] = {str(lv): len(p) for lv, p in P_.items()}
tri_uv = None
rows = []
for a, b in allp:
    pres = [lv for lv in levels if (a, b) in P_[lv]]
    tt = list(T[a]) + list(T[b])
    c = (W.V0[T[a]].mean(0) + W.V0[T[b]].mean(0)) / 2
    rows.append(dict(tri_a=a, tri_b=b, verts_a=[int(x) for x in T[a]], verts_b=[int(x) for x in T[b]], present_at_levels=pres,
                     x_mm=round(float(c[0] / MM), 1), z_mm=round(float((c[2] - C.Z0) / MM), 1), geodesic_from_ring_mm=round(float(W.dist[tt].min() / MM), 2),
                     side='left(+x)' if c[0] > 0 else 'right(-x)', cls=[str(sc.cls[0])] and None))
R['pairs'] = rows
inA0 = {(r['tri_a'], r['tri_b']) for r in rows if 0 in r['present_at_levels']}
R['source_split'] = dict(present_at_A0_Basis=len(inA0), only_during_Mouth_A=len([r for r in rows if 0 not in r['present_at_levels']]),
                         present_at_all_levels=len([r for r in rows if len(r['present_at_levels']) == len(levels)]))
print('DGN pairs', R['self_intersection_pairs'], R['source_split'], flush=True)
# ---------------- edge lengths and density near the corners
V0r = R0
corner = {}
for side, sg in (('left(+x)', 1), ('right(-x)', -1)):
    vm = (np.sign(W.V0[:, 0]) == sg) & (np.abs(W.V0[:, 0]) > 15 * MM) & (W.dist <= 6 * MM) & (np.isin(np.arange(len(W.V0)), np.unique(T)))
    ids = np.where(vm)[0]
    E = set()
    for t in T:
        for a, b in ((t[0], t[1]), (t[1], t[2]), (t[2], t[0])):
            if vm[a] and vm[b]:
                E.add((min(a, b), max(a, b)))
    L0 = np.array([np.linalg.norm(R0[a] - R0[b]) for a, b in E]) / MM
    L1_ = np.array([np.linalg.norm(R1[a] - R1[b]) for a, b in E]) / MM
    Eb = list(E)
    ratio = L1_ / np.maximum(L0, 1e-6)
    tris = [i for i, t in enumerate(T) if vm[t].all()]
    area0 = np.array([np.linalg.norm(np.cross(R0[T[i][1]] - R0[T[i][0]], R0[T[i][2]] - R0[T[i][0]])) / 2 for i in tris]) / MM / MM
    area1 = np.array([np.linalg.norm(np.cross(R1[T[i][1]] - R1[T[i][0]], R1[T[i][2]] - R1[T[i][0]])) / 2 for i in tris]) / MM / MM
    corner[side] = dict(vertices=int(len(ids)), edges=len(E), edge_len_A0_mm=dict(min=round(float(L0.min()), 3), p5=round(float(np.percentile(L0, 5)), 3), median=round(float(np.median(L0)), 3), max=round(float(L0.max()), 3)),
                        edges_below_0p3mm_A0=int((L0 < 0.3).sum()), edges_below_0p3mm_A100=int((L1_ < 0.3).sum()),
                        edge_stretch_A100_over_A0=dict(min=round(float(ratio.min()), 3), max=round(float(ratio.max()), 3), edges_over_2x=int((ratio > 2).sum()), edges_under_0p5x=int((ratio < 0.5).sum())),
                        tris=len(tris), area_A0_mm2=dict(min=round(float(area0.min()), 4), median=round(float(np.median(area0)), 3)), area_A100_min_mm2=round(float(area1.min()), 4),
                        tris_area_below_0p02mm2_A0=int((area0 < 0.02).sum()), tris_area_below_0p02mm2_A100=int((area1 < 0.02).sum()))
R['corner_mesh_density'] = corner
for k, v in corner.items():
    print('DGN density', k, v, flush=True)
# ---------------- local flips / fold edges per level with the revised metrics
nb = reg.nb
n0 = reg.n0
fl = {}
for lv in levels:
    V = lerp(R0, R1, lv)
    n, area = tri_normals(V, T)
    opp0 = np.einsum('ij,ij->i', n, n0) < 0
    flips, folds = [], []
    for i, ns in enumerate(nb):
        if not ns:
            continue
        d = np.einsum('j,ij->i', n[i], n[ns])
        if opp0[i] and ((d < 0).sum() >= 2 or (len(ns) == 1 and (d < 0).sum() == 1)):
            flips.append(i)
        for j, dd in zip(ns, d):
            if dd < -0.866 and i < j:
                folds.append((i, int(j)))
    fl[str(lv)] = dict(true_flips=[dict(tri=int(i), verts=[int(x) for x in T[i]], x_mm=round(float(V[T[i]].mean(0)[0] / MM), 1), z_mm=round(float((V[T[i]].mean(0)[2] - C.Z0) / MM), 1),
                                         geodesic_mm=round(float(W.dist[T[i]].min() / MM), 2), area_mm2=round(float(area[i] / MM / MM), 4)) for i in flips],
                       fold_edges=[dict(tris=[int(a), int(b)], x_mm=round(float(V[T[a]].mean(0)[0] / MM), 1), z_mm=round(float((V[T[a]].mean(0)[2] - C.Z0) / MM), 1)) for a, b in folds])
    print('DGN flips', lv, [(f['x_mm'], f['z_mm'], f['area_mm2']) for f in fl[str(lv)]['true_flips']], 'folds', [(f['x_mm'], f['z_mm']) for f in fl[str(lv)]['fold_edges']], flush=True)
R['flips_and_folds'] = fl
# ---------------- ring connection at the corners: what vertices/valence
ring = W.ring
idx = {v: i for i, v in enumerate(ring)}
cr = {}
for side, sg in (('left(+x)', 1), ('right(-x)', -1)):
    best = max(range(len(ring)), key=lambda i: sg * W.V0[ring[i]][0])
    nbrs = [ring[(best + k) % len(ring)] for k in range(-3, 4)]
    cr[side] = dict(corner_ring_index=int(best), ring_vertex=int(ring[best]), x_mm=round(float(W.V0[ring[best]][0] / MM), 2),
                    skin_valence=int(len(W.A[ring[best]])), neighbour_ring_edge_len_A0_mm=[round(float(np.linalg.norm(W.V0[nbrs[k]] - W.V0[nbrs[k + 1]]) / MM), 3) for k in range(6)],
                    neighbour_ring_edge_len_A100_mm=[round(float(np.linalg.norm(W.V1[nbrs[k]] - W.V1[nbrs[k + 1]]) / MM), 3) for k in range(6)],
                    cav_tris_at_vertex=int(sum(1 for t in W.T['cav'] if ring[best] in t)), skin_tris_at_vertex=int(sum(1 for t in W.T['skin'] if ring[best] in t)))
R['corner_ring_connection'] = cr
print('DGN ring', cr, flush=True)
json.dump(R, open(os.path.join(out, 'diag_corner.json'), 'w'), indent=1)
print('DGN done')
