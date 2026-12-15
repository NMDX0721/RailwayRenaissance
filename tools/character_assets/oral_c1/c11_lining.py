# R8-C1.1 / 03-A.1 lining candidates A / B / C and the shared evaluation. In-memory geometry built from the frozen asset only.
#   A  keeps the A3 junction ring, local re-wiring of the first rows (edge flips) on top of the 03-A union push
#   B  re-defines the inner attachment ring on the lip skin (A3 untouched) and keeps the 03-A union push
#   C  B + per-level solve with attachment / vestibule / transition / cheek-free / crown-exclusion / gum-lap zones, no hard per-vertex push
import os, collections, heapq, numpy as np
import c1_common as C, c1_proxy as P
from mathutils import Vector

MM = 0.001
CLEAR_LAT, CLEAR_VERT, CHEEK_MIN = P.CLEAR_LAT, P.CLEAR_VERT, P.CHEEK_MIN
RING_MARGIN = 0.45 * MM


def ordered_loop(T):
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


def geodesic(V, A, src):
    dist = np.full(len(V), 1e9)
    h = []
    for s in src:
        dist[s] = 0
        h.append((0.0, s))
    heapq.heapify(h)
    while h:
        d, v = heapq.heappop(h)
        if d > dist[v]:
            continue
        for u in A[v]:
            nd = d + float(np.linalg.norm(V[u] - V[v]))
            if nd < dist[u]:
                dist[u] = nd
                heapq.heappush(h, (nd, u))
    return dist


class Env:
    """frozen surfaces per level with BVHs (cached)"""
    def __init__(self, sc):
        self.sc = sc
        self.c = {}

    def get(self, level):
        if level not in self.c:
            s = self.sc.surfaces(level)
            vis = {j: P.gum_zones(self.sc, j) for j in ('Upper', 'Lower')}
            crown = {'teeth_u': C.bvh(*s['teeth_u']), 'teeth_l': C.bvh(*s['teeth_l'])}
            for j, k in (('Upper', 'gum_u'), ('Lower', 'gum_l')):
                V, T = s[k]
                crown[k + '_visible'] = C.bvh(V, T[vis[j][T].all(1)])
            self.c[level] = dict(surf=s, skin=C.bvh(*s['skin']), crown=crown, dent=P.dental_points(self.sc, level),
                                 teeth_l=C.bvh(*s['teeth_l']), gum_l=C.bvh(*s['gum_l']), body=self.sc.body.at(level))
        return self.c[level]


class Bag:
    def __init__(self, sc):
        self.sc = sc
        V0, V1, T, uv, _ = P.original_part(sc, 'cav')
        self.n_orig = len(V0)
        self.ring_orig = ordered_loop(T)
        V0, V1, T, uv = P.subdivide(V0, V1, T, uv)
        self.V0, self.V1, self.T, self.uv = V0, V1, T, uv
        self.A = P.adjacency(len(V0), T)
        self.B = ordered_loop(T)
        self.dist = geodesic(V0, self.A, self.B)
        E = np.unique(np.sort(np.vstack([T[:, [0, 1]], T[:, [1, 2]], T[:, [2, 0]]]), axis=1), axis=0)
        self.ei = np.concatenate([E[:, 0], E[:, 1]])
        self.ej = np.concatenate([E[:, 1], E[:, 0]])
        self.deg = np.maximum(np.bincount(self.ei, minlength=len(V0)), 1)

    def nbr_mean(self, X):
        out = np.zeros_like(X)
        for k in range(X.shape[1]) if X.ndim > 1 else [None]:
            if k is None:
                out = np.bincount(self.ei, weights=X[self.ej], minlength=len(X))
            else:
                out[:, k] = np.bincount(self.ei, weights=X[self.ej, k], minlength=len(X))
        return out / (self.deg[:, None] if X.ndim > 1 else self.deg)


def inside_closed(bv, p):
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


