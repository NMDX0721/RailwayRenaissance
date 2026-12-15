# R8-L1 candidate evaluation shared by L1 / L2 / sweep scripts (all on in-memory position-welded copies, nothing written into Assets/).
import sys, os, json, math, collections, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from c41_common import *

REGION_G = 8.0 * MM


class Eval:
    def __init__(self, sc, W):
        self.sc, self.W = sc, W
        self.crowns = {}
        self.vis = {j: P.gum_zones(sc, j) for j in ('Upper', 'Lower')}

    def level(self, lv):
        if lv not in self.crowns:
            cr = Crowns(self.sc, lv)
            gT = {}
            for j, k in (('Upper', 'gum_u'), ('Lower', 'gum_l')):
                V, T = cr.m[k]
                gT[k] = C.bvh(V, T[self.vis[j][T].all(1)])
            cr.cbvh = {'teeth_u': cr.bvh['teeth_u'], 'teeth_l': cr.bvh['teeth_l'], 'gum_u': gT['gum_u'], 'gum_l': gT['gum_l']}
            self.crowns[lv] = cr
        return self.crowns[lv]


def tri_normals(V, T):
    n = np.cross(V[T[:, 1]] - V[T[:, 0]], V[T[:, 2]] - V[T[:, 0]])
    ln = np.linalg.norm(n, axis=1)
    return n / np.maximum(ln, 1e-18)[:, None], ln / 2


def tri_neighbors(T):
    em = collections.defaultdict(list)
    for i, t in enumerate(T):
        for a, b in ((t[0], t[1]), (t[1], t[2]), (t[2], t[0])):
            em[tuple(sorted((a, b)))].append(i)
    nb = [[] for _ in range(len(T))]
    for e, ts in em.items():
        if len(ts) == 2:
            nb[ts[0]].append(ts[1])
            nb[ts[1]].append(ts[0])
    return nb


def fold_metrics(V, T, nb, n0):
    """revised reversal metrics (no bare '>90 deg from A0' test):
    true_flip: triangle whose normal opposes >=2 edge neighbours AND opposes its A0 normal (a locally inverted sliver / fold)
    fold_edges: edges whose dihedral angle is sharper than 150 deg
    legal_rotation: triangle >90 deg from A0 whose neighbours rotate with it (smooth big rotation, not an error)"""
    n, area = tri_normals(V, T)
    opp0 = np.einsum('ij,ij->i', n, n0) < 0
    flipped, folds, legal = 0, 0, 0
    for i, ns in enumerate(nb):
        if not ns:
            continue
        d = np.einsum('j,ij->i', n[i], n[ns])
        opp_nb = int((d < 0).sum())
        folds += int((d < -0.866).sum())
        if opp0[i]:
            if opp_nb >= 2 or (len(ns) == 1 and opp_nb == 1):
                flipped += 1
            else:
                legal += 1
    return dict(true_flip=flipped, fold_edges=folds // 2, large_rotation_legal=legal)


def sign_clear(ev, lv, V, idx, W_range=0.0015):
    cr = ev.level(lv)
    sg = cr.signed_teeth_gum(V[idx], W_range)
    return np.array([[s['teeth'], s['gum']] for s in sg])


class Region:
    def __init__(self, W):
        self.W = W
        T = W.T['skin']
        self.tri_mask = (W.dist[T] <= REGION_G).any(1)
        self.T = T[self.tri_mask]
        self.verts = np.unique(self.T)
        self.nb = tri_neighbors(self.T)
        self.n0 = tri_normals(W.V0, self.T)[0]
        # adjacency within the region is the skin adjacency (W.A)


def evaluate(ev, reg, V0, V1, levels, tag='', include_clear=True, vis_cam=None):
    W = ev.W
    T = reg.T
    out = {}
    for lv in levels:
        V = V0 + (V1 - V0) * lv / 100.0
        cr = ev.level(lv)
        bv = C.bvh(V, T)
        r = {}
        for k, cb in cr.cbvh.items():
            pairs = bv.overlap(cb)
            r['skin_x_' + k] = len({a for a, _ in pairs})
        # self-intersection of the region (non-adjacent triangles)
        tri_sets = [set(t) for t in T]
        pairs = [(a, b) for a, b in bv.overlap(bv) if a < b and not (tri_sets[a] & tri_sets[b])]
        r['skin_self_intersections'] = len(pairs)
        n0 = reg.n0
        r.update(fold_metrics(V, T, reg.nb, n0))
        if include_clear:
            ring = np.array(W.ring)
            sc_ = sign_clear(ev, lv, V, ring)
            r['ring_min_teeth_clear_mm'] = round(float(sc_[:, 0].min() / MM), 3)
            r['ring_min_gum_clear_mm'] = round(float(sc_[:, 1].min() / MM), 3)
            r['ring_inside_teeth'] = int((sc_[:, 0] < 0).sum())
            r['ring_inside_gum'] = int((sc_[:, 1] < 0).sum())
            r['ring_below_0p2mm_teeth'] = int((sc_[:, 0] < 0.0002).sum())
        out[str(lv)] = r
    return out


def clearance_map(ev, reg, V0, V1, levels, gmax=8.0 * MM):
    W = ev.W
    idx = reg.verts[W.dist[reg.verts] <= gmax]
    res = {'vid': idx, 'x': W.V0[idx, 0], 'y': W.V0[idx, 1], 'z': W.V0[idx, 2], 'g': W.dist[idx]}
    for lv in levels:
        V = V0 + (V1 - V0) * lv / 100.0
        res[f'clear_A{lv}'] = sign_clear(ev, lv, V, idx)[:, 0]
        res[f'clear_gum_A{lv}'] = sign_clear(ev, lv, V, idx)[:, 1]
    return res
