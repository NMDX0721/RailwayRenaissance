# R8-T2.1 neck conform: tooth vertices that are visible outside the gum solid but do NOT belong to the main visible crown (small connected components
# of 'outside' vertices = white spikes / patches in the gum) are pulled into the gum a little (hidden neck reshape, <= ~0.3 mm), with a smooth falloff
# over the mesh neighbourhood so no dent is created. Teeth and gum stay separate meshes (no boolean).
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

DIRS = [Vector(d).normalized() for d in ((0, 0, 1), (0.3, 0.2, 1), (-0.3, 0.1, 1), (0, 1, 0.3), (0.4, -0.3, 1))]
def _inside(t, p):
    """majority vote of ray parities over several directions (the gum shell can have local folds that fool a single ray)"""
    votes = 0
    for d in DIRS:
        c = 0; o = Vector(p)
        while c < 30:
            r = t.ray_cast(o, d)
            if r[0] is None: break
            c += 1; o = r[0] + d * 1e-7
        votes += c % 2
    return votes * 2 > len(DIRS)

def outside_components(Vt, Ft, gt):
    out = np.array([not _inside(gt, p) for p in Vt])
    par = list(range(len(Vt)))
    def f(x):
        while par[x] != x: par[x] = par[par[x]]; x = par[x]
        return x
    for p in Ft:
        for i in range(len(p)):
            u, v = p[i], p[(i + 1) % len(p)]
            if out[u] and out[v]: par[f(u)] = f(v)
    comps = {}
    for i in np.where(out)[0]: comps.setdefault(f(i), []).append(i)
    return out, sorted(comps.values(), key=len, reverse=True)

def conform(Vt, Ft, Vg, Fg, root=None, small=80, depth=0.00015, rounds=8, label=""):
    Vt = Vt.copy()
    gt = BVHTree.FromPolygons([tuple(v) for v in Vg], [tuple(f) for f in Fg])
    nb = [set() for _ in range(len(Vt))]
    for f in Ft:
        for i in range(len(f)): nb[f[i]].add(f[(i + 1) % len(f)]); nb[f[i]].add(f[i - 1])
    for r in range(rounds):
        out, comps = outside_components(Vt, Ft, gt)
        # main crowns = components with >= small outside vertices; everything else is a flake
        flake = set(i for c in comps if len(c) < small for i in c)
        if root is not None: flake |= set(int(i) for i in np.where(out & root)[0])      # hidden root stub must be entirely inside the gum
        flake = sorted(flake)
        print(f"CONFORM {label} round {r}: outside {int(out.sum())}, components {len(comps)}, flake verts {len(flake)}")
        if not flake: break
        D = np.zeros_like(Vt); W = np.zeros(len(Vt))
        for i in flake:
            h = gt.find_nearest(Vector(Vt[i]))
            if h[0] is None: continue
            tgt = np.array(h[0]) - np.array(h[1]) * depth
            D[i] = tgt - Vt[i]; W[i] = 1.0
        # smooth falloff to the neighbourhood (3 rings, 0.6 per ring)
        cur = set(flake); wgt = 1.0
        for ring in range(3):
            nxt = set()
            for i in cur:
                for j in nb[i]:
                    if W[j] == 0: nxt.add(j)
            wgt *= 0.6
            for j in nxt:
                srcs = [k for k in nb[j] if W[k] > 0 and k in cur]
                if srcs: D[j] = np.mean([D[k] for k in srcs], axis=0) * 0.6; W[j] = wgt
            cur = nxt
        Vt = Vt + D
    return Vt


def gum_cover(Vg, Fg, Vt, Ft, L=12, levels=(0, 1, 2, 8, 9, 10), clearance=0.00005, rounds=6, label=""):
    """Tooth-aware gum margin: every margin-level gum vertex (labial q0..2, lingual q0..2 of each cross-section ring) that lies inside an actual tooth crown
    is pushed out to the tooth surface + clearance, then the moved vertices are relaxed along the gum and re-pushed. The gum contour therefore follows the real
    cross-section of every crown (including tilt and rounding) instead of a generic wave. Teeth and gum remain separate meshes."""
    Vg = Vg.copy(); nrow = (len(Vg) - 2) // L
    tt = BVHTree.FromPolygons([tuple(v) for v in Vt], [tuple(f) for f in Ft])
    mv = np.array([r * L + q for r in range(nrow) for q in levels])
    nb = {}
    for r in range(nrow):
        for q in levels:
            i = r * L + q; s = set()
            for dr in (-1, 1):
                if 0 <= r + dr < nrow: s.add((r + dr) * L + q)
            s.add(r * L + (q + 1) % L); s.add(r * L + (q - 1) % L)
            nb[i] = [j for j in s]
    # outward direction per margin vertex = horizontal labial<->lingual axis of its own cross-section ring (the push must never move the margin towards the root)
    out = {}
    for r in range(nrow):
        d = np.mean([Vg[r * L + q] for q in levels[:3]], axis=0) - np.mean([Vg[r * L + q] for q in levels[3:]], axis=0); d[2] = 0.0; d /= max(np.linalg.norm(d), 1e-9)
        for q in levels: out[r * L + q] = Vector(d if q in levels[:3] else -d)
    # margin follows the REAL crown section: cast from outside towards the tooth at the vertex height and sit the gum a thin, even distance in front of the crown surface
    gap = {levels[0]: 0.00012, levels[1]: 0.00022, levels[3 + 2]: 0.00012, levels[3 + 1]: 0.00022}
    snapped = pushed = 0
    for q in levels:
        off = np.zeros(nrow); floor = np.full(nrow, -1.0)
        for r in range(nrow):
            i = r * L + q; p = Vector(Vg[i]); o = out[i]
            h = tt.ray_cast(p + o * 0.004, -o, 0.0065)
            if h[0] is None: continue
            d = (h[0] - p).dot(o)                      # crown surface relative to the current gum vertex along the outward axis
            if q in gap:
                if d > -0.0005: off[r] = d + gap[q]; floor[r] = d + 0.00004; snapped += 1
            elif d + clearance > 0: off[r] = d + clearance; floor[r] = off[r]; pushed += 1
        for it in range(3):                            # no single-row notches or ridges: smooth along the arch, never dropping behind a crown
            sm = off.copy(); sm[1:-1] = 0.25 * off[:-2] + 0.5 * off[1:-1] + 0.25 * off[2:]
            sm[1:-1] = np.maximum(sm[1:-1], np.minimum(off[:-2], off[2:]))
            off = np.maximum(sm, floor)
        for r in range(nrow):
            i = r * L + q; Vg[i] = Vg[i] + np.array(out[i]) * off[r]
    print("GUMCOVER", label, "margin verts snapped to crown", snapped, "deeper verts pushed", pushed)
    return Vg
