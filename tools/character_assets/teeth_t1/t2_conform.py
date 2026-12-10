# R8-T2.1 neck conform: tooth vertices that are visible outside the gum solid but do NOT belong to the main visible crown (small connected components
# of 'outside' vertices = white spikes / patches in the gum) are pulled into the gum a little (hidden neck reshape, <= ~0.3 mm), with a smooth falloff
# over the mesh neighbourhood so no dent is created. Teeth and gum stay separate meshes (no boolean).
import math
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


# tongue-side views: only one half of the arch is kept (side = sign of x) and looked at from the midline
LINGUAL = [(side, -side * y, p) for side in (1, -1) for y in (55, 90, 125) for p in (-30, 0, 30)]


def _speck_faces(Vt, Ft, Vg, Fg, yaw, pitch, px=0.00004, maxpx=150, side=0, spurs=False):
    """tooth faces seen as tiny islands surrounded by gum in an orthographic ray image (view-based: also finds face-level pokes that vertex tests miss)"""
    V = [Vector(v) for v in Vt] + [Vector(v) for v in Vg]; n = len(Vt)
    F = [tuple(f) for f in Ft] + [tuple(i + n for i in f) for f in Fg]
    ids = np.arange(len(F))
    if side:
        ids = np.array([k for k, f in enumerate(F) if side * sum(V[i].x for i in f) > 0])
        F = [F[k] for k in ids]
        used = sorted(set(i for f in F for i in f)); remap = {o: j for j, o in enumerate(used)}
        V = [V[i] for i in used]; F = [tuple(remap[i] for i in f) for f in F]
    tree = BVHTree.FromPolygons(V, F)
    y, p = math.radians(yaw), math.radians(pitch)
    fwd = Vector((-math.sin(y) * math.cos(p), math.cos(y) * math.cos(p), -math.sin(p)))
    right = fwd.cross(Vector((0, 0, 1))).normalized(); up = right.cross(fwd).normalized()
    c = sum(V, Vector()) / len(V)
    xs = np.arange(min((v - c).dot(right) for v in V), max((v - c).dot(right) for v in V), px)
    zs = np.arange(max((v - c).dot(up) for v in V), min((v - c).dot(up) for v in V), -px)
    face = np.full((len(zs), len(xs)), -1, int)
    for r, z in enumerate(zs):
        base = c + up * float(z) - fwd * 0.2
        for k, x in enumerate(xs):
            h = tree.ray_cast(base + right * float(x), fwd, 0.4)
            if h[0] is not None: face[r, k] = ids[h[2]]
    tooth = (face >= 0) & (face < len(Ft)); gum = face >= len(Ft)
    if spurs:
        # thin tongues / notches of tooth colour that stick into the gum while still connected to the crown: what a morphological opening removes
        def grow(m, k, op):
            for _ in range(k):
                n = m.copy()
                for ax in (0, 1):
                    for d in (1, -1): n = op(n, np.roll(m, d, ax))
                m = n
            return m
        opened = grow(grow(tooth, 4, np.logical_and), 5, np.logical_or)
        sp = tooth & ~opened
        seen = np.zeros(face.shape, bool); pts_out = []
        H, W = face.shape
        for r, k in zip(*np.nonzero(sp)):
            if seen[r, k]: continue
            st = [(r, k)]; seen[r, k] = True; pts = []
            while st:
                i, j = st.pop(); pts.append((i, j))
                for u, v in ((i + 1, j), (i - 1, j), (i, j + 1), (i, j - 1)):
                    if 0 <= u < H and 0 <= v < W and sp[u, v] and not seen[u, v]: seen[u, v] = True; st.append((u, v))
            if not 8 <= len(pts) <= 250: continue
            S = set(pts)
            nb = [(gum[u, v], face[u, v] < 0) for i, j in pts for u, v in ((i + 1, j), (i - 1, j), (i, j + 1), (i, j - 1)) if (u, v) not in S and 0 <= u < H and 0 <= v < W]
            if nb and np.mean([g for g, e in nb]) > 0.55 and not any(e for g, e in nb):
                for i, j in pts[::4]:
                    h = tree.ray_cast(c + right * float(xs[j]) + up * float(zs[i]) - fwd * 0.2, fwd, 0.4)
                    if h[0] is not None: pts_out.append(h[0])
        return pts_out
    seen = np.zeros(face.shape, bool); out = []
    H, W = face.shape
    for r, k in zip(*np.nonzero(tooth)):
        if seen[r, k]: continue
        st = [(r, k)]; seen[r, k] = True; pts = []
        while st:
            i, j = st.pop(); pts.append((i, j))
            for u, v in ((i + 1, j), (i - 1, j), (i, j + 1), (i, j - 1)):
                if 0 <= u < H and 0 <= v < W and tooth[u, v] and not seen[u, v]: seen[u, v] = True; st.append((u, v))
        if len(pts) > maxpx: continue
        S = set(pts)
        nb = [gum[u, v] for i, j in pts for u, v in ((i + 1, j), (i - 1, j), (i, j + 1), (i, j - 1)) if (u, v) not in S and 0 <= u < H and 0 <= v < W]
        if nb and np.mean(nb) > 0.9: out.append(sorted(set(int(face[i, j]) for i, j in pts)))
    return out