def signed_clear(env_l, p):
    """signed distance (mm, negative = inside) to the lower crown / gum envelope"""
    best = 1e9
    for k in ('teeth_l', 'gum_l'):
        loc, n, _, d = env_l[k].find_nearest(Vector(p))
        s = -1.0 if inside_closed(env_l[k], p) else 1.0
        best = min(best, s * d)
    return best / MM


def find_new_ring(bag, env, levels=(0, 50, 100), margin=RING_MARGIN, maxgeo=6 * MM):
    """B / C: re-define the inner attachment ring on the lip skin. Moves only ring vertices that are not clear of the lower crowns."""
    sc = bag.sc
    b = sc.body
    adj = collections.defaultdict(list)
    for a, bb, c in sc.btris['skin']:
        for u, v in ((a, bb), (bb, c), (c, a)):
            adj[u].append(v)
            adj[v].append(u)
    key = {tuple(np.round(b.base[v] * 1e6).astype(int)): v for v in adj}
    moves = {}
    for vi in bag.ring_orig:
        vid = key.get(tuple(np.round(bag.V0[vi] * 1e6).astype(int)))
        if vid is None:
            continue
        ok = lambda v: min(signed_clear(env.get(L), b.at(L)[v]) for L in levels) >= margin / MM
        if ok(vid):
            continue
        dist = {vid: 0.0}
        h = [(0.0, vid)]
        found = None
        while h and found is None:
            d, v = heapq.heappop(h)
            if d > dist[v]:
                continue
            if d > 0 and ok(v):
                found = (v, d)
                break
            for u in adj[v]:
                nd = d + float(np.linalg.norm(b.base[u] - b.base[v]))
                if nd < maxgeo and nd < dist.get(u, 1e9):
                    dist[u] = nd
                    heapq.heappush(h, (nd, u))
        moves[vi] = found
    return moves


def apply_ring(bag, env, moves):
    """new level-0 / level-100 positions of the boundary vertices; unmoved ones keep the A3 ring"""
    V0, V1 = bag.V0.copy(), bag.V1.copy()
    b = bag.sc.body
    moved = []
    for vi, f in moves.items():
        if f is None:
            continue
        V0[vi], V1[vi] = b.at(0)[f[0]], b.at(100)[f[0]]
        moved.append(vi)
    # subdivision midpoints of boundary edges: mean of the (new) end points projected to the skin
    ring = set(bag.ring_orig)
    for m in bag.B:
        if m < bag.n_orig:
            continue
        ends = [u for u in bag.A[m] if u in ring and u < bag.n_orig]
        if len(ends) == 2 and any(e in moved for e in ends):
            for L, V in ((0, V0), (100, V1)):
                p = (V[ends[0]] + V[ends[1]]) / 2
                loc = env.get(L)['skin'].find_nearest(Vector(p))[0]
                V[m] = np.array(loc)
    return V0, V1, moved


# ---------------------------------------------------------------- required displacement (03-A rule), per level
def required(bag, V, N, level, env, cap):
    D = env.get(level)['dent']
    allp = np.vstack([D['Upper'], D['Lower']])
    req = np.zeros((len(V), 3))
    for i, p in enumerate(V):
        n = N[i]
        if abs(n[0]) >= 0.45 * abs(n[2]) and abs(p[0]) > 8 * MM:
            s = np.sign(p[0])
            m = (np.abs(allp[:, 1] - p[1]) < 3 * MM) & (np.abs(allp[:, 2] - p[2]) < 3 * MM) & (allp[:, 0] * s > 0)
            if m.any():
                r = min(np.abs(allp[m, 0]).max() + CLEAR_LAT * MM, cap[i])
                req[i, 0] = s * max(0.0, r - abs(p[0]))
        if abs(n[1]) >= 0.6 and abs(p[0]) < 14 * MM and p[1] < -0.055:                       # labial front wall (between lip and incisors / canines)
            m = (np.abs(allp[:, 0] - p[0]) < 2.5 * MM) & (np.abs(allp[:, 2] - p[2]) < 2.5 * MM) & (allp[:, 1] < -0.055)
            if m.any():
                lim_ = allp[m, 1].min() - CLEAR_LAT * MM
                if p[1] > lim_:
                    req[i, 1] = lim_ - p[1]
        if abs(n[2]) >= 0.45 * abs(n[0]):
            up = p[2] > C.Z0
            Pt = D['Upper' if up else 'Lower']
            m = (np.abs(Pt[:, 1] - p[1]) < 2.5 * MM) & (np.abs(Pt[:, 0] - p[0]) < 2.5 * MM)
            if m.any():
                if up:
                    req[i, 2] = max(0.0, Pt[m, 2].max() + CLEAR_VERT * MM - p[2])
                else:
                    req[i, 2] = -max(0.0, p[2] - (Pt[m, 2].min() - CLEAR_VERT * MM))
    return req


