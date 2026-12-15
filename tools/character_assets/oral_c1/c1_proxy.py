# Very low complexity spatial proxies (03-A). Pure geometry, built in memory from the frozen asset; nothing frozen is modified.
# Each part: V0 (A=0), V1 (A=100), T, uv. Level interpolation is linear, exactly like the frozen Mouth_A shape keys.
import numpy as np, json, math, collections
import c1_common as C
from mathutils import Vector

MM = 0.001
CLEAR_LAT = 1.2      # mm, lining to crown / visible gingiva
CLEAR_VERT = 0.6
CHEEK_MIN = 2.5      # mm, minimum thickness kept to the outer skin
LAP = 0.6            # mm, hidden overlap into the gum base (design lap)
BASE_Q = (4, 5, 6)   # gum loop points that are the attachment base (interface.json)
_CACHE = {}


def smooth01(t):
    t = np.clip(t, 0, 1)
    return t * t * (3 - 2 * t)


def jaw_rigid():
    d = json.load(open(C.INTERFACE, encoding='utf-8'))['objects']['Suiyue_Gum_Lower']['mouth_A_rigid']
    R = np.array(d['rotation'])
    a, b = np.array(d['pivot_from_mm']) * MM, np.array(d['pivot_to_mm']) * MM
    return lambda P: (P - a) @ R.T + b


def interface_curves():
    d = json.load(open(C.INTERFACE, encoding='utf-8'))['objects']
    return {j: {k: np.array(v) * MM for k, v in d[f'Suiyue_Gum_{j}']['boundaries_mm'].items()} for j in ('Upper', 'Lower')}


def gum_zones(sc, jaw):
    """gum vertex mask: True = visible gingiva (not the attachment base)"""
    m = sc.oral[f'Suiyue_Gum_{jaw}']
    n = len(m.base)
    q = np.arange(n) % 12
    vis = ~np.isin(q, BASE_Q)
    vis[n - 2:] = False
    return vis


def dental_points(sc, level):
    out = {}
    for jaw in ('Upper', 'Lower'):
        t = sc.oral[f'Suiyue_Teeth_{jaw}'].at(level)
        g = sc.oral[f'Suiyue_Gum_{jaw}'].at(level)
        out[jaw] = np.vstack([t, g[gum_zones(sc, jaw)]])
    return out


def subdivide(V0, V1, T, uv):
    mid = {}
    V0, V1, uv = list(V0), list(V1), list(uv)

    def m(a, b):
        k = (min(a, b), max(a, b))
        if k not in mid:
            mid[k] = len(V0)
            V0.append((V0[a] + V0[b]) / 2)
            V1.append((V1[a] + V1[b]) / 2)
            uv.append((uv[a] + uv[b]) / 2)
        return mid[k]
    T2 = []
    for a, b, c in T:
        ab, bc, ca = m(a, b), m(b, c), m(c, a)
        T2 += [(a, ab, ca), (ab, b, bc), (ca, bc, c), (ab, bc, ca)]
    return np.array(V0), np.array(V1), np.array(T2), np.array(uv)


def original_part(sc, cls):
    """welded copy of the original 'cav' or 'tongue' faces with per-vertex uv and both Mouth_A ends"""
    b = sc.body
    me = sc.objs['Suiyue_Body'].data
    uvd = me.uv_layers.active.data
    W, V0, V1, uv, T, seen = {}, [], [], [], [], set()
    dup = 0
    for i in sc.head:
        if sc.cls[i] != cls:
            continue
        p = me.polygons[i]
        ids = []
        for li in p.loop_indices:
            v = me.loops[li].vertex_index
            k = tuple(np.round(b.base[v] * 1e6).astype(int))
            if k not in W:
                W[k] = len(V0)
                V0.append(b.base[v])
                V1.append(b.base[v] + b.a[v])
                uv.append(np.array(uvd[li].uv))
            ids.append(W[k])
        for j in range(1, len(ids) - 1):
            t = (ids[0], ids[j], ids[j + 1])
            if len(set(t)) < 3:
                continue
            if tuple(sorted(t)) in seen:
                dup += 1
                continue
            seen.add(tuple(sorted(t)))
            T.append(t)
    return np.array(V0), np.array(V1), np.array(T), np.array(uv), dup


