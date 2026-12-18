# R8-L2 shared: defect detection (pairs, flips, folds, crown intersections) and the L1 baseline.
import sys, os, json, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from c41_geom import *
import c41_l1 as L1

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, '..', '..', '..'))
L1DATA = os.path.join(ROOT, 'docs', 'for-ai', 'r8_l1', 'data')


class Base:
    def __init__(self):
        self.sc = S.Scene()
        self.W = Weld(self.sc)
        self.ev = Eval(self.sc, self.W)
        self.reg = Region(self.W)
        z = np.load(os.path.join(L1DATA, 'l1_displacement.npz'))
        self.R0, self.R1 = self.W.V0 + z['d0'], self.W.V1 + z['d1']
        self.T = self.reg.T
        self.tri_sets = [set(t) for t in self.T]
        self.n0 = self.reg.n0
        self.corner = np.zeros(len(self.W.V0), bool)
        u = np.unique(self.T)
        self.corner[u] = np.abs(self.W.V0[u, 0]) > 14 * MM

    @staticmethod
    def lerp(A, B, lv):
        return A + (B - A) * lv / 100.0


def defects(b, V, lv, crown=True):
    T = b.T
    bv = C.bvh(V, T)
    pairs = [(int(x), int(y)) for x, y in bv.overlap(bv) if x < y and not (b.tri_sets[x] & b.tri_sets[y])]
    n, area = tri_normals(V, T)
    opp0 = np.einsum('ij,ij->i', n, b.n0) < 0
    flips, folds = [], []
    for i, ns in enumerate(b.reg.nb):
        if not ns:
            continue
        d = np.einsum('j,ij->i', n[i], n[ns])
        if opp0[i] and ((d < 0).sum() >= 2 or (len(ns) == 1 and (d < 0).sum() == 1)):
            flips.append(i)
        for j, dd in zip(ns, d):
            if dd < -0.866 and i < j:
                folds.append((i, int(j)))
    out = dict(pairs=pairs, flips=flips, folds=folds, n=n, area=area)
    if crown:
        cr = b.ev.level(lv)
        cx = {}
        for k, cb in cr.cbvh.items():
            cx[k] = sorted({int(a) for a, _ in bv.overlap(cb)})
        out['crown'] = cx
    return out


def retopo(b, T_new):
    """Base copy with a different triangle list for the region (faces only; vertex set unchanged)"""
    import copy
    nb_ = copy.copy(b)
    nb_.T = np.array(T_new)
    nb_.tri_sets = [set(t) for t in nb_.T]
    nb_.reg = copy.copy(b.reg)
    nb_.reg.T = nb_.T
    nb_.reg.nb = tri_neighbors(nb_.T)
    nb_.n0 = tri_normals(b.R0, nb_.T)[0]
    nb_.reg.n0 = nb_.n0
    return nb_