def skin_cap(V, env_l, cheek_min=CHEEK_MIN * MM):
    cap = np.full(len(V), 1.0)
    for i, p in enumerate(V):
        s = 1.0 if p[0] >= 0 else -1.0
        hit = env_l['skin'].ray_cast(Vector((s * 0.12, p[1], p[2])), Vector((-s, 0, 0)), 0.2)
        if hit[0] is not None:
            cap[i] = abs(hit[0].x) - cheek_min
    return cap


def smooth_max(bag, req, passes=30):
    d = req.copy()
    for _ in range(passes):
        avg = bag.nbr_mean(d)
        d = np.where(np.abs(req) > np.abs(avg), req, avg)
    return d


def skin_guard(bag, V, d, env_l):
    scale = np.ones(len(V))
    for i in range(len(V)):
        L_ = float(np.linalg.norm(d[i]))
        if L_ < 1e-7:
            continue
        hit = env_l['skin'].ray_cast(Vector(V[i]), Vector(d[i] / L_), L_ + 0.5 * MM)
        if hit[0] is not None:
            scale[i] = min(scale[i], max(0.0, hit[3] - 0.5 * MM) / L_)
    for _ in range(6):
        scale = np.minimum(scale, bag.nbr_mean(scale))
    return d * scale[:, None], int((scale < 1).sum())


def normals(V, T):
    return P.vertex_normals(V, T)


# ---------------------------------------------------------------- candidate construction
def union_push(bag, env, V0, V1, ramp_mm=2.5):
    """03-A rule: one displacement = union of the A0 / A100 requirements, applied to both ends"""
    N = normals(V0, bag.T)
    ramp = P.smooth01(bag.dist / (ramp_mm * MM))
    reqs = []
    for L, V in ((0, V0), (100, V1)):
        cap = skin_cap(V, env.get(L))
        reqs.append(required(bag, V, N, L, env, cap))
    req = np.where(np.abs(reqs[0]) > np.abs(reqs[1]), reqs[0], reqs[1])
    d = smooth_max(bag, req) * ramp[:, None]
    lim = 0
    for L, V in ((0, V0), (100, V1)):
        d, n = skin_guard(bag, V, d, env.get(L))
        lim = max(lim, n)
    return d, lim