def adjacency(n, T):
    A = [set() for _ in range(n)]
    for a, b, c in T:
        A[a] |= {b, c}
        A[b] |= {a, c}
        A[c] |= {a, b}
    return A


def junction_vertices(T):
    ec = collections.Counter()
    for a, b, c in T:
        for e in ((a, b), (b, c), (c, a)):
            ec[tuple(sorted(e))] += 1
    return sorted({v for e, n in ec.items() if n == 1 for v in e})


def vertex_normals(V, T):
    N = np.zeros_like(V)
    fn = np.cross(V[T[:, 1]] - V[T[:, 0]], V[T[:, 2]] - V[T[:, 0]])
    for k in range(3):
        np.add.at(N, T[:, k], fn)
    return N / np.maximum(np.linalg.norm(N, axis=1)[:, None], 1e-12)


def build_lining(sc):
    """Vestibule proxy = the original oral bag, subdivided once and pushed outward where it cuts through crowns / visible gingiva.
    The junction ring to the perioral skin is kept exactly."""
    V0, V1, T, uv, dup = original_part(sc, 'cav')
    fixed = junction_vertices(T)
    ring_pos = V0[fixed].copy()
    V0, V1, T, uv = subdivide(V0, V1, T, uv)
    A = adjacency(len(V0), T)
    jv = junction_vertices(T)
    # geodesic distance from the junction ring -> ramp
    dist = np.full(len(V0), 1e9)
    dist[jv] = 0
    import heapq
    h = [(0.0, v) for v in jv]
    while h:
        d, v = heapq.heappop(h)
        if d > dist[v]:
            continue
        for u in A[v]:
            nd = d + np.linalg.norm(V0[u] - V0[v])
            if nd < dist[u]:
                dist[u] = nd
                heapq.heappush(h, (nd, u))
    ramp = smooth01(dist / (2.5 * MM))
    N = vertex_normals(V0, T)
    # outer skin half width (rays from far outside inwards)
    bv = C.bvh(sc.body.base, sc.btris['skin'])
    cap = np.full(len(V0), 1.0)
    for i, p in enumerate(V0):
        s = 1.0 if p[0] >= 0 else -1.0
        hit = bv.ray_cast(Vector((s * 0.12, p[1], p[2])), Vector((-s, 0, 0)), 0.2)
        if hit[0] is not None:
            cap[i] = abs(hit[0].x) - CHEEK_MIN * MM
    reqs, guards = [], []
    for lv, V in ((0, V0), (100, V1)):
        D = dental_points(sc, lv)
        allp = np.vstack([D['Upper'], D['Lower']])
        req = np.zeros((len(V), 3))
        for i, p in enumerate(V):
            n = N[i]
            if abs(n[0]) >= 0.45 * abs(n[2]) and abs(p[0]) > 8 * MM:           # lateral wall
                s = np.sign(p[0])
                m = (np.abs(allp[:, 1] - p[1]) < 3 * MM) & (np.abs(allp[:, 2] - p[2]) < 3 * MM) & (allp[:, 0] * s > 0)
                if m.any():
                    r = min(np.abs(allp[m, 0]).max() + CLEAR_LAT * MM, cap[i])
                    req[i, 0] = s * max(0.0, r - abs(p[0]))
            if abs(n[2]) >= 0.45 * abs(n[0]):                                    # roof / floor
                up = p[2] > C.Z0
                P = D['Upper' if up else 'Lower']
                m = (np.abs(P[:, 1] - p[1]) < 2.5 * MM) & (np.abs(P[:, 0] - p[0]) < 2.5 * MM)
                if m.any():
                    if up:
                        req[i, 2] = max(0.0, P[m, 2].max() + CLEAR_VERT * MM - p[2])
                    else:
                        req[i, 2] = -max(0.0, p[2] - (P[m, 2].min() - CLEAR_VERT * MM))
        reqs.append(req)
    req = np.where(np.abs(reqs[0]) > np.abs(reqs[1]), reqs[0], reqs[1])      # union of both ends
    if True:
        V = V0
        d = req.copy()
        for _ in range(30):
            avg = np.array([d[list(A[i])].mean(0) if A[i] else d[i] for i in range(len(V))])
            d = np.where(np.abs(req) > np.abs(avg), req, avg)
        d *= ramp[:, None]
        scale = np.ones(len(V0))                                                 # hard guard: never push through skin / perioral lining
        for lv, Vx in ((0, V0), (100, V1)):
            sk = C.bvh(sc.body.at(lv), sc.btris['skin'])
            for i in range(len(Vx)):
                L_ = float(np.linalg.norm(d[i]))
                if L_ < 1e-7:
                    continue
                hit = sk.ray_cast(Vector(Vx[i]), Vector(d[i] / L_), L_ + 0.5 * MM)
                if hit[0] is not None:
                    scale[i] = min(scale[i], max(0.0, hit[3] - 0.5 * MM) / L_)
        limited = int((scale < 1).sum())
        for _ in range(6):
            scale = np.minimum(scale, np.array([scale[list(A[i])].mean() if A[i] else scale[i] for i in range(len(V0))]))
        d *= scale[:, None]
    ends = [V0 + d, V1 + d]

    def nrm(V):
        n = np.cross(V[T[:, 1]] - V[T[:, 0]], V[T[:, 2]] - V[T[:, 0]])
        return n
    stats = dict(max_push_mm=round(float(np.linalg.norm(d, axis=1).max() / MM), 2), limited_by_skin_guard=limited,
                 flipped_vs_original_A0=int((np.einsum('ij,ij->i', nrm(ends[0]), nrm(V0)) < 0).sum()),
                 flipped_vs_original_A100=int((np.einsum('ij,ij->i', nrm(ends[1]), nrm(V1)) < 0).sum()))
    return dict(V0=ends[0], V1=ends[1], T=T, uv=uv, ownership='transition', stats=stats, junction=jv,
                junction_ref=(V0[jv], V1[jv]), duplicate_faces_removed=dup, original_ring_verts=len(fixed))


