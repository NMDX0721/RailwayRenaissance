# R8-T1 tooth / gum geometry generator (pure numpy, no bpy). All lengths in metres in the *character* world frame
# (same frame as r8A3.blend: head looks toward -Y, +Z up, occlusal plane Z0). Tooth meshes are built in a local tooth frame:
#   x = mesio-distal (sg*x is distal-positive arc direction), y = labial(+)/lingual(-), z = root->crown axis (cervix at 0).
import numpy as np, math
MM = 1e-3
Z0 = 1.4843               # rest occlusal plane (R7.2 old teeth: lower top 1.4837, upper bottom 1.4849)
YC0_U = -0.0780 + 0.0021  # arch centre line at midline (upper central labial surface at y=-78.0 mm like R7.2 front y=-78.4)
OVERJET = 3.6 * MM      # lower arch sits behind the upper one; also keeps the lower incisors behind the recessed lower lip / mentolabial sulcus of the A3 face
ARCH_C = {'U': 0.100, 'L': 0.108}   # parabola y = yc0 + c*x^2  (x,y in mm -> c in 1/mm)
# name, W, D, H(wall), A(cusp amplitude), n(superellipse), tip z offset vs occlusal plane (mm), tilt deg (crown towards labial)
SPEC = {
 'U': [('1', 5.3, 4.2, 6.4, 0.0, 2.8, -0.9, 8), ('2', 4.2, 3.8, 5.6, 0.0, 2.7, -0.8, 10), ('3', 4.8, 4.8, 5.2, 2.4, 2.2, -0.5, 4),
       ('4', 4.4, 6.0, 4.4, 1.6, 2.4, 0.15, 0), ('5', 4.3, 5.8, 4.2, 1.4, 2.4, 0.15, 0), ('6', 6.2, 6.8, 3.4, 1.5, 2.7, 0.2, 0), ('7', 5.8, 6.4, 3.2, 1.3, 2.7, 0.2, 0)],
 'L': [('1', 3.4, 3.2, 4.6, 0.0, 2.8, 0.0, 2), ('2', 3.8, 3.4, 5.0, 0.0, 2.8, 0.0, 3), ('3', 4.3, 4.4, 4.6, 2.2, 2.2, -0.05, 2),
       ('4', 4.3, 4.8, 4.4, 1.5, 2.4, -0.15, 0), ('5', 4.4, 5.0, 4.2, 1.2, 2.4, -0.15, 0), ('6', 6.4, 6.2, 3.4, 1.4, 2.7, -0.15, 0), ('7', 6.0, 5.8, 3.2, 1.3, 2.7, -0.15, 0)],
}
def ss(a, b, x):
    t = np.clip((np.asarray(x, float) - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def kind(name):
    return {'1': 'I', '2': 'I', '3': 'C', '4': 'P', '5': 'P', '6': 'M', '7': 'M'}[name]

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
    return fa, fl, fp

def gau(u, v, cu, cv, su, sv):
    return np.exp(-(((u - cu) / su) ** 2 + ((v - cv) / sv) ** 2))

def cap_dz(k, jaw, name, u, v, sg, A):
    """extra crown height (mm) above the wall top at normalised outline coordinates u (mesio-distal, +=distal*sg), v (+labial)"""
    u = np.asarray(u) * sg   # sg: +1 if local +x is distal
    if k == 'I':
        return -0.30 * u ** 2 + 0.10 * np.cos(3 * math.pi * u) * ss(0.2, 0.8, 1 - np.abs(v))   # slightly curved edge, faint mamelon scallops
    if k == 'C':
        r = np.sqrt((u - 0.05) ** 2 + (v * 0.9) ** 2)
        return A * np.clip(1 - r, 0, 1) ** 1.35 - 0.35 * np.abs(u) ** 2
    rim = 0.22 * np.exp(-((np.abs(u) - 0.92) / 0.16) ** 2)
    if k == 'P':
        if jaw == 'U' and name == '4': ab, al = 1.6, 1.15
        elif jaw == 'U': ab, al = 1.35, 1.2
        elif name == '4': ab, al = 1.55, 0.45
        else: ab, al = 1.3, 1.0
        z = ab * gau(u, v, 0, 0.5, 0.55, 0.42) + al * gau(u, v, 0.05, -0.5, 0.5, 0.42) + rim
        z -= 0.45 * np.exp(-(v / 0.09) ** 2) * ss(1.0, 0.7, np.abs(u))
        return z * 1.35 - 0.0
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

def build_tooth(jaw, name, W, D, H, A, n, sg, nwall=14, nroot=2, root_len=None):
    root_len = root_len if root_len is not None else (2.2 if jaw == 'U' else 0.8)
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
        f = j / nroot; sc = 1.0 - 0.45 * f ** 1.3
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
    V = np.array(verts, float) * MM
    vol = 0.0
    for f in faces:
        for q in range(1, len(f) - 1):
            vol += np.dot(V[f[0]], np.cross(V[f[q]], V[f[q + 1]])) / 6
    if vol < 0:
        faces = [tuple(reversed(f)) for f in faces]; uvs = [tuple(reversed(u)) for u in uvs]
    return dict(V=V, faces=faces, uvs=uvs, N=N)


# ------------------------------------------------------------------ arch layout
def arch_curve(jaw, xmax_mm=40.0, n=4000):
    c = ARCH_C[jaw] * 1.0  # per mm
    yc0 = (YC0_U if jaw == 'U' else YC0_U + OVERJET) / MM   # mm
    x = np.linspace(0, xmax_mm, n); y = yc0 + c * x ** 2
    seg = np.hypot(np.diff(x), np.diff(y)); s = np.concatenate([[0], np.cumsum(seg)])
    return x, y, s, c, yc0
def at_s(jaw, sq):
    """right-side point at arc length sq (mm): x, y (mm), unit tangent (distal), unit outward normal"""
    x, y, s, c, yc0 = arch_curve(jaw)
    xi = np.interp(sq, s, x); yi = yc0 + c * xi ** 2
    T = np.array([1.0, 2 * c * xi]); T /= np.hypot(*T)
    N = np.array([2 * c * xi, -1.0]); N /= np.hypot(*N)
    return xi, yi, T, N

def layout(jaw):
    """per tooth placement dicts for both sides. world frame: origin at crown centre, cervix level."""
    out = []; s0 = 0.0
    for (nm, W, D, H, A, n, tz, tilt) in SPEC[jaw]:
        sc = (s0 + W / 2) * 1.04 - 0.40; s0 += W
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

def build_gum(jaw, lay, step=0.67, g_lab=None, g_lin=3.5):
    g_lab = g_lab if g_lab is not None else (5.0 if jaw == 'U' else 1.5)
    teeth = [t for t in lay if t['side'] == 1]
    d = teeth[0]['d']
    bounds = np.concatenate([[0], np.cumsum([t['W'] for t in teeth])])
    send = bounds[-1] + 0.9
    ns = 2 * int(math.ceil(send / step)) + 1
    ss_ = np.linspace(-send, send, ns)
    cs = np.array([t['s_center'] for t in teeth]); czs = np.array([t['zc'] for t in teeth])
    lab_h = [None, -0.5, -1.3, -2.6, -g_lab]; lab_g = [-0.10, 0.10, 0.35, 0.70, 1.2]
    if jaw == 'L': lab_h = [None, -0.4, -0.9, -1.6, -g_lab]; lab_g = [-0.10, 0.06, 0.0, -0.9, -2.8]   # lower labial gum tucks back under the recessed lip/chin of the A3 face
    lin_h = [None, -0.5, -1.2, -2.2, -g_lin]; lin_g = [-0.10, 0.10, 0.25, 0.45, 0.6]
    L = 5 + 1 + 5 + 1
    raw = np.zeros((ns, 2, 5)); hs_ = np.zeros((ns, 2, 5)); hmv = np.zeros(ns)
    for ii, s in enumerate(ss_):
        sa = abs(s)
        dd = float(np.min(np.abs(bounds - sa)))
        hp = 1.5 - 0.6 * float(ss(10, 30, sa))
        hm = 0.15 + hp * math.exp(-(dd / 0.85) ** 2); hmv[ii] = hm
        for li, (lab, hs, gs) in enumerate(((True, lab_h, lab_g), (False, lin_h, lin_g))):
            for q in range(5):
                h = hm if q == 0 else (hm - 0.5 if q == 1 else hs[q])
                raw[ii, li, q] = _env(teeth, jaw, sa, max(h, 0.0), lab) + gs[q]; hs_[ii, li, q] = h
    sig = [0.0, 0.0, 0.7, 1.8, 2.8]
    for q in range(2, 5):                      # deeper levels follow the arch smoothly, not each crown bulge
        k = int(sig[q] / step * 3) + 1; xs = np.arange(-k, k + 1) * step; w = np.exp(-(xs / sig[q]) ** 2 / 2); w /= w.sum()
        for li in range(2):
            pad = np.pad(raw[:, li, q], k, mode='edge'); raw[:, li, q] = np.convolve(pad, w, mode='valid')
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