def flip_pass(bag, V0, V1, T, max_geo=5 * MM, rounds=3):
    """A: local re-wiring - flip interior edges near the ring when both levels get better minimum angles and keep orientation"""
    T = T.copy()

    def minang(P3):
        a = np.linalg.norm(P3[1] - P3[2])
        b_ = np.linalg.norm(P3[0] - P3[2])
        c = np.linalg.norm(P3[0] - P3[1])
        if min(a, b_, c) < 1e-9:
            return 0.0
        cs = [(b_ * b_ + c * c - a * a) / (2 * b_ * c), (a * a + c * c - b_ * b_) / (2 * a * c), (a * a + b_ * b_ - c * c) / (2 * a * b_)]
        return float(np.arccos(np.clip(max(cs), -1, 1)))
    flips = 0
    for _ in range(rounds):
        em = collections.defaultdict(list)
        for ti, t in enumerate(T):
            for k in range(3):
                a, b_ = t[k], t[(k + 1) % 3]
                em[(min(a, b_), max(a, b_))].append((ti, t[(k + 2) % 3]))
        changed = 0
        used = set()
        for (a, b_), lst in em.items():
            if len(lst) != 2 or bag.dist[a] > max_geo or bag.dist[b_] > max_geo or bag.dist[a] < 1e-9 and bag.dist[b_] < 1e-9:
                continue
            (t1, c), (t2, d) = lst
            if t1 in used or t2 in used or c == d:
                continue
            if (min(c, d), max(c, d)) in em:
                continue
            good = True
            gain = 0.0
            for V in (V0, V1):
                n_old = [np.cross(V[T[t][1]] - V[T[t][0]], V[T[t][2]] - V[T[t][0]]) for t in (t1, t2)]
                new1 = (c, d, b_) if True else None
                # keep the winding of the original two triangles: (a,b,c),(b,a,d) style
                tri_a = [x for x in T[t1]]
                ia = tri_a.index(a)
                if tri_a[(ia + 1) % 3] == b_:
                    nt1, nt2 = (a, d, c), (d, b_, c)
                else:
                    nt1, nt2 = (a, c, d), (c, b_, d)
                nn = [np.cross(V[nt[1]] - V[nt[0]], V[nt[2]] - V[nt[0]]) for nt in (nt1, nt2)]
                ref = n_old[0] + n_old[1]
                if any(np.dot(x, ref) <= 0 for x in nn):
                    good = False
                    break
                old_q = min(minang(V[T[t1]]), minang(V[T[t2]]))
                new_q = min(minang(V[list(nt1)]), minang(V[list(nt2)]))
                gain += new_q - old_q
                if new_q < old_q - 1e-6:
                    good = False
                    break
            if good and gain > 1e-3:
                T[t1], T[t2] = nt1, nt2
                used |= {t1, t2}
                changed += 1
        flips += changed
        if not changed:
            break
    return T, flips


def lipschitz_rise(bag, h, slope, iters=80):
    """h_i >= h_j - slope * |ij| : the influence of a needy vertex spreads outwards with a bounded gradient (no spikes)"""
    h = h.copy()
    el = np.linalg.norm(bag.V0[bag.ei] - bag.V0[bag.ej], axis=1)
    for _ in range(iters):
        before = h.copy()
        np.maximum.at(h, bag.ei, h[bag.ej] - slope[bag.ei] * el)
        if np.allclose(before, h, atol=1e-9):
            break
    return h


def zone_slopes(bag, V, scale=1.0):
    """per vertex maximum gradient of the push field: gentle at the lip corners (transition), free in the cheek, default in the vestibule"""
    s = np.full(len(V), 0.35)
    corner = (np.abs(V[:, 0]) > 8 * MM) & (V[:, 1] < -0.055)
    cheek = (np.abs(V[:, 0]) > 12 * MM) & (V[:, 1] >= -0.055)
    s[corner] = 0.25
    s[cheek] = 0.6
    return s * scale