def grid_tris(nu, nv, flip=False):
    T = []
    for i in range(nu - 1):
        for j in range(nv - 1):
            a, b, c, d = i * nv + j, (i + 1) * nv + j, (i + 1) * nv + j + 1, i * nv + j + 1
            T += [(a, b, c), (a, c, d)]
    T = np.array(T)
    return T[:, ::-1] if flip else T


def resample(curve, y):
    """point of a half-arch curve (ordered front->back) at depth y"""
    return np.array([np.interp(y, curve[:, 1], curve[:, k]) for k in range(3)])


def half_arches(curve):
    mid = len(curve) // 2
    a, b = curve[:mid + 1], curve[mid:]
    R, L = (a, b) if a[:, 0].mean() < 0 else (b, a)
    order = lambda c: c[np.argsort(c[:, 1])]
    return order(R), order(L)


def vault(curve, ys, z_mid, nv=17, outward=LAP, up=True):
    """surface spanning the two half arches of a lingual base curve; z_mid(y) = midline height"""
    R, L = half_arches(curve)
    P = []
    for y in ys:
        pr, pl = resample(R, y), resample(L, y)
        for j in range(nv):
            t = j / (nv - 1)
            base = pr * (1 - t) + pl * t
            w = math.sin(math.pi * t) ** 0.7
            p = base.copy()
            p[0] += (-1 if t < 0.5 else 1) * outward * MM * (1 - w)
            p[2] += (z_mid(y) - base[2]) * w + (1 if up else -1) * 0.25 * MM * (1 - w)
            P.append(p)
    return np.array(P), len(ys), nv


