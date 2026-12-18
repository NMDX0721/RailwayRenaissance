# R8-L1 / 04-A shared helpers: position-welded view of the frozen body's skin/cav, winding-number classification, signed clearance.
import sys, os, collections, heapq, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import c1_common as C, c1_scene as S, c1_proxy as P, c11_lining as L
from mathutils import Vector

MM = 0.001


class Weld:
    """Body vertices merged by position (UV-seam duplicates share a weld id). Skin and cav triangles in weld space, both Mouth_A ends."""
    def __init__(self, sc):
        self.sc = sc
        b = sc.body
        keys, self.vid = {}, np.zeros(len(b.base), int)
        V0, V1 = [], []
        groups = []
        for v in range(len(b.base)):
            k = tuple(np.round(b.base[v] * 1e6).astype(int))
            if k not in keys:
                keys[k] = len(V0)
                V0.append(b.base[v])
                V1.append(b.base[v] + b.a[v])
                groups.append([])
            self.vid[v] = keys[k]
            groups[keys[k]].append(v)
        self.V0, self.V1, self.groups = np.array(V0), np.array(V1), groups
        self.T = {k: self.vid[t] for k, t in sc.btris.items()}
        self.T = {k: t[(t[:, 0] != t[:, 1]) & (t[:, 1] != t[:, 2]) & (t[:, 0] != t[:, 2])] for k, t in self.T.items()}
        sk = self.T['skin']
        self.used = np.unique(sk)
        n = len(self.V0)
        self.A = P.adjacency(n, self.T['skin'])
        cav_v = set(np.unique(self.T['cav']).tolist())
        self.ring_set = [v for v in self.used if v in cav_v]
        # ordered ring (boundary of the cav faces)
        self.ring = L.ordered_loop(self.T['cav'])
        self.ring = [v for v in self.ring if v in set(self.ring_set)] if len(self.ring) != len(self.ring_set) else self.ring
        self.dist = L.geodesic(self.V0, self.A, self.ring)       # geodesic over skin from the ring (A0 lengths)

    def at(self, level):
        return self.V0 + (self.V1 - self.V0) * level / 100.0


def winding(V, T, pts):
    """generalized winding number of each point w.r.t. triangle soup (Van Oosterom-Strakhov); ~+-1 inside a closed outward mesh"""
    A = V[T[:, 0]]
    B = V[T[:, 1]]
    Cc = V[T[:, 2]]
    out = np.zeros(len(pts))
    for i, p in enumerate(pts):
        a, b, c = A - p, B - p, Cc - p
        la, lb, lc = np.linalg.norm(a, axis=1), np.linalg.norm(b, axis=1), np.linalg.norm(c, axis=1)
        num = np.einsum('ij,ij->i', a, np.cross(b, c))
        den = la * lb * lc + np.einsum('ij,ij->i', a, b) * lc + np.einsum('ij,ij->i', b, Cc - p) * la + np.einsum('ij,ij->i', c, a) * lb
        out[i] = np.arctan2(num, den).sum() * 2 / (4 * np.pi)
    return out


def mesh_report(V, T):
    """closedness / orientation of a triangle soup (welded by position)"""
    keys = {}
    ids = np.array([keys.setdefault(tuple(np.round(v * 1e6).astype(int)), len(keys)) for v in V])
    W = ids[T]
    W = W[(W[:, 0] != W[:, 1]) & (W[:, 1] != W[:, 2]) & (W[:, 0] != W[:, 2])]
    de = collections.Counter()
    for a, b, c in W:
        for e in ((a, b), (b, c), (c, a)):
            de[e] += 1
    boundary = sum(1 for (a, b) in de if (b, a) not in de)
    nonman = sum(1 for e, n in de.items() if n > 1)
    pts = np.zeros((len(keys), 3))
    pts[ids] = V
    vol = sum(np.dot(pts[a], np.cross(pts[b], pts[c])) for a, b, c in W) / 6
    return dict(triangles=int(len(W)), boundary_edges=int(boundary), nonmanifold_edges=int(nonman), signed_volume_mm3=round(float(vol) * 1e9, 1))


def classify_ray(bv, p):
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
    return votes


class Crowns:
    """frozen crown surfaces at one level with signed clearance. teeth = illegal to penetrate; gum = soft tissue (overlap tolerated only when hidden)."""
    def __init__(self, sc, level):
        s = sc.surfaces(level)
        self.level = level
        self.m = {k: s[k] for k in ('teeth_u', 'teeth_l', 'gum_u', 'gum_l')}
        self.bvh = {k: C.bvh(*v) for k, v in self.m.items()}
        self.skin = s['skin']

    def unsigned(self, p):
        best = (1e9, None, None)
        for k, bv in self.bvh.items():
            loc, n, _, d = bv.find_nearest(Vector(p))
            if d < best[0]:
                best = (d, k, np.array(loc))
        return best

    def signed_teeth_gum(self, pts, wn_range=0.0015):
        """signed distance (m, negative inside) to teeth and to gum separately, only computed when within wn_range else positive unsigned"""
        out = []
        for p in pts:
            r = {}
            for grp, keys in (('teeth', ('teeth_u', 'teeth_l')), ('gum', ('gum_u', 'gum_l'))):
                d = min(self.bvh[k].find_nearest(Vector(p))[3] for k in keys)
                if d < wn_range:
                    inside = any(abs(winding(*self.m[k], [p])[0]) > 0.5 for k in keys)
                    d = -d if inside else d
                r[grp] = d
            out.append(r)
        return out