def inflate_C(bag, env, V0, V1, seam_ramp=0.35, slope_scale=1.0, closure_dist=3.0, cheek_min_mm=2.5):
    """C: motion-coherent inflation. The requirement is converted to a scalar push h along the local tissue normal of each end (so the push
    rotates with the tissue instead of being a fixed vector), shared by both ends, spread with a bounded gradient, never applied to the ring
    (h = 0 there, growing at most seam_ramp per mm of surface distance), and closed by a penetration loop that raises h only where a crown
    is still hit."""
    reqs, Ns = [], []
    for L, V in ((0, V0), (100, V1)):
        N = normals(V, bag.T)
        cap = skin_cap(V, env.get(L), cheek_min_mm * MM)
        r = required(bag, V, N, L, env, cap)
        sgn = 1.0 if np.einsum('ij,ij->i', N, V - V.mean(0)).sum() >= 0 else -1.0
        h = np.zeros(len(V))
        for i in range(len(V)):
            n_r = float(np.linalg.norm(r[i]))
            if n_r < 1e-9:
                continue
            c_ = float(np.dot(N[i] * sgn, r[i] / n_r))
            h[i] = n_r / max(c_, 0.35)
        reqs.append((h, None))
    h = np.maximum(reqs[0][0], reqs[1][0])
    slope = zone_slopes(bag, V0, slope_scale)
    ramp_cap = seam_ramp * bag.dist
    h = np.minimum(lipschitz_rise(bag, h, slope), ramp_cap)
    h[bag.B] = 0.0
    U = []
    for V in (V0, V1):                                           # one consistent direction field: the outward tissue normal of each end
        Nn = normals(V, bag.T)
        cen = V.mean(0)
        sgn = 1.0 if np.einsum('ij,ij->i', Nn, V - cen).sum() >= 0 else -1.0
        U.append(Nn * sgn)
    info = {}
    for it in range(8):
        E0, E1 = V0 + U[0] * h[:, None], V1 + U[1] * h[:, None]
        E0, E1 = guard_both(bag, env, V0, V1, E0, E1)
        tris_hit = set()
        for L, E in ((0, E0), (100, E1)):
            own = C.bvh(E, bag.T)
            for k, bb in env.get(L)['crown'].items():
                tris_hit |= {i for i, _ in own.overlap(bb)}
        far = [t for t in tris_hit if bag.dist[bag.T[t]].min() > closure_dist * MM]
        info['closure_round_%d_far_hits' % it] = len(far)
        if not far:
            break
        add = np.zeros(len(h))
        for t in far:
            add[bag.T[t]] = 0.3 * MM
        h = np.minimum(lipschitz_rise(bag, h + add, slope), ramp_cap + 0.3 * MM * (it + 1) * 0 + 1e9)
        h = np.minimum(h, ramp_cap)
        h[bag.B] = 0.0
    return E0, E1, info


def N_fallback(bag, V):
    return normals(V, bag.T)


def guard_both(bag, env, V0, V1, E0, E1):
    """a push may not reach the outer skin (kept CHEEK_MIN away): scale it back along the line from the rest position"""
    out = []
    for L, V, E in ((0, V0, E0), (100, V1, E1)):
        d = E - V
        d, _ = skin_guard(bag, V, d, env.get(L))
        out.append(V + d)
    return out


def repair_ring(bag, env, margin=0.6 * MM, levels=(0, 100)):
    """HYPOTHETICAL A3 local repair, isolated in memory: move the ring vertices that are not clear of the lower crowns out along the nearest crown surface
    normal until they have `margin` clearance (each end by its own deficit), smoothed along the ring. Returns the spec of what would have to be repaired."""
    out = []
    spec = {}
    ring = [v for v in bag.B if v < bag.n_orig]
    for L, V in ((0, bag.V0), (100, bag.V1)):
        env_l = env.get(L)
        W = V.copy()
        disp = {}
        for vi in ring:
            p = V[vi]
            best = None
            for k in ('teeth_l', 'gum_l'):
                loc, n, _, d = env_l[k].find_nearest(Vector(p))
                ins = inside_closed(env_l[k], p)
                sd = -d if ins else d
                out_dir = (np.array(loc) - p) if ins else (p - np.array(loc))          # always from the crown surface towards the free side
                if best is None or sd < best[0]:
                    best = (sd, out_dir / max(np.linalg.norm(out_dir), 1e-12))
            deficit = margin - best[0]
            if deficit > 0:
                disp[vi] = best[1] * deficit
        # smooth along the loop (max-preserving), then apply
        loop = bag.B
        pos = {v: i for i, v in enumerate(loop)}
        arr = np.zeros((len(loop), 3))
        for v, d in disp.items():
            arr[pos[v]] = d
        base = arr.copy()
        for _ in range(3):
            sm = (np.roll(arr, 1, 0) + np.roll(arr, -1, 0) + arr) / 3
            arr = np.where(np.linalg.norm(base, axis=1)[:, None] > np.linalg.norm(sm, axis=1)[:, None], base, sm)
        for i, v in enumerate(loop):
            W[v] = V[v] + arr[i]
        mags = np.linalg.norm(arr, axis=1)
        idx = np.where(mags > 1e-7)[0]
        spec['A%d' % L] = dict(vertices=len(idx), max_mm=round(float(mags.max() / MM), 2),
                              x_range_mm=[round(float(V[[loop[i] for i in idx], 0].min() / MM), 1), round(float(V[[loop[i] for i in idx], 0].max() / MM), 1)] if len(idx) else None,
                              mean_dir=np.round(arr[idx].mean(0) / max(np.linalg.norm(arr[idx].mean(0)), 1e-12), 2).tolist() if len(idx) else None)
        out.append(W)
    return out[0], out[1], spec