def build_full(sc, lining):
    rig = jaw_rigid()
    cur = interface_curves()
    parts = {}
    up = cur['Upper']['inner_floor_q4']
    y_front = float(up[:, 1].min()) + 0.8 * MM
    y_hard = float(up[:, 1].max()) - 0.5 * MM
    # ---- hard palate (fixed)
    ys = np.linspace(y_front, y_hard, 13)
    z_roof = lambda y: np.interp(y, [y_front, y_front + 6 * MM, y_front + 13 * MM, y_hard], [C.Z0 + 9.6 * MM, C.Z0 + 11.6 * MM, C.Z0 + 13.0 * MM, C.Z0 + 12.4 * MM])
    P, nu, nv = vault(up, ys, z_roof)
    parts['p_palate'] = dict(V0=P, V1=P.copy(), T=grid_tris(nu, nv), ownership='fixed')
    # ---- soft palate (independent; not animated this round)
    back_edge = P[-nv:]
    y_soft = y_hard + 9 * MM
    S = []
    for i in range(7):
        t = i / 6
        for j in range(nv):
            u = j / (nv - 1)
            p = back_edge[j].copy()
            p[1] += (y_soft - y_hard) * t
            p[0] *= 1 - 0.28 * t
            w = math.sin(math.pi * u) ** 0.7
            target = C.Z0 + (6.0 * w + 2.0 * (1 - w)) * MM
            p[2] = p[2] * (1 - t * t) + target * t * t
            S.append(p)
    S = np.array(S)
    parts['p_soft'] = dict(V0=S, V1=S.copy(), T=grid_tris(7, nv), ownership='independent')
    # ---- tongue (independent organ; authoring follow of the jaw)
    lo_pts = dental_points(sc, 0)['Lower']
    y_tip = float(cur['Lower']['inner_floor_q4'][:, 1].min()) + 1.6 * MM
    y_back = y_soft - 2.5 * MM
    NS, NR = 19, 24
    prof = lambda s, xs, vs: float(np.interp(s, xs, vs))
    G, weights = [], []
    for i in range(NS):
        s = i / (NS - 1)
        y = y_tip + (y_back - y_tip) * s
        hw = prof(s, [0, .08, .2, .45, .75, .92, 1], [1.0, 6.0, 9.5, 12.8, 12.0, 8.0, 2.0]) * MM
        near = lo_pts[(np.abs(lo_pts[:, 1] - y) < 2 * MM) & (np.abs(lo_pts[:, 2] - (C.Z0 - 3 * MM)) < 4 * MM)]
        if len(near):
            hw = min(hw, max(1.0 * MM, float(np.abs(near[:, 0]).min()) - 0.8 * MM))
        zt = C.Z0 + prof(s, [0, .08, .2, .5, .75, .92, 1], [-2.5, -1.0, 1.0, 4.0, 3.2, 0.0, -3.0]) * MM
        zb = C.Z0 + prof(s, [0, .08, .2, .5, .75, .92, 1], [-3.2, -5.0, -7.5, -10.0, -10.5, -8.5, -4.5]) * MM
        for j in range(NR):
            th = 2 * math.pi * j / NR
            c, sn = math.cos(th), math.sin(th)
            x = hw * math.copysign(abs(c) ** 0.8, c)
            z = (zt + zb) / 2 + (zt - zb) / 2 * math.copysign(abs(sn) ** 0.8, sn)
            if sn > 0:
                z -= 0.7 * MM * math.exp(-(x / (1.8 * MM)) ** 2) * math.sin(math.pi * s)   # median groove
            G.append((x, y, z))
            weights.append(prof(s, [0, .35, 1], [1.0, 0.85, 0.35]))
    G = np.array(G)
    T = []
    for i in range(NS - 1):
        for j in range(NR):
            a, b = i * NR + j, i * NR + (j + 1) % NR
            c, d = a + NR, b + NR
            T += [(a, c, d), (a, d, b)]
    n0 = len(G)
    G = np.vstack([G, G[:NR].mean(0), G[-NR:].mean(0)])
    for j in range(NR):
        T.append((n0, j, (j + 1) % NR))
        T.append((n0 + 1, (NS - 1) * NR + (j + 1) % NR, (NS - 1) * NR + j))
    weights = np.array(weights + [1.0, 0.35])
    T = np.array(T)
    P3 = G[T]
    if np.einsum('ij,ij->i', np.cross(P3[:, 1] - P3[:, 0], P3[:, 2] - P3[:, 0]), P3.mean(1) - G.mean(0)).sum() < 0:
        T = T[:, ::-1]
    G1 = G + (rig(G) - G) * weights[:, None]
    parts['p_tongue'] = dict(V0=G, V1=G1, T=T, ownership='independent')
    # ---- mouth floor (jaw attached in front, transition towards the back)
    lo = cur['Lower']['inner_floor_q4']
    yf = float(lo[:, 1].min()) + 0.8 * MM
    yb = float(lo[:, 1].max()) - 0.5 * MM
    ys = np.linspace(yf, yb, 11)
    z_floor = lambda y: np.interp(y, [yf, yf + 5 * MM, yb], [C.Z0 - 9.0 * MM, C.Z0 - 11.5 * MM, C.Z0 - 11.5 * MM])
    F, nu, nv2 = vault(lo, ys, z_floor, up=False)
    wf = np.repeat(np.interp(ys, [yf, yb - 8 * MM, yb], [1.0, 1.0, 0.8]), nv2)
    ext = []                                                                     # extension to the port, transition weight
    last = F[-nv2:]
    for t in (0.5, 1.0):
        p = last.copy()
        p[:, 1] += (y_back - yb) * t
        p[:, 0] *= 1 - 0.2 * t
        ext.append(p)
    F = np.vstack([F] + ext)
    gm = sc.oral['Suiyue_Gum_Lower']
    gbv = C.bvh(gm.base, C.tris(gm.faces))
    for i in range(nu):                                                          # seam vertices: 0.3 mm inside the gum base (design lap)
        for j in (0, nv2 - 1):
            loc, n_, _, _ = gbv.find_nearest(Vector(F[i * nv2 + j]))
            F[i * nv2 + j] = np.array(loc) - np.array(n_) * 0.3 * MM
    wf = np.concatenate([wf, np.full(nv2, 0.55), np.full(nv2, 0.3)])
    for i in range(nu):
        wf[i * nv2] = wf[i * nv2 + nv2 - 1] = 1.0
    F1 = F + (rig(F) - F) * wf[:, None]
    inside = np.array([0.0, -0.055, C.Z0 - 4 * MM])
    shift = np.zeros_like(F)                                                     # keep the floor behind the chin / lower lip skin
    for lv, Fx in ((0, F), (100, F1)):
        sk = C.bvh(sc.body.at(lv), sc.btris['skin'])
        for i, p in enumerate(Fx):
            d_ = p - inside
            L_ = float(np.linalg.norm(d_))
            hit = sk.ray_cast(Vector(inside), Vector(d_ / L_), L_ + 0.6 * MM)
            if hit[0] is not None:
                s_ = -d_ / L_ * (L_ - (hit[3] - 0.6 * MM))
                if np.linalg.norm(s_) > np.linalg.norm(shift[i]):
                    shift[i] = s_
    floor_pulled = int((np.linalg.norm(shift, axis=1) > 0).sum())
    parts['p_floor'] = dict(V0=F + shift, V1=F1 + shift, T=grid_tris(nu + 2, nv2, flip=True), ownership='jaw_attached', pulled_by_skin=floor_pulled)
    # ---- oropharynx port: open ring (future interface) plus a short fold collar to the lining
    NP = 32
    y_port = y_soft
    top, bot = C.Z0 + 6.0 * MM, C.Z0 - 9.0 * MM
    ring, outer = [], []
    bvl = C.bvh(lining['V0'], lining['T'])
    cz = (top + bot) / 2
    wj = []
    for j in range(NP):
        th = 2 * math.pi * j / NP
        c, sn = math.cos(th), math.sin(th)
        p = np.array([11.0 * MM * c, y_port, cz + (top - bot) / 2 * sn])
        r_ring = float(np.hypot(p[0], p[2] - cz))
        radial = np.array([p[0], 0.0, p[2] - cz]) / r_ring
        hit = bvl.ray_cast(Vector((0, y_port + 1.0 * MM, cz)), Vector(radial), 0.05)
        if hit[0] is not None:
            q = np.array(hit[0])
            r_wall = float(np.hypot(q[0], q[2] - cz))
        else:
            r_wall = r_ring / 0.65
            q = np.array([0, y_port + 1.0 * MM, cz]) + radial * r_wall
        r_in = min(r_ring, 0.65 * r_wall)                      # the port never exceeds the available lining width
        p = np.array([radial[0] * r_in, y_port, cz + radial[2] * r_in])
        ring.append(p)
        outer.append(q + radial * LAP * MM)
        wj.append(float(np.interp(sn, [-1, 0, 1], [0.5, 0.2, 0.0])))
    ring, outer, wj = np.array(ring), np.array(outer), np.array(wj)
    lin_d = lining['V1'] - lining['V0']
    outer_d = np.array([lin_d[int(np.argmin(((lining['V0'] - q) ** 2).sum(1)))] for q in outer])
    mid = (ring + outer) / 2
    mid[:, 1] -= 0.6 * MM
    O = np.vstack([ring, mid, outer])
    T = []
    for r in range(2):
        for j in range(NP):
            a, b = r * NP + j, r * NP + (j + 1) % NP
            T += [(a, b, b + NP), (a, b + NP, a + NP)]
    T = np.array(T)
    P3 = O[T]
    if np.cross(P3[:, 1] - P3[:, 0], P3[:, 2] - P3[:, 0])[:, 1].sum() > 0:
        T = T[:, ::-1]
    ring_d = (rig(ring) - ring) * wj[:, None]
    O1 = O + np.vstack([ring_d, (ring_d + outer_d) / 2, outer_d])
    parts['p_oroph'] = dict(V0=O, V1=O1, T=T, ownership='transition', port_ring=NP,
                            y_port=y_port)
    return parts


