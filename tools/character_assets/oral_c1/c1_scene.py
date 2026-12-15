# Surfaces of the frozen character at a Mouth_A level, grouped for measurement / drawing.
import numpy as np, collections
import c1_common as C

COLORS = {'skin': (150, 110, 90), 'cav': (150, 30, 40), 'tongue': (225, 90, 150), 'teeth_u': (30, 30, 30), 'teeth_l': (110, 110, 110),
          'gum_u': (230, 120, 60), 'gum_l': (190, 150, 40), 'p_vest': (20, 120, 220), 'p_palate': (20, 160, 90), 'p_soft': (120, 200, 60),
          'p_tongue': (130, 60, 220), 'p_floor': (0, 170, 180), 'p_oroph': (90, 90, 200)}


class Scene:
    def __init__(self):
        o = C.load()
        self.objs = o
        self.body = C.Mesh(o['Suiyue_Body'])
        self.cls = C.body_class(self.body)
        self.head = C.head_faces(self.body)
        self.oral = {n: C.Mesh(o[n]) for n in C.ORAL_OBJS}
        b = self.body
        self.btris = {k: C.tris(b.faces, [i for i in self.head if (self.cls[i] == k) or (k == 'skin' and self.cls[i] in ('skin', 'lip', 'oldteeth'))])
                      for k in ('skin', 'cav', 'tongue')}
        self.teeth = {n: components(self.oral[n]) for n in ('Suiyue_Teeth_Upper', 'Suiyue_Teeth_Lower')}

    def surfaces(self, level):
        """dict name -> (verts (world m), tris)"""
        V = self.body.at(level)
        S = {k: (V, t) for k, t in self.btris.items()}
        for n, key in (('Suiyue_Teeth_Upper', 'teeth_u'), ('Suiyue_Teeth_Lower', 'teeth_l'), ('Suiyue_Gum_Upper', 'gum_u'), ('Suiyue_Gum_Lower', 'gum_l')):
            m = self.oral[n]
            S[key] = (m.at(level), C.tris(m.faces))
        return S


def components(m):
    """connected components of a tooth mesh -> list of dict(fdi, verts, tri array, centroid), ordered right-back..left-back"""
    par = list(range(len(m.base)))

    def fd(x):
        while par[x] != x:
            par[x] = par[par[x]]
            x = par[x]
        return x
    for f in m.faces:
        for a in f[1:]:
            par[fd(f[0])] = fd(a)
    comp = collections.defaultdict(list)
    for i in range(len(m.base)):
        comp[fd(i)].append(i)
    T = C.tris(m.faces)
    root = np.array([fd(i) for i in range(len(m.base))])
    out = []
    for r, vs in comp.items():
        c = m.base[vs].mean(0)
        out.append(dict(verts=np.array(vs), tris=T[root[T[:, 0]] == r], c=c))
    upper = 'Upper' in m.name
    for side in (-1, 1):
        half = sorted([t for t in out if np.sign(t['c'][0]) == side], key=lambda t: t['c'][1])   # front (-Y) first
        for k, t in enumerate(half):
            # character faces -Y: character's right is -X (FDI quadrant 1/4), left is +X (2/3)
            q = (1 if side < 0 else 2) if upper else (4 if side < 0 else 3)
            t['fdi'] = q * 10 + k + 1
    return sorted(out, key=lambda t: t['fdi'])


def plane_segments(V, T, axis, value):
    """intersection of triangles with the plane coord[axis]==value -> (N,2,3)"""
    if len(T) == 0:
        return np.zeros((0, 2, 3))
    P = V[T]
    d = P[:, :, axis] - value
    d = np.where(np.abs(d) < 1e-9, 1e-9, d)
    hit = (d.min(1) < 0) & (d.max(1) > 0)
    P, d = P[hit], d[hit]
    segs = np.zeros((len(P), 2, 3))
    n = np.zeros(len(P), dtype=int)
    for a, b in ((0, 1), (1, 2), (2, 0)):
        cross = (d[:, a] < 0) != (d[:, b] < 0)
        t = d[:, a] / (d[:, a] - d[:, b])
        pt = P[:, a] + (P[:, b] - P[:, a]) * t[:, None]
        for i in np.where(cross)[0]:
            segs[i, n[i]] = pt[i]
            n[i] += 1
    return segs