def build(sc, env, mode, repaired=False, **kw):
    bag = Bag(sc)
    V0, V1 = bag.V0.copy(), bag.V1.copy()
    info = {'mode': mode}
    if repaired:
        V0, V1, spec = repair_ring(bag, env)
        info['hypothetical_A3_ring_repair'] = spec
        bag.V0, bag.V1 = V0.copy(), V1.copy()
    T = bag.T
    if mode == 'A':
        d, lim = union_push(bag, env, V0, V1, 2.5)
        E0, E1 = V0 + d, V1 + d
        info.update(limited_by_skin_guard=lim, max_push_mm=round(float(np.linalg.norm(d, axis=1).max() / MM), 2))
        T, fl = flip_pass(bag, E0, E1, T)
        info['edge_flips'] = fl
    elif mode == 'B':
        SEAM = 2.5 * MM
        N = normals(V0, bag.T)
        reqs = []
        for L, V in ((0, V0), (100, V1)):
            reqs.append(required(bag, V, N, L, env, skin_cap(V, env.get(L))))
        req = np.where(np.abs(reqs[0]) > np.abs(reqs[1]), reqs[0], reqs[1])
        d = smooth_max(bag, req) * P.smooth01((bag.dist - SEAM) / (1.0 * MM))[:, None]     # frozen seam strip, then a 1 mm ramp
        for L, V in ((0, V0), (100, V1)):
            d, lim = skin_guard(bag, V, d, env.get(L))
        E0, E1 = V0 + d, V1 + d
        info.update(seam_strip_mm=2.5, max_push_mm=round(float(np.linalg.norm(d, axis=1).max() / MM), 2))
    elif mode == 'C':
        E0, E1, st = inflate_C(bag, env, V0, V1, **kw)
        info.update(st)
        info['max_push_mm'] = round(float(max(np.linalg.norm(E0 - V0, axis=1).max(), np.linalg.norm(E1 - V1, axis=1).max()) / MM), 2)
    return dict(V0=E0, V1=E1, T=T, uv=bag.uv, junction=bag.B, ownership='transition', info=info, bag=bag)


# ---------------------------------------------------------------- evaluation
def inside_skin(bv, p):
    votes = 0
    for d in ((1, 0.013, 0.007), (0.011, 1, 0.017), (0.005, 0.019, 1)):
        n, o = 0, Vector(p)
        dv = Vector(d).normalized()
        for _ in range(40):
            h = bv.ray_cast(o, dv, 0.5)
            if h[0] is None:
                break
            n += 1
            o = h[0] + dv * 1e-6
        votes += n % 2
    return votes >= 2


def tri_normals(V, T):
    P3 = V[T]
    n = np.cross(P3[:, 1] - P3[:, 0], P3[:, 2] - P3[:, 0])
    return n, np.linalg.norm(n, axis=1)


