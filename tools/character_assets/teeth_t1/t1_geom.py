# R8-T1 tooth / gum geometry generator (pure numpy, no bpy). All lengths in metres in the *character* world frame
# (same frame as r8A3.blend: head looks toward -Y, +Z up, occlusal plane Z0). Tooth meshes are built in a local tooth frame:
#   x = mesio-distal (sg*x is distal-positive arc direction), y = labial(+)/lingual(-), z = root->crown axis (cervix at 0).
import numpy as np, math
MM = 1e-3
Z0 = 1.4843               # rest occlusal plane (R7.2 old teeth: lower top 1.4837, upper bottom 1.4849)
YC0_U = -0.0780 + 0.0021  # arch centre line at midline (upper central labial surface at y=-78.0 mm like R7.2 front y=-78.4)
OVERJET = 3.1 * MM      # lower arch sits behind the upper one; also keeps the lower incisors behind the recessed lower lip / mentolabial sulcus of the A3 face
ARCH_C = {'U': 0.100, 'L': 0.108}   # parabola y = yc0 + c*x^2  (x,y in mm -> c in 1/mm)
# name, W, D, H(wall), A(cusp amplitude), n(superellipse), tip z offset vs occlusal plane (mm), tilt deg (crown towards labial)
SPEC = {
 'U': [('1', 5.4, 4.2, 6.4, 0.0, 3.6, -0.9, 8), ('2', 4.3, 3.8, 5.6, 0.0, 3.4, -0.8, 10), ('3', 4.6, 4.4, 5.2, 1.4, 2.6, -0.5, 4),
       ('4', 4.4, 6.0, 4.4, 1.4, 2.8, 0.15, 0), ('5', 4.3, 5.8, 4.2, 1.2, 2.8, 0.15, 0), ('6', 6.2, 6.8, 3.4, 1.5, 3.0, 0.2, 0), ('7', 5.8, 6.4, 3.2, 1.3, 3.0, 0.2, 0)],
 'L': [('1', 3.9, 3.3, 4.8, 0.0, 3.5, 0.0, 2), ('2', 4.1, 3.5, 5.2, 0.0, 3.4, 0.0, 3), ('3', 4.4, 4.1, 4.8, 1.3, 2.6, -0.05, 2),
       ('4', 4.3, 4.8, 4.4, 1.3, 2.8, -0.15, 0), ('5', 4.4, 5.0, 4.2, 1.1, 2.8, -0.15, 0), ('6', 6.4, 6.2, 3.4, 1.4, 3.0, -0.15, 0), ('7', 6.0, 5.8, 3.2, 1.3, 3.0, -0.15, 0)],
}
def ss(a, b, x):
    t = np.clip((np.asarray(x, float) - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def kind(name):
    return {'1': 'I', '2': 'I', '3': 'C', '4': 'P', '5': 'P', '6': 'M', '7': 'M'}[name]

NECK = {'I': 0.13, 'C': 0.06}
# papilla tip height above the cervix (mm) at contacts 1/1, 1/2, 2/3, 3/4, 4/5, 5/6, 6/7, distal end; and its depth as a fraction of the thinner neighbour's half depth
PAPH = {'U': [2.8, 2.4, 1.7, 1.6, 1.3, 1.2, 1.1, 0.5], 'L': [2.3, 2.2, 1.7, 1.5, 1.3, 1.2, 1.1, 0.6]}
PAPK_LAB, PAPK_LIN = 0.62, 0.50

def prof(k, t, jaw):
    """width / labial / lingual half-extent multipliers along crown height t in [0,1] (0 cervix, 1 tip)"""
    t = np.asarray(t, float)
    if k == 'I':
        fa = (0.72 + 0.28 * ss(0, 0.75, t)) * (1 - 0.06 * ss(0.75, 1, t))
        base = 0.85 + 0.15 * ss(0, 0.2, t)
        fl = base * (1 - 0.80 * ss(0.4, 1.0, t) ** 1.3)
        fp = base * (1 - 0.85 * ss(0.18, 0.95, t)) + 0.10 * np.exp(-((t - 0.15) / 0.12) ** 2)
    elif k == 'C':
        fa = (0.70 + 0.30 * ss(0, 0.7, t)) * (1 - 0.10 * ss(0.8, 1, t))
        base = 0.90 + 0.10 * ss(0, 0.25, t)
        fl = base * (1 - 0.35 * ss(0.6, 1, t)); fp = base * (1 - 0.45 * ss(0.55, 1, t))
    elif k == 'P':
        fa = (0.78 + 0.22 * ss(0, 0.6, t)) * (1 - 0.10 * ss(0.7, 1, t))
        base = 0.85 + 0.15 * ss(0, 0.3, t)
        fl = base * (1 - 0.20 * ss(0.6, 1, t)); fp = base * (1 - 0.25 * ss(0.6, 1, t))
    else:
        fa = (0.80 + 0.20 * ss(0, 0.6, t)) * (1 - 0.08 * ss(0.8, 1, t))
        base = 0.85 + 0.15 * ss(0, 0.3, t)
        fl = base * (1 - 0.10 * ss(0.6, 1, t)); fp = base * (1 - 0.12 * ss(0.6, 1, t))
    # T2.2: slightly fuller mesio-distal neck on the anterior teeth (dark interdental triangles). Zero above t=0.5, so contacts, arch layout and crown bodies are unchanged.
    fa = fa + NECK.get(k, 0.0) * (1 - ss(0.08, 0.5, t))
    return fa, fl, fp

def gau(u, v, cu, cv, su, sv):
    return np.exp(-(((u - cu) / su) ** 2 + ((v - cv) / sv) ** 2))

def cap_dz(k, jaw, name, u, v, sg, A):
    """extra crown height (mm) above the wall top at normalised outline coordinates u (mesio-distal, +=distal*sg), v (+labial)"""
    u = np.asarray(u) * sg   # sg: +1 if local +x is distal
    if k == 'I':
        cr = 0.55 if name == '1' else 0.85                      # rounded incisal corners (lateral rounder than central)
        return -cr * np.abs(u) ** 2.6 + 0.05 * np.cos(3 * math.pi * u) * ss(0.2, 0.8, 1 - np.abs(v))
    if k == 'C':
        r = np.sqrt((u - 0.05) ** 2 + (v * 0.9) ** 2)
        return A * np.clip(1 - r * r, 0, 1) ** 1.2 - 0.30 * np.abs(u) ** 2      # rounded (not conical) canine cusp
    rim = 0.22 * np.exp(-((np.abs(u) - 0.92) / 0.16) ** 2)
    if k == 'P':
        if jaw == 'U' and name == '4': ab, al = 1.6, 1.15
        elif jaw == 'U': ab, al = 1.35, 1.2
        elif name == '4': ab, al = 1.55, 0.45
        else: ab, al = 1.3, 1.0
        z = ab * gau(u, v, 0, 0.5, 0.75, 0.50) + al * gau(u, v, 0.05, -0.5, 0.7, 0.50) + rim
        z -= 0.45 * np.exp(-(v / 0.09) ** 2) * ss(1.0, 0.7, np.abs(u))
        return z * 1.0
    # molars
    if jaw == 'U':
        z = (1.5 * gau(u, v, 0.48, 0.5, 0.42, 0.42) + 1.15 * gau(u, v, -0.48, 0.5, 0.42, 0.42)
             + 1.45 * gau(u, v, 0.48, -0.5, 0.42, 0.42) + 0.95 * gau(u, v, -0.48, -0.5, 0.40, 0.40))
        z -= 0.8 * np.exp(-(v / 0.08) ** 2) * ss(1.0, 0.75, np.abs(u)) + 0.6 * np.exp(-(u / 0.08) ** 2) * ss(1.0, 0.7, np.abs(v))
    else:
        z = (1.3 * gau(u, v, -0.62, 0.55, 0.34, 0.38) + 1.2 * gau(u, v, 0.0, 0.58, 0.34, 0.38) + 0.9 * gau(u, v, 0.62, 0.52, 0.30, 0.36)
             + 1.5 * gau(u, v, -0.32, -0.5, 0.38, 0.40) + 1.4 * gau(u, v, 0.32, -0.5, 0.38, 0.40))
        z -= 0.8 * np.exp(-(v / 0.08) ** 2) * ss(1.0, 0.75, np.abs(u)) + 0.55 * np.exp(-((np.abs(u) - 0.3) / 0.08) ** 2) * ss(0.2, 0.6, v)
    return (z + rim) * 1.3

def sup(th, n):
    c, s = np.cos(th), np.sin(th)
    return np.sign(c) * np.abs(c) ** (2.0 / n), np.sign(s) * np.abs(s) ** (2.0 / n)

def taubin(V, faces, iters, lam=0.45, mu=-0.47):
    n = len(V); nb = [set() for _ in range(n)]
    for f in faces:
        for i in range(len(f)):
            nb[f[i]].add(f[(i + 1) % len(f)]); nb[f[i]].add(f[i - 1])
    idx = np.concatenate([[i] * len(x) for i, x in enumerate(nb)]).astype(int); jdx = np.concatenate([list(x) for x in nb]).astype(int); cnt = np.array([len(x) for x in nb], float)[:, None]
    for _ in range(iters):
        for w in (lam, mu):
            acc = np.zeros_like(V); np.add.at(acc, idx, V[jdx]); V = V + w * (acc / cnt - V)
    return V

def build_tooth(jaw, name, W, D, H, A, n, sg, nwall=14, nroot=2, root_len=None):
    root_len = root_len if root_len is not None else (1.2 if jaw == 'U' else 0.6)
    """local tooth mesh (metres): dict(V, faces, uvs). x mesio-distal (sg=+1: +x distal), y labial+, z root->crown, cervix at z=0"""
    k = kind(name)
    N = {'I': 20, 'C': 22, 'P': 24, 'M': 28}[k]
    nC = {'I': 2, 'C': 6, 'P': 7, 'M': 9}[k]
    th = 2 * math.pi * np.arange(N) / N
    cx, sy = sup(th, n)              # unit superellipse (shared by all rings -> normalised cusp coordinates)
    def outline(t, sa=1.0, sb=1.0):
        fa, fl, fp = prof(k, t, jaw)
        a = W / 2 * float(fa) * sa; bl = D / 2 * float(fl) * sb; bp = D / 2 * float(fp) * sb
        return cx * a, np.where(sy >= 0, bl, bp) * sy
    rings = []; vc = []
    for j in range(nroot, 0, -1):                      # root stub, bottom -> cervix
        f = j / nroot; sc = 1.0 - 0.62 * f ** 1.1
        x, y = outline(0.0, sc, sc); rings.append((x, y, np.full(N, -root_len * f))); vc.append(0.02 + 0.18 * (1 - f))
    for j in range(nwall + 1):                         # crown wall
        t = j / nwall; x, y = outline(t)
        z = H * t + (t ** 4) * cap_dz(k, jaw, name, cx, sy, sg, A)
        rings.append((x, y, z)); vc.append(0.2 + 0.6 * t)
    top_x, top_y = outline(1.0)
    for m in range(1, nC + 1):                         # cap rings (outline shrunk towards the axis)
        rho = 1 - m / (nC + 1)
        rings.append((top_x * rho, top_y * rho, H + cap_dz(k, jaw, name, cx * rho, sy * rho, sg, A))); vc.append(0.8 + 0.18 * (m / (nC + 1)))
    cz = H + float(cap_dz(k, jaw, name, np.array([0.0]), np.array([0.0]), sg, A)[0])
    verts = []
    ringv = []
    for (x, y, z) in rings:
        ringv.append(list(range(len(verts), len(verts) + N))); verts += [(x[i], y[i], z[i]) for i in range(N)]
    vb = len(verts); verts.append((0.0, 0.0, -root_len - 0.15)); vt = len(verts); verts.append((0.0, 0.0, cz))
    faces = []; uvs = []; ucol = np.arange(N + 1) / N; R = len(ringv)
    for r in range(R - 1):
        for i in range(N):
            i2 = (i + 1) % N
            faces.append((ringv[r][i], ringv[r][i2], ringv[r + 1][i2], ringv[r + 1][i]))
            uvs.append(((ucol[i], vc[r]), (ucol[i + 1], vc[r]), (ucol[i + 1], vc[r + 1]), (ucol[i], vc[r + 1])))
    for i in range(N):
        i2 = (i + 1) % N
        faces.append((vb, ringv[0][i2], ringv[0][i])); uvs.append(((ucol[i] + 0.5 / N, 0.0), (ucol[i + 1], vc[0]), (ucol[i], vc[0])))
        faces.append((vt, ringv[R - 1][i], ringv[R - 1][i2])); uvs.append(((ucol[i] + 0.5 / N, 1.0), (ucol[i], vc[R - 1]), (ucol[i + 1], vc[R - 1])))
    V = np.array(verts, float)
    V = taubin(V, faces, {'I': 3, 'C': 3, 'P': 2, 'M': 1}[k])      # remove faceting / hard ridges of the procedural height field
    V = V * MM
    vol = 0.0
    for f in faces:
        for q in range(1, len(f) - 1):
            vol += np.dot(V[f[0]], np.cross(V[f[q]], V[f[q + 1]])) / 6
    if vol < 0:
        faces = [tuple(reversed(f)) for f in faces]; uvs = [tuple(reversed(u)) for u in uvs]
    return dict(V=V, faces=faces, uvs=uvs, N=N)


# ------------------------------------------------------------------ arch layout
ARCH = {'U': dict(kf=0.010, k0=0.15, s0=10.0, w=4.0), 'L': dict(kf=0.024, k0=0.11, s0=8.8, w=3.6)}
_arch_cache = {}
def arch_curve(jaw, smax=60.0, n=6000):
    """right half arch, arc-length parametrised. Curvature: nearly flat across the incisors, a tight turn at the canine, then almost straight
    (posterior teeth run roughly parallel): kappa(s) = kf + k0*exp(-((s-s0)/w)^2). Returns x, y (mm), s, tangent angle psi."""
    if jaw in _arch_cache: return _arch_cache[jaw]
    p = ARCH[jaw]; s = np.linspace(0, smax, n); ds = s[1] - s[0]
    kap = p['kf'] + p['k0'] * np.exp(-((s - p['s0']) / p['w']) ** 2)
    psi = np.concatenate([[0], np.cumsum((kap[1:] + kap[:-1]) / 2 * ds)])
    x = np.concatenate([[0], np.cumsum(np.cos((psi[1:] + psi[:-1]) / 2) * ds)])
    y = np.concatenate([[0], np.cumsum(np.sin((psi[1:] + psi[:-1]) / 2) * ds)])
    yc0 = (YC0_U if jaw == 'U' else YC0_U + OVERJET) / MM
    _arch_cache[jaw] = (x, y + yc0, s, psi); return _arch_cache[jaw]

def at_s(jaw, sq):
    """right-side point at arc length sq (mm): x, y (mm), unit tangent (distal, +x side), unit outward (labial, -y at the midline) normal"""
    x, y, s, psi = arch_curve(jaw)
    xi = float(np.interp(sq, s, x)); yi = float(np.interp(sq, s, y)); ps = float(np.interp(sq, s, psi))
    T = np.array([math.cos(ps), math.sin(ps)]); N = np.array([math.sin(ps), -math.cos(ps)])
    return xi, yi, T, N

def _plan_outline(t, jaw, sc, tt):
    """world-plan outline (mm) of crown t (a SPEC row) centred at arc length sc, evaluated at crown height fraction tt (right side)"""
    nm, W, D, H, A, n, tz, tilt = t
    k = kind(nm); fa, fl, fp = prof(k, tt, jaw); th = np.linspace(0, 2 * math.pi, 96, endpoint=False)
    cx, sy = sup(th, n); a = W / 2 * float(fa); bl = D / 2 * float(fl); bp = D / 2 * float(fp)
    lx = cx * a; ly = np.where(sy >= 0, bl, bp) * sy
    xi, yi, T, N = at_s(jaw, sc)
    P = np.stack([xi + lx * T[0] + ly * N[0] * -1 * -1, yi + lx * T[1] + ly * N[1]], 1)   # local +y (labial) = outward normal N
    return P

def _inside(P, poly):
    x, y = P[:, 0], P[:, 1]; px, py = poly[:, 0], poly[:, 1]; qx, qy = np.roll(px, -1), np.roll(py, -1); ins = np.zeros(len(P), bool)
    for ax, ay, bx, by in zip(px, py, qx, qy):
        c = ((ay > y) != (by > y)) & (x < (bx - ax) * (y - ay) / (by - ay + 1e-12) + ax); ins ^= c
    return ins

def _touch_arc(jaw, row_a, sa, row_b, tt_a, tt_b, gap=0.10):
    """smallest centre arc-length for tooth b such that its crown just touches tooth a (no overlap, residual gap `gap` mm)"""
    A = _plan_outline(row_a, jaw, sa, tt_a); lo = sa + row_a[1] * 0.4; hi = sa + row_a[1] + row_b[1]
    for _ in range(40):
        mid = (lo + hi) / 2; B = _plan_outline(row_b, jaw, mid, tt_b)
        # penetration depth proxy: any vertex inside the other polygon (then shift further) ; allow gap tolerance by testing a slightly grown copy of A
        pen = _inside(B, A).any() or _inside(A, B).any()
        if pen: lo = mid
        else: hi = mid
    return hi + gap

def layout(jaw):
    """per tooth placement dicts for both sides. Tooth centres are solved so that neighbouring crowns TOUCH (no overlap, no gap) along the curved arch."""
    out = []; centres = []; prev = None
    TT = {'I': 0.55, 'C': 0.6, 'P': 0.65, 'M': 0.7}
    for row in SPEC[jaw]:
        nm, W, D, H, A, n, tz, tilt = row; k = kind(nm)
        if prev is None:
            # first tooth: its mesial face touches the midline plane x=0 (mirror image touches here)
            lo, hi = 0.0, W
            for _ in range(40):
                mid = (lo + hi) / 2; P = _plan_outline(row, jaw, mid, TT[k])
                if P[:, 0].min() < 0.0: lo = mid
                else: hi = mid
            sc = hi + 0.10
        else:
            sc = _touch_arc(jaw, prev[0], prev[1], row, TT[kind(prev[0][0])], TT[k])
        centres.append(sc); prev = (row, sc)
    for row, sc in zip(SPEC[jaw], centres):
        nm, W, D, H, A, n, tz, tilt = row
        for side in (+1, -1):                               # +1: +x side
            xi, yi, T, N = at_s(jaw, sc)
            d = -1.0 if jaw == 'U' else 1.0                  # crown direction (z)
            geo = build_tooth(jaw, nm, W, D, H, A, n, 1)     # placeholder to get height only
            htot = geo['V'][:, 2].max() / MM
            tip = Z0 / MM + tz
            zc = tip - d * htot                              # cervix z (mm)
            e1 = np.array([side * T[0], T[1], 0.0]); e2 = np.array([side * N[0], N[1], 0.0]); e3 = np.array([0, 0, d])
            sg = 1.0
            if np.dot(np.cross(e1, e2), e3) < 0: e1 = -e1; sg = -1.0   # keep a right-handed frame: local +x is then mesial
            ph = math.radians(tilt)
            e3t = e3 * math.cos(ph) + e2 * math.sin(ph); e2t = e2 * math.cos(ph) - e3 * math.sin(ph)
            org = np.array([side * xi, yi, zc]) * MM
            R = np.stack([e1, e2t, e3t], axis=1)
            out.append(dict(jaw=jaw, name=nm, side=side, W=W, D=D, H=H, A=A, n=n, sg=sg, s_center=sc, x=side * xi, y=yi, zc=zc, d=d, R=R, org=org, tilt=tilt))
    return out


# ------------------------------------------------------------------ gums
def _env(teeth, jaw, s, h, lab):
    best = 0.0
    for t in teeth:
        x = s - t['s_center']
        tt = float(np.clip(h / t['H'], 0, 1))
        fa, fl, fp = prof(kind(t['name']), tt, jaw)
        a = t['W'] / 2 * float(fa)
        if abs(x) < a:
            b = t['D'] / 2 * float(fl if lab else fp)
            best = max(best, b * (1 - (abs(x) / a) ** t['n']) ** (1 / t['n']))
    return best

def build_gum(jaw, lay, step=0.5, g_lab=None, g_lin=3.5):
    g_lab = g_lab if g_lab is not None else (5.0 if jaw == 'U' else 1.5)
    teeth = [t for t in lay if t['side'] == 1]
    d = teeth[0]['d']
    bounds = np.array([0.0] + [t['s_center'] + t['W'] / 2 for t in teeth])      # contact points between neighbours (+ distal end)
    bounds[1:-1] = [(teeth[i]['s_center'] + teeth[i]['W'] / 2 + teeth[i + 1]['s_center'] - teeth[i + 1]['W'] / 2) / 2 for i in range(len(teeth) - 1)]
    send = bounds[-1] + 0.9
    # non-uniform rows: coarse (0.9 mm) along the crowns, dense (0.2 mm) within 0.9 mm of every interdental contact (papillae) -> local topology only where it is needed
    half = set(np.round(np.arange(0.0, send + 1e-9, 0.5), 4)) | {round(send, 4)}
    for b in bounds[1:-1]:
        for dsx in np.arange(-0.75, 0.76, 0.25): half.add(round(float(b + dsx), 4))
    half = sorted(h for h in half if 0 <= h <= send)
    # thin out rows closer than 0.12 mm
    keep = [half[0]]
    for h in half[1:]:
        if h - keep[-1] > 0.12: keep.append(h)
    half = np.array(keep)
    ss_ = np.concatenate([-half[:0:-1], half]); ns = len(ss_)
    cs = np.array([t['s_center'] for t in teeth]); czs = np.array([t['zc'] for t in teeth])
    lab_h = [None, -0.5, -1.3, -2.6, -g_lab]; lab_g = [0.06, 0.22, 0.45, 0.75, 1.2]
    if jaw == 'L': lab_h = [None, -0.4, -0.9, -1.6, -g_lab]; lab_g = [0.04, 0.14, 0.0, -0.9, -2.8]   # lower labial gum tucks back under the recessed lip/chin of the A3 face
    lin_h = [None, -0.5, -1.2, -2.2, -g_lin]; lin_g = [0.06, 0.20, 0.30, 0.45, 0.6]
    L = 5 + 1 + 5 + 1
    raw = np.zeros((ns, 2, 5)); hs_ = np.zeros((ns, 2, 5)); hmv = np.zeros(ns)
    for ii, s in enumerate(ss_):
        sa = abs(s)
        dd = float(np.min(np.abs(bounds - sa)))
        ic = int(np.argmin(np.abs(bounds - sa)))
        mb = 0.2 if jaw == 'U' else 0.45; hm = mb + (PAPH[jaw][ic] - mb) * math.exp(-(dd / 1.05) ** 2); hmv[ii] = hm   # upper margin lower so less gum shows when open
        dn = min(teeth[max(ic - 1, 0)]['D'], teeth[min(ic, len(teeth) - 1)]['D']) / 2
        for li, (lab, hs, gs) in enumerate(((True, lab_h, lab_g), (False, lin_h, lin_g))):
            for q in range(5):
                h = hm if q == 0 else (hm - 0.5 if q == 1 else hs[q])
                raw[ii, li, q] = _env(teeth, jaw, sa, max(h, 0.0), lab) + gs[q] + (0.6 * math.exp(-(dd / 1.1) ** 2) if q <= 2 else 0.0); hs_[ii, li, q] = h
                if q <= 2 and ic < len(teeth):          # papilla body sits forward between the necks instead of deep on the arch midline
                    raw[ii, li, q] = max(raw[ii, li, q], dn * (PAPK_LAB if lab else PAPK_LIN) * (1.0 - 0.08 * q) * math.exp(-(dd / 0.85) ** 2))
    sig = [0.12, 0.2, 0.7, 1.8, 2.8]
    for q in range(0, 5):                      # margin levels lightly, deeper levels follow the arch smoothly, not each crown bulge
        for li in range(2):
            src = raw[:, li, q].copy()
            for ii in range(ns):
                w = np.exp(-((ss_ - ss_[ii]) / sig[q]) ** 2 / 2); raw[ii, li, q] = float((w * src).sum() / w.sum())
    verts = []; vrow = []
    for ii, s in enumerate(ss_):
        side = 1 if s >= 0 else -1; sa = abs(s)
        xi, yi, T, N = at_s(jaw, sa)
        Nw = np.array([side * N[0], N[1]]); C = np.array([side * xi, yi])
        zc = float(np.interp(sa, cs, czs)); hm = hmv[ii]
        lab = [(max(raw[ii, 0, q], 0.12), hs_[ii, 0, q]) for q in range(5)]
        lin = [(-max(raw[ii, 1, q], 0.12), hs_[ii, 1, q]) for q in range(5)]
        loop = lab + [(0.0, -(g_lab + g_lin) / 2 - 0.3)] + list(reversed(lin)) + [(0.0, hm - 0.6)]
        r = []
        for (nn, h) in loop:
            p = C + Nw * nn
            r.append(len(verts)); verts.append((p[0], p[1], zc + d * h))
        vrow.append(r)
    faces = []; uvs = []
    nrow = len(vrow)
    for i in range(nrow - 1):
        u0 = i / (nrow - 1); u1 = (i + 1) / (nrow - 1)
        for q in range(L):
            q2 = (q + 1) % L
            faces.append((vrow[i][q], vrow[i + 1][q], vrow[i + 1][q2], vrow[i][q2]))
            uvs.append(((u0, q / L), (u1, q / L), (u1, (q + 1) / L), (u0, (q + 1) / L)))
    for i, rev in ((0, False), (nrow - 1, True)):          # end caps
        c = np.mean([verts[v] for v in vrow[i]], axis=0); vc = len(verts); verts.append(tuple(c))
        for q in range(L):
            q2 = (q + 1) % L
            tri = (vc, vrow[i][q], vrow[i][q2]) if not rev else (vc, vrow[i][q2], vrow[i][q])
            faces.append(tri); uvs.append(((i / (nrow - 1), 0.5),) * 3)
    V = np.array(verts, float) * MM
    vol = 0.0
    for f in faces:
        for q in range(1, len(f) - 1):
            vol += np.dot(V[f[0]], np.cross(V[f[q]], V[f[q + 1]])) / 6
    if vol < 0:
        faces = [tuple(reversed(f)) for f in faces]; uvs = [tuple(reversed(u)) for u in uvs]
    return dict(V=V, faces=faces, uvs=uvs)