def despeckle(Vt, Ft, Vg, Fg, views=((0, 0), (25, 0), (-25, 0), (50, 0), (-50, 0), (0, 20), (0, -20)), depth=0.00012, rounds=6, label=""):
    """pull the few tooth faces that show as needle-point specks on the gum just under the gum surface (local; crowns are not touched elsewhere)"""
    Vt = Vt.copy(); gt = BVHTree.FromPolygons([tuple(v) for v in Vg], [tuple(f) for f in Fg])
    for rd in range(rounds):
        faces = sorted(set([i for yaw, pitch in views for sp in _speck_faces(Vt, Ft, Vg, Fg, yaw, pitch) for i in sp]
                           + [i for side, yaw, pitch in LINGUAL for sp in _speck_faces(Vt, Ft, Vg, Fg, yaw, pitch, side=side) for i in sp]))
        print(f"DESPECKLE {label} round {rd}: speck faces {len(faces)}")
        if not faces: break
        for i in sorted(set(v for f in faces for v in Ft[f])):
            h = gt.find_nearest(Vector(Vt[i]))
            if h[0] is None or (Vector(Vt[i]) - h[0]).length > 0.0006: continue
            Vt[i] = np.array(h[0] - h[1] * depth * min(1 + rd, 2))     # deeper each round: a face can bridge a concave gum fold while its corners are already inside
    return Vt


def cover_spurs(Vt, Ft, Vg, Fg, views=(), step=0.00010, radius=0.0007, rounds=5, label=""):
    """where a thin spur of crown shows through the gum edge, bulge the gum locally over it (crowns untouched)"""
    Vg = Vg.copy()
    for rd in range(rounds):
        P = [q for yaw, pitch in views for q in _speck_faces(Vt, Ft, Vg, Fg, yaw, pitch, spurs=True)]
        P += [q for side, yaw, pitch in LINGUAL for q in _speck_faces(Vt, Ft, Vg, Fg, yaw, pitch, side=side, spurs=True)]
        print(f"SPUR {label} round {rd}: spur samples {len(P)}")
        if not P: break
        N = np.zeros_like(Vg)
        for f in Fg:
            n = np.cross(Vg[f[1]] - Vg[f[0]], Vg[f[2]] - Vg[f[0]])
            for i in f: N[i] += n
        N /= np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-30)
        P = np.array(P)
        for i in range(len(Vg)):
            d = np.min(np.linalg.norm(P - Vg[i], axis=1))
            if d < radius: Vg[i] = Vg[i] + N[i] * step * (1 - (d / radius) ** 2)
    return Vg