def evaluate(cand, env, level, ref_T=None, V_override=None, e_override=None, ref0=None):
    """metrics of a lining candidate at one Mouth_A level (linear shape key). Penetration is split into: ring zone (<2.5 mm from the boundary) / elsewhere."""
    V = (cand['V0'] * (1 - level / 100.0) + cand['V1'] * level / 100.0) if V_override is None else V_override
    T = cand['T']
    bag = cand['bag']
    e = e_override if e_override is not None else env.get(level)
    own = C.bvh(V, T)
    cen = V[T].mean(1)
    Bv = V[cand['junction']]
    nearb = np.array([np.min(((Bv - c) ** 2).sum(1)) < (4.0 * MM) ** 2 for c in cen])
    R = {'pen': {}}
    tot_ring = tot_other = 0
    pts = []
    for k, bb in e['crown'].items():
        tris = sorted({i for i, _ in own.overlap(bb)})
        if tris:
            r_ = int(nearb[tris].sum())
            R['pen'][k] = dict(ring_zone=r_, other=len(tris) - r_)
            tot_ring += r_
            tot_other += len(tris) - r_
            pts += [(k, (cen[i] / MM).round(2).tolist(), bool(nearb[i])) for i in tris]
    # A3-forced: the penetrated triangle sits inside the lip tissue volume of the frozen A3 skin (or within 0.6 mm of its surface), i.e. the crown itself
    # is embedded in A3 skin there; no lining placed between crown and lip can avoid it without an A3 repair
    forced = 0
    keep = []
    for k, p_, near in pts:
        if near:
            keep.append((k, p_, near, 'ring'))
            continue
        q = np.array(p_) * MM
        sk_d = e['skin'].find_nearest(Vector(q))[3]
        ins = inside_skin(e['skin'], q)
        if ins or sk_d < 0.6 * MM:
            forced += 1
            keep.append((k, p_, near, 'a3_forced'))
        else:
            keep.append((k, p_, near, 'unforced'))
    R['pen_ring_zone'], R['pen_other'], R['pen_points'] = tot_ring, tot_other, keep[:400]
    R['pen_other_a3_forced'] = forced
    R['pen_other_unforced'] = tot_other - forced
    # outer skin: crossings away from the ring, poke through laterally
    tris = sorted({i for i, _ in own.overlap(e['skin'])})
    R['skin_cross_other'] = int((~nearb[tris]).sum()) if tris else 0
    Vu = V[np.unique(T)]
    n_out, worst = 0, 0.0
    for p in Vu:
        s = 1.0 if p[0] >= 0 else -1.0
        h = e['skin'].ray_cast(Vector((s * 0.15, p[1], p[2])), Vector((-s, 0, 0)), 0.3)
        if h[0] is not None:
            dd = abs(p[0]) - abs(h[0].x)
            if dd > 0.05 * MM:
                n_out += 1
                worst = max(worst, dd)
    R['outside_skin_vertices'], R['outside_skin_max_mm'] = n_out, round(worst / MM, 3)
    # flips / stretch against the candidate's own A=0 and against the original bag orientation at this level
    a, la = tri_normals(V, T)
    V0c = cand['V0'] if ref0 is None else ref0
    b, lb = tri_normals(V0c, T)
    ok = lb > 1e-10
    R['flipped_vs_A0'] = int(((np.einsum('ij,ij->i', a, b) < 0) & ok).sum())
    Vo = bag.V0 * (1 - level / 100.0) + bag.V1 * level / 100.0
    c_, lc = tri_normals(Vo, bag.T)
    R['flipped_vs_original_bag'] = int(((np.einsum('ij,ij->i', a, c_) < 0) & (lc > 1e-10)).sum()) if len(T) == len(bag.T) else None
    E = np.unique(np.sort(np.vstack([T[:, [0, 1]], T[:, [1, 2]], T[:, [2, 0]]]), axis=1), axis=0)
    l0 = np.linalg.norm(V0c[E[:, 0]] - V0c[E[:, 1]], axis=1)
    l1 = np.linalg.norm(V[E[:, 0]] - V[E[:, 1]], axis=1)
    m = l0 > 0.25 * MM
    q = l1[m] / l0[m]
    R['edge_ratio_max'], R['edge_ratio_min'] = round(float(q.max()), 3), round(float(q.min()), 3)
    R['edges_over_2x'] = int((q > 2).sum())
    # boundary continuity: distance of the boundary vertices to the lip skin surface at this level
    R['boundary_to_skin_mm'] = round(float(max(e['skin'].find_nearest(Vector(p))[3] for p in Bv) / MM), 4)
    return R