def transfer_uv(sc, parts):
    """same diagnostic material as the corresponding original tissue: take the uv of the nearest original bag / tongue vertex"""
    for cls, names in (('cav', ['p_palate', 'p_soft', 'p_floor', 'p_oroph']), ('tongue', ['p_tongue'])):
        V0, _, _, uv, _ = original_part(sc, cls)
        for n in names:
            P = parts[n]['V0']
            idx = [int(np.argmin(((V0 - p) ** 2).sum(1))) for p in P]
            parts[n]['uv'] = uv[idx]


def build(sc):
    if id(sc) not in _CACHE:
        lining = build_lining(sc)
        parts = {'p_vest': lining}
        parts.update(build_full(sc, lining))
        transfer_uv(sc, parts)
        _CACHE[id(sc)] = parts
    return _CACHE[id(sc)]


STATE_PARTS = {'Baseline': [], 'Vestibule': ['p_vest'], 'Full': ['p_vest', 'p_palate', 'p_soft', 'p_tongue', 'p_floor', 'p_oroph']}
REPLACES = {'Baseline': [], 'Vestibule': ['cav'], 'Full': ['cav', 'tongue']}


def surfaces(sc, level, state):
    """proxy surfaces of a state at a level (to be merged over Scene.surfaces)"""
    parts = build(sc)
    t = level / 100.0
    return {n: (parts[n]['V0'] * (1 - t) + parts[n]['V1'] * t, parts[n]['T']) for n in STATE_PARTS[state]}


def state_surfaces(sc, level, state):
    S = sc.surfaces(level)
    for k in REPLACES[state]:
        S.pop(k)
    S.update(surfaces(sc, level, state))
    return S
