"""E1.1 candidate D for the LEFT eye, designed in world millimetres relative to the eye centre (x+ = towards the nose, y+ = up, z+ = towards the viewer).
 skin : upper-lid Blink target = C, but (1) overlapping skin layers get the SAME in-plane/depth motion at the same place, (2) the groove in the closed
        lid is smoothed and a gentle bulge added, (3) matching Blink normals.
 band : a clean ribbon traced from the painted lash band (open shape), moving to a tapered closed arc on the upper-lid edge.
Writes Library/E11/D.bin (read by SuiyueEyeLabE11) and Library/E11/design.json."""
import sys, json, struct, numpy as np
sys.path.insert(0, "D:/Unity Project/RailwayRenaissance/tools/SuiyueHairV2/e11")
from lib import *
from PIL import Image, ImageFilter

K_WIDTH = float(sys.argv[1]) if len(sys.argv) > 1 else 0.65   # closed band width as a fraction of the open width
BULGE = float(sys.argv[2]) if len(sys.argv) > 2 else 0.8      # mm
OUT = sys.argv[3] if len(sys.argv) > 3 else "D"
LASH2 = OUT.startswith("E12")   # E1.2-A: refined lash outline (D stays byte-identical as the E1.1 baseline)

R = load(); T = R["tri"]; S = R["S"]; ec = R["ec"]; ids = R["ids"]
P0 = (S["C0"][0] - ec) * 1000; P1 = (S["C100"][0] - ec) * 1000; N0 = S["C0"][1]; D = P1 - P0
n = len(ids); cls = T[:, 3]
skinv = np.zeros(n, bool); skinv[np.unique(T[cls != 1, :3])] = True
sheetv = np.zeros(n, bool); sheetv[np.unique(T[cls == 2, :3])] = True
upper = skinv & ~sheetv & (D[:, 1] < -0.3)
sm = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))

def envelope(P, mask, xs, hw=1.5, q=3):
    y = np.array([np.percentile(P[mask & (np.abs(P[:, 0] - x) < hw), 1], q) if (mask & (np.abs(P[:, 0] - x) < hw)).sum() > 3 else np.nan for x in xs])
    m = ~np.isnan(y); y = np.interp(xs, xs[m], y[m])
    for _ in range(3): y[1:-1] = 0.25 * y[:-2] + 0.5 * y[1:-1] + 0.25 * y[2:]
    return y

xs = np.arange(-20, 28.1, 1.0)
front = upper & (P0[:, 2] > -9)
edge0 = envelope(P0, front & (P0[:, 1] > 0) & (np.abs(D[:, 1]) > 3), xs)

# ---------------- skin (1): register layers: displacement becomes a function of the rest (x, y) only -----------------
def mls(query, pts, val, sigma):
    out = np.zeros((len(query), val.shape[1]))
    for i, q in enumerate(query):
        d2 = ((pts - q) ** 2).sum(1); w = np.exp(-d2 / (2 * sigma ** 2)); m = w > 1e-4
        if m.sum() < 8: w = np.exp(-d2 / (2 * (3 * sigma) ** 2)); m = w > 1e-4
        X = np.c_[np.ones(m.sum()), pts[m] - q]; W = w[m][:, None]
        A = X.T @ (W * X) + np.diag([0, 1e-3, 1e-3]); out[i] = np.linalg.solve(A, X.T @ (W * val[m]))[0]
    return out

ui = np.where(upper)[0]
ds = mls(P0[ui, :2], P0[ui, :2], D[ui], 2.2)
above = P0[ui, 1] - np.interp(P0[ui, 0], xs, edge0)          # height above the open lid edge
wreg = sm(0.2, 2.2, above)[:, None]
Pn = P1.copy(); Pn[ui] = P0[ui] + D[ui] * (1 - wreg) + ds * wreg
# the band carrying the painted crease line translates as one piece (motion depends on x only): both layers then keep their rest alignment exactly
_z = np.load(ROOT + "Library/E11/line.npz"); _p = (P0[T[_z["ti"], :3]] * _z["bc"][:, :, None]).sum(1)
line_fit = np.polyfit(_p[:, 0], _p[:, 1], 4, w=_z["w"]); line_x0, line_x1 = np.percentile(_p[:, 0], [1, 99])
line_y = lambda x: np.polyval(line_fit, np.clip(x, line_x0, line_x1))
onl = ui[(np.abs(P0[ui, 1] - line_y(P0[ui, 0])) < 1.5) & (P0[ui, 0] > line_x0 - 1) & (P0[ui, 0] < line_x1 + 1)]
dfit = [np.polyfit(P0[onl, 0], (Pn - P0)[onl, k], 3) for k in range(2)]
dl = np.c_[np.polyval(dfit[0], np.clip(P0[ui, 0], line_x0, line_x1)), np.polyval(dfit[1], np.clip(P0[ui, 0], line_x0, line_x1))]
off = P0[ui, 1] - line_y(P0[ui, 0])
# below the line the motion changes LINEARLY down to a smooth lid-edge motion (linear in y = no kinks between the two triangulations)
x_ = P0[ui, 0]; e0 = np.interp(x_, xs, edge0)
near = ui[(P0[ui, 1] - np.interp(P0[ui, 0], xs, edge0) < 1.8) & (P0[ui, 2] > -9) & (np.abs(D[ui, 1]) > 3)]
# one translation d(x) for everything from the lid edge up to just above the line: no shear inside any line-carrying triangle.
# d(x) = a low envelope of how far C pulled the lid edge down, so the closure cannot open up.
gx = np.arange(line_x0 - 4, line_x1 + 4.1, 1.0)
env = []
for g in gx:
    m = near[np.abs(P0[near, 0] - g) < 2.5]
    env.append((np.percentile(D[m, 1], 15), np.median(D[m, 0])) if len(m) > 4 else (np.nan, np.nan))
env = np.array(env); ok = ~np.isnan(env[:, 0]); efy = np.polyfit(gx[ok], env[ok, 0], 3)
dlid = np.c_[np.zeros(len(ui)), np.polyval(efy, np.clip(x_, gx[ok][0], gx[ok][-1])) - 0.3]
wl = (1 - sm(2.2, 5.5, off)) * sm(line_x0 - 4, line_x0, x_) * (1 - sm(line_x1, line_x1 + 4, x_)) * sm(-12, -9, off)
Pn[ui, :2] = Pn[ui, :2] * (1 - wl[:, None]) + (P0[ui, :2] + dlid) * wl[:, None]
print("line band: vertices", int((wl > 0.99).sum()), "full,", int((wl > 0.01).sum()), "touched; line height above open lid edge (mm):", np.round(line_y(np.array([-12, -6, 0, 6, 12])) - np.interp([-12, -6, 0, 6, 12], xs, edge0), 1))
edge1 = envelope(Pn, upper & (Pn[:, 2] > -9) & (np.abs(D[:, 1]) > 3) & (P0[:, 1] > 0), xs)

# ---------------- skin (1c): pull the closed lid edge onto a smooth arc (corners included) ------------------------------------
def lid_edge_exact(P, x):
    tri_ = T[(cls != 1) & upper[T[:, 0]] & upper[T[:, 1]] & upper[T[:, 2]], :3]; tri_ = tri_[(P0[tri_, 2] > -9).all(1) & (P0[tri_, 1] > 0).all(1)]; lo_ = P[tri_, 0].min(1); hi_ = P[tri_, 0].max(1); spans = []
    for t_ in tri_[(lo_ <= x) & (hi_ >= x)]:
        ys_ = [P[t_[a_], 1] + (x - P[t_[a_], 0]) / (P[t_[(a_ + 1) % 3], 0] - P[t_[a_], 0]) * (P[t_[(a_ + 1) % 3], 1] - P[t_[a_], 1]) for a_ in range(3) if (P[t_[a_], 0] - x) * (P[t_[(a_ + 1) % 3], 0] - x) < 0]
        if len(ys_) == 2: spans.append((min(ys_), max(ys_)))
    spans.sort(key=lambda s_: -s_[1]); low = 18.0
    for a_, c_ in spans:
        if c_ >= low - 0.15 and a_ < low: low = a_
    return low if low < 18.0 else np.nan
ex = np.arange(-17.0, 24.01, 0.5); cur = np.array([lid_edge_exact(Pn, x) for x in ex]); okc = ~np.isnan(cur)
arc_fit = np.polyfit(ex[okc], cur[okc], 4, w=np.where(ex[okc] > 17, 0.25, 1.0))
arc = lambda x: np.polyval(arc_fit, np.clip(x, -17.0, 23.0))
for it in range(3):
    cur = np.array([lid_edge_exact(Pn, x) for x in ex]); okc = ~np.isnan(cur)
    need = np.interp(ex, ex[okc], (arc(ex) - cur)[okc]); need = np.clip(need, -4.0, 1.5)
    for _ in range(2): need[1:-1] = 0.25 * need[:-2] + 0.5 * need[1:-1] + 0.25 * need[2:]
    sel_ = np.where(upper & (P0[:, 2] > -9))[0]
    hh_ = Pn[sel_, 1] - np.interp(Pn[sel_, 0], ex, arc(ex))
    wf = (1 - sm(1.5, 7.0, hh_)) * sm(-7, -4, hh_) * sm(-19, -16, Pn[sel_, 0]) * (1 - sm(23.5, 26, Pn[sel_, 0]))
    Pn[sel_, 1] += np.interp(Pn[sel_, 0], ex, need) * wf
    print(f"edge snap pass {it}: max |edge - arc| {np.nanmax(np.abs(np.array([lid_edge_exact(Pn, x) for x in ex]) - arc(ex))):.2f} mm")

# ---------------- skin (2): smooth the closed lid surface (front height field), add a gentle bulge --------------------
STEP = 0.35; GX = np.arange(-27, 33.01, STEP); GY = np.arange(-16, 30.01, STEP)
def height(P, trimask):
    Z = np.full((len(GY), len(GX)), -1e9)
    for t in T[trimask]:
        a, b, c = P[t[:3]]
        i0 = max(0, int(np.ceil((min(a[0], b[0], c[0]) - GX[0]) / STEP))); i1 = min(len(GX) - 1, int((max(a[0], b[0], c[0]) - GX[0]) / STEP))
        j0 = max(0, int(np.ceil((min(a[1], b[1], c[1]) - GY[0]) / STEP))); j1 = min(len(GY) - 1, int((max(a[1], b[1], c[1]) - GY[0]) / STEP))
        if i1 < i0 or j1 < j0: continue
        X, Y = np.meshgrid(GX[i0:i1 + 1], GY[j0:j1 + 1]); d = (b[0] - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (b[1] - a[1])
        if abs(d) < 1e-9: continue
        u = ((X - a[0]) * (c[1] - a[1]) - (c[0] - a[0]) * (Y - a[1])) / d; v = ((b[0] - a[0]) * (Y - a[1]) - (X - a[0]) * (b[1] - a[1])) / d
        ins = (u >= -1e-6) & (v >= -1e-6) & (u + v <= 1 + 1e-6); z = a[2] + u * (b[2] - a[2]) + v * (c[2] - a[2])
        sub = Z[j0:j1 + 1, i0:i1 + 1]; sub[ins] = np.maximum(sub[ins], z[ins])
    return Z
def gauss(Z, valid, sigma):
    r = int(3 * sigma / STEP); k = np.exp(-(np.arange(-r, r + 1) * STEP) ** 2 / (2 * sigma ** 2))
    def conv(A):
        A = np.apply_along_axis(lambda v: np.convolve(v, k, "same"), 0, A); return np.apply_along_axis(lambda v: np.convolve(v, k, "same"), 1, A)
    num = conv(np.where(valid, Z, 0.0)); den = conv(valid.astype(float))
    return np.where(den > 1e-6, num / np.maximum(den, 1e-6), 0.0), den
def samp(G, x, y):
    fx = np.clip((x - GX[0]) / STEP, 0, len(GX) - 1.001); fy = np.clip((y - GY[0]) / STEP, 0, len(GY) - 1.001); i = fx.astype(int); j = fy.astype(int); u = fx - i; v = fy - j
    return (G[j, i] * (1 - u) * (1 - v) + G[j, i + 1] * u * (1 - v) + G[j + 1, i] * (1 - u) * v + G[j + 1, i + 1] * u * v)

Z = height(Pn, cls != 1); valid = Z > -1e8
Zs, _ = gauss(Z, valid, 2.6)
X, Y = np.meshgrid(GX, GY)
E1 = np.interp(X, xs, edge1)
LID_H = 13.0
hy = Y - E1                                                     # height above the closed lid edge
wx = sm(-22, -14, X) * (1 - sm(20, 27, X))
wy = sm(0.3, 3.0, hy) * (1 - sm(11, 18, hy))
win = wx * wy
tb = np.clip(hy / LID_H, 0, 1)
bulge = BULGE * np.sin(np.pi * tb) ** 1.0 * np.clip(1 - ((X - 2.0) / 22.0) ** 2, 0, 1)
dZ = np.clip(Zs - np.where(valid, Z, Zs), -1.8, 1.8) * win + bulge * wx
H = np.where(valid, Z, Zs) + dZ                                   # corrected front surface
vsel = np.where(upper & (Pn[:, 2] > -9))[0]
Pn[vsel, 2] += samp(dZ, Pn[vsel, 0], Pn[vsel, 1])

# ---------------- skin (3): Blink normals from the corrected, lightly smoothed surface ---------------------------------
Hs, _ = gauss(H, valid, 1.2)
gy_, gx_ = np.gradient(Hs, STEP)
nx = -gx_; ny = -gy_; nz = np.ones_like(nx); L = np.sqrt(nx ** 2 + ny ** 2 + 1); nx /= L; ny /= L; nz /= L
NrmS = N0.copy()
wn = (sm(-24, -16, Pn[:, 0]) * (1 - sm(21, 28, Pn[:, 0])) * sm(-0.5, 1.5, Pn[:, 1] - np.interp(Pn[:, 0], xs, edge1)) * (1 - sm(12, 20, Pn[:, 1] - np.interp(Pn[:, 0], xs, edge1))))
nh = np.c_[samp(nx, Pn[:, 0], Pn[:, 1]), samp(ny, Pn[:, 0], Pn[:, 1]), samp(nz, Pn[:, 0], Pn[:, 1])]
sel = upper & (Pn[:, 2] > -9) & (N0[:, 2] > 0.2)
mix = N0 * (1 - wn[:, None]) + nh * wn[:, None]; mix /= np.linalg.norm(mix, axis=1)[:, None]
NrmS[sel] = mix[sel]

# ---------------- band: trace the painted lash band on the open eye ----------------------------------------------------
E = tex("Suiyue_Eye_Base.png"); TH, TW, _ = E.shape; lum = E @ np.array([.299, .587, .114])
eyem = cls == 1
ti, bc = samples(R, eyem, per_mm=9)
uv = (R["uv"][T[ti, :3]] * bc[:, :, None]).sum(1); p = (P0[T[ti, :3]] * bc[:, :, None]).sum(1)
px = np.clip((uv[:, 0] * TW).astype(int), 0, TW - 1); py = np.clip(((1 - uv[:, 1]) * TH).astype(int), 0, TH - 1)
q = p[lum[py, px] < 0.25]
# ribbon columns: ROOT = a point on an edge of the open lid's lower boundary (so it moves exactly like the skin), the ribbon hangs from it
skin_tri = T[cls != 1, :3]
lo = P0[skin_tri, 0].min(1); hi = P0[skin_tri, 0].max(1)
def lid_root(x):
    spans = []
    for t in skin_tri[(lo <= x) & (hi >= x)]:
        cr = []
        for a_ in range(3):
            i, j = t[a_], t[(a_ + 1) % 3]
            if (P0[i, 0] - x) * (P0[j, 0] - x) < 0:
                f = (x - P0[i, 0]) / (P0[j, 0] - P0[i, 0]); cr.append((P0[i, 1] + f * (P0[j, 1] - P0[i, 1]), P0[i, 2] + f * (P0[j, 2] - P0[i, 2]), i, j, f))
        if len(cr) == 2: spans.append(tuple(sorted(cr)))
    spans.sort(key=lambda s_: -s_[1][0]); low = None
    for c0_, c1_ in spans:
        if low is None:
            if 6 < c1_[0] < 22: low = c0_
        elif c1_[0] >= low[0] - 0.15 and c0_[0] < low[0]: low = c0_
    return low
M = 128
xa, xb = q[:, 0].min() + 0.1, q[:, 0].max() - 0.1
colx = np.linspace(xa, xb, M); frac = (colx - xa) / (xb - xa)        # 0 = outer corner, 1 = inner end
bot = np.array([np.percentile(q[np.abs(q[:, 0] - x) < 0.6, 1], 3) if (np.abs(q[:, 0] - x) < 0.6).sum() > 4 else np.nan for x in colx])
top = np.array([np.percentile(q[np.abs(q[:, 0] - x) < 0.6, 1], 97) if (np.abs(q[:, 0] - x) < 0.6).sum() > 4 else np.nan for x in colx])
for arr in (bot, top):
    okk = ~np.isnan(arr); arr[:] = np.interp(colx, colx[okk], arr[okk])
    for _ in range(2): arr[1:-1] = 0.25 * arr[:-2] + 0.5 * arr[1:-1] + 0.25 * arr[2:]
roots = [lid_root(x) for x in colx]
ra = np.zeros(M, int); rb = np.zeros(M, int); rf = np.zeros(M); R0 = np.zeros((M, 3))
for i, r in enumerate(roots):
    if r is None or abs(r[0] - top[i]) > 3.0:                       # no usable lid edge here: hang from the nearest lid vertex
        m_ = np.where(front)[0]; j = m_[np.argmin((P0[m_, 0] - colx[i]) ** 2 + (P0[m_, 1] - top[i]) ** 2)]; ra[i] = rb[i] = j; rf[i] = 0; R0[i] = (colx[i], top[i], P0[j, 2])
    else:
        ra[i], rb[i], rf[i] = r[2], r[3], r[4]; R0[i] = (colx[i], r[0], r[1])
root_move = (Pn[ra] - P0[ra]) * (1 - rf[:, None]) + (Pn[rb] - P0[rb]) * rf[:, None]
Zd = height(P0, cls == 1); vd = Zd > -1e8; Zds, _ = gauss(Zd, vd, 1.0); Zd = np.where(vd, Zd, Zds)
taper0 = np.minimum(1, 0.2 + frac / 0.08)
near_edge = []
for i, x in enumerate(colx):
    ys_ = [r_[0] for r_ in (lid_root(x - 0.3), lid_root(x - 0.15), lid_root(x + 0.15), lid_root(x + 0.3)) if r_ is not None and abs(r_[0] - top[i]) < 3.0]
    near_edge.append(max(ys_ + [R0[i, 1], top[i]]))
ytop = np.array(near_edge) + 0.25
for _ in range(4): ytop[1:-1] = np.maximum(ytop[1:-1], 0.25 * ytop[:-2] + 0.5 * ytop[1:-1] + 0.25 * ytop[2:])
Zsk0 = height(P0, cls != 1)
skin_near = np.max([samp(np.where(Zsk0 > -1e8, Zsk0, -1e3), colx + ox, ytop + oy) for ox in (-0.35, 0, 0.35) for oy in (-0.1, -0.45)], axis=0)
skin_near = np.where((skin_near > -100) & (skin_near < R0[:, 2] + 2.0), skin_near, -1e3)
ybot = np.minimum(bot, ytop - 0.15); ybot = ytop - (ytop - ybot) * taper0 * np.clip(0.15 + (1 - frac) / 0.09, 0, 1)
width0 = ytop - ybot
zt = np.maximum(np.maximum(R0[:, 2], samp(Zd, colx, ytop)), skin_near) + 0.35
open_top = np.c_[colx, ytop, zt]
Zany = np.max([samp(np.where(Zsk0 > -1e8, Zsk0, -1e3), colx + ox, ytop + oy) for ox in (-0.5, 0, 0.5) for oy in (-1.2, -0.7, -0.3, 0.0)], axis=0)
Zany = np.where(Zany < zt + 1.5, Zany, -1e3)
Zball = np.max([samp(Zd, colx + ox, yy) for ox in (-0.5, 0, 0.5) for yy in (ytop, (ytop + ybot) / 2, ybot)], axis=0)
zt = np.maximum(np.maximum(zt, Zany + 0.5), Zball + 0.5)
for _ in range(4): zt[1:-1] = np.maximum(zt[1:-1], 0.25 * zt[:-2] + 0.5 * zt[1:-1] + 0.25 * zt[2:])
open_top = np.c_[colx, ytop, zt + 0.15]
if LASH2:
    # the lower edge (the eye aperture) keeps the painted shape; character is added upwards only: a smooth fuller outer third (separate points were tried and read as notches)
    extra = 0.55 * sm(0.0, 0.22, frac) ** 1.3 * (1 - sm(0.26, 0.62, frac))
    ytop_l = ytop + extra
    thin = 1 - 0.45 * sm(0.55, 0.92, frac)                                  # finer towards the nose
    ybot = np.where(frac > 0.5, ytop - (ytop - ybot) * thin, ybot)
    tipw = np.clip(frac / 0.045, 0.04, 1) * np.clip((1 - frac) / 0.10, 0.04, 1)   # sharp at both ends
    wd = ytop - ybot
    for lo_, hi_, d_ in ((0.17, frac < 0.17, frac), (0.14, frac > 0.86, 1 - frac)):     # both ends are clean wedges, no bumps from the paint trace
        wref = np.interp(lo_ if d_ is frac else 1 - lo_, frac, wd)
        wd = np.where(hi_, wref * np.clip(d_ / lo_, 0.03, 1) ** (0.5 if d_ is frac else 0.8), wd)      # outer end stays a little fuller: covers the corner
    ybot = ytop - wd
    Zup = np.max([samp(np.where(Zsk0 > -1e8, Zsk0, -1e3), colx + ox, ytop_l + oy) for ox in (-0.35, 0, 0.35) for oy in (-0.3, 0.0)], axis=0)
    zt = np.where((Zup > -100) & (Zup < zt + 1.5), np.maximum(zt, Zup + 0.45), zt)
    for _ in range(40): zt[1:-1] = np.where(frac[1:-1] > 0.72, np.maximum(zt[1:-1], 0.5 * zt[:-2] + 0.5 * zt[2:]), zt[1:-1])   # no depth jitter at the nose end
    open_top = np.c_[colx, ytop_l, zt + 0.15]
tip = (frac < 0.12) | (frac > 0.86)
yb_s = ybot.copy()
for _ in range(10): yb_s[1:-1] = 0.25 * yb_s[:-2] + 0.5 * yb_s[1:-1] + 0.25 * yb_s[2:]
ybot = ybot if LASH2 else np.where(tip, np.minimum(yb_s, ytop - 0.1), ybot)
open_bot = np.c_[colx, ybot, np.maximum(samp(Zd, colx, ybot) + 0.5, zt - 0.6)]
open_mid = np.c_[colx, (ytop + ybot) / 2, np.maximum(samp(Zd, colx, (ytop + ybot) / 2) + 0.5, zt - 0.25)]

if LASH2:                                                              # the hair-thin nose tip must not cut into the skin at rest
    for row_ in (open_bot, open_mid): row_[frac > 0.93, 2] = np.maximum(row_[frac > 0.93, 2], open_top[frac > 0.93, 2])

# closed: the top row stays welded to the travelling lid edge; the ribbon below it narrows to a tapered stroke
root1 = R0 + root_move
rx = root1[:, 0].copy()
ry = arc(rx) + 0.5 * (1 - sm(0.0, 0.15, frac))                        # closed stroke hangs on the (now smooth) closed lid edge
w1 = np.mean(width0[20:100]) * K_WIDTH * np.clip(frac / 0.22, 0.12, 1) ** 0.8 * np.clip((1 - frac) / 0.22, 0.1, 1) ** 0.8 * (1.15 - 0.3 * frac)
Zc = height(Pn, cls != 1); vc = Zc > -1e8; Zcs, _ = gauss(Zc, vc, 1.0); Zc = np.where(vc, Zc, Zcs)
zline = np.max([samp(Zc, rx, ry + o) for o in (0.5, 0.0, -0.6, -1.2)], axis=0)
for _ in range(4): zline[1:-1] = np.maximum(zline[1:-1], 0.25 * zline[:-2] + 0.5 * zline[1:-1] + 0.25 * zline[2:])
for _ in range(2): zline[1:-1] = np.maximum(zline[1:-1], 0.25 * zline[:-2] + 0.5 * zline[1:-1] + 0.25 * zline[2:])
if LASH2:
    # closing: the outer end is drawn in along the lid edge (it used to run far back round the side of the face), thickest in the outer third,
    # fine at both ends
    if OUT == "E12":                                                    # E1.2-A only; cancelled from E1.2-B on (it exposed eyeball slivers)
        XO = -13.6
        rx = np.where(frac < 0.3, np.maximum(rx, XO + (rx - rx.min()) * (rx[int(0.3 * (M - 1))] - XO) / (rx[int(0.3 * (M - 1))] - rx.min())), rx)
    ry = arc(rx)
    wmax = 1.45
    w1 = wmax * np.clip(frac / 0.26, 0, 1) ** 0.75 * (1 - 0.5 * sm(0.34, 0.85, frac)) * np.clip((1 - frac) / 0.16, 0, 1) ** 0.8 + 0.04
    zline = np.max([samp(Zc, rx, ry + o) for o in (0.5, 0.0, -0.6, -1.2, -1.8)], axis=0)
    for _ in range(6): zline[1:-1] = np.maximum(zline[1:-1], 0.25 * zline[:-2] + 0.5 * zline[1:-1] + 0.25 * zline[2:])
    w1 = w1 + 0
closed_top = np.c_[rx, ry + 0.3, zline + 0.45]
closed_mid = np.c_[rx, ry + 0.3 - (w1 + 0.1) * 0.5, zline + 0.45]
closed_bot = np.c_[rx, ry + 0.2 - w1, zline + 0.45]
if LASH2:                                                              # overlap a little further onto the lid so no eyeball slivers open between lid and band while closing
    up_ = 0.35 * sm(0.03, 0.15, frac) * (1 - sm(0.45, 0.7, frac)); closed_top[:, 1] += up_; closed_mid[:, 1] += 0.5 * up_
V0 = np.vstack([open_bot, open_mid, open_top]); V1 = np.vstack([closed_bot, closed_mid, closed_top])
tris = []
for r in range(2):
    for i in range(M - 1):
        a, b_, c, d_ = r * M + i, r * M + i + 1, (r + 1) * M + i, (r + 1) * M + i + 1
        tris += [(a, c, b_), (b_, c, d_)]
anchor = [(int(ids[ra[i % M]]), int(ids[rb[i % M]]), float(rf[i % M])) for i in range(3 * M)]

# ---------------- crease: the painted line becomes its own thin strip that travels only CREASE of the lid motion -------------
CREASE = float(sys.argv[4]) if len(sys.argv) > 4 else 0.35
CM, CR = 64, 5; HW = 1.35                                              # columns, rows, half width (mm)
cxs = np.linspace(line_x0, line_x1, CM); cys = np.polyval(line_fit, cxs)
Zf0 = height(P0, cls != 1); v0_ = Zf0 > -1e8; Zf0s, _ = gauss(Zf0, v0_, 0.8); Zf0 = np.where(v0_, Zf0, Zf0s)
motion = np.polyval(np.polyfit(ex[okc], (arc(ex) - np.array([lid_edge_exact(P0, x) for x in ex]))[okc], 3), np.clip(cxs, -15, 21))
rows = np.linspace(-1, 1, CR)
C0 = np.array([[x, y + r * HW, 0] for r in rows for x, y in zip(cxs, cys)]); C0[:, 2] = np.max([samp(Zf0, C0[:, 0] + ox, C0[:, 1] + oy) for ox in (-0.3, 0, 0.3) for oy in (-0.3, 0, 0.3)], axis=0) + 0.12
C1 = C0.copy(); C1[:, 1] += np.tile(CREASE * motion, CR)
Zf1 = height(Pn, cls != 1); v1_ = Zf1 > -1e8; Zf1s, _ = gauss(Zf1, v1_, 0.8); Zf1 = np.where(v1_, Zf1, Zf1s)
C1[:, 2] = np.max([samp(Zf1, C1[:, 0] + ox, C1[:, 1] + oy) for ox in (-0.3, 0, 0.3) for oy in (-0.4, 0, 0.4)], axis=0) + 0.2
# stay in front of the skin all through the blink (same lift on the rest and closed positions)
lift = np.zeros(len(C0))
for wv in (0.0, 0.1, 0.25, 0.4, 0.5, 0.6, 0.75, 0.9, 1.0):
    Pw = P0 + (Pn - P0) * wv; Zw = height(Pw, cls != 1); Zw = np.where(Zw > -1e8, Zw, -1e3); Cw = C0 + (C1 - C0) * wv
    need_ = np.max([samp(Zw, Cw[:, 0] + ox, Cw[:, 1] + oy) for ox in (-0.2, 0.2) for oy in (-0.3, 0.3)], axis=0) + 0.2 - Cw[:, 2]
    lift = np.maximum(lift, np.where(need_ < 4, need_, 0))
L2 = lift.reshape(CR, CM)
for _ in range(3): L2[:, 1:-1] = np.maximum(L2[:, 1:-1], 0.25 * L2[:, :-2] + 0.5 * L2[:, 1:-1] + 0.25 * L2[:, 2:])
C0[:, 2] += L2.ravel(); C1[:, 2] += L2.ravel()
print(f"crease strip: travels {CREASE:.2f} of the lid edge ({CREASE * motion[CM // 2]:.1f} mm mid-lid); depth lift max {L2.max():.2f} mm")
def surf_normal(Zg, pts):
    Zs_, _ = gauss(Zg, np.ones_like(Zg, dtype=bool), 1.2); gy2, gx2 = np.gradient(Zs_, STEP)
    nn_ = np.c_[-samp(gx2, pts[:, 0], pts[:, 1]), -samp(gy2, pts[:, 0], pts[:, 1]), np.ones(len(pts))]; return nn_ / np.linalg.norm(nn_, axis=1)[:, None]
CN0 = surf_normal(Zf0, C0); CN1 = surf_normal(Zf1, C1)
lidv = np.where(front)[0]
canchor = [int(ids[lidv[np.argmin(((P0[lidv, :2] - C0[k, :2]) ** 2).sum(1))]]) for k in range(len(C0))]
cuv = np.array([[(k % CM) / (CM - 1), (k // CM) / (CR - 1)] for k in range(len(C0))])
ctris = []
for r in range(CR - 1):
    for i in range(CM - 1):
        a, b_, c, d_ = r * CM + i, r * CM + i + 1, (r + 1) * CM + i, (r + 1) * CM + i + 1
        ctris += [(a, c, b_), (b_, c, d_), (a, b_, c), (b_, d_, c)]

if LASH2 and OUT != "E12":      # outer tip: take E1.1's outline back (the sharper E1.2-A tip left extra eyeball slivers), blending into the new wing
    base_ = open(ROOT + "Library/E11/D.bin", "rb").read(); o_ = 4 + struct.unpack_from("<i", base_, 0)[0] * 28 + 4
    rec = np.array([struct.unpack_from("<6f", base_, o_ + 36 * k) for k in range(3 * M)])
    P0_, P1_ = (rec[:, :3] - ec) * 1000, (rec[:, 3:] - ec) * 1000
    keep_ = np.tile(1 - sm(0.07, 0.2, frac), 3)[:, None]
    V0 = V0 * (1 - keep_) + P0_ * keep_; V1 = V1 * (1 - keep_) + P1_ * keep_

# ---------------- E1.2-D: one variable = how far the LOWER lid rises. The upper lid's closed target moves by the same amount, so they still meet ----
# lower lid of C already rises; its whole displacement is scaled by s (direction and falloff kept, corners stay), upper lid / lash / crease follow
LOWER = {"E12D1": ("add", 0.04), "E12D2": ("add", 0.07), "E12L7": ("total", 0.07)}
OPEN_MM = 25.8                                                           # measured open height at the eye centre (e12c/aperture.csv)
lower = skinv & ~sheetv & (D[:, 1] > 0.3) & (P0[:, 1] < 4)
lx = np.arange(-24, 31.01, 1.0)
rim = np.full(len(lx), np.nan); rimz = np.full(len(lx), np.nan)
for i_, x in enumerate(lx):
    m_ = np.where(lower & (np.abs(P0[:, 0] - x) < 1.5) & (P0[:, 2] > -9))[0]
    if len(m_) > 4:
        top_ = m_[P0[m_, 1] >= np.percentile(P0[m_, 1], 90)]; rim[i_] = np.median(D[top_, 1]); rimz[i_] = np.median(D[top_, 2])
okr = ~np.isnan(rim); rim = np.interp(lx, lx[okr], rim[okr], left=0, right=0); rimz = np.interp(lx, lx[okr], rimz[okr], left=0, right=0)
for _ in range(6):
    for a_ in (rim, rimz): a_[1:-1] = 0.25 * a_[:-2] + 0.5 * a_[1:-1] + 0.25 * a_[2:]
CUR = float(np.interp(0.0, lx, rim))
s_low = 1.0
if OUT in LOWER:
    mode, pct = LOWER[OUT]; s_low = 1 + pct * OPEN_MM / CUR if mode == "add" else pct * OPEN_MM / CUR
print(f"lower lid: rim rise at the centre {CUR:.2f} mm = {100 * CUR / OPEN_MM:.1f}% of the open height; scale {s_low:.3f} -> {CUR * s_low:.2f} mm")
Pl = P1.copy()
if s_low != 1.0:
    li = np.where(lower)[0]; Pl[li] = P0[li] + D[li] * s_low
    shift = lambda x: np.c_[(s_low - 1) * np.interp(x, lx, rim), (s_low - 1) * np.interp(x, lx, rimz)]    # (y, z)
    ui_ = np.where(upper & (P0[:, 2] > -9))[0]
    h_ = Pn[ui_, 1] - np.interp(Pn[ui_, 0], ex, arc(ex))
    Pn[ui_, 1:] += shift(Pn[ui_, 0]) * (1 - sm(3.0, 16.0, h_))[:, None]
    Pn[li] = Pl[li]
    for row_ in range(3): V1[row_ * M:(row_ + 1) * M, 1:] += shift(V1[row_ * M:(row_ + 1) * M, 0])
    C1[:, 1:] += CREASE * shift(C1[:, 0])
if OUT == "E12E1":                                                        # E1.2-E1: lower-lid / cheek displacement field, falls off with skin-surface distance from the lower margin
    sys.path.insert(0, "D:/Unity Project/RailwayRenaissance/tools/SuiyueHairV2/e12e"); import field
    G0_, G1_ = 3.0, 32.0
    msrc = np.zeros(n, bool); msrc[np.unique(T[cls == 3, :3])] = True; msrc &= lower
    wlow, Graw, Gfin, skin_ = field.weights(P0, T, cls, msrc, G0_, G1_)
    li = np.where(lower)[0]; Pn[li] = P0[li] + D[li] * wlow[li, None]
    print(f"E1: lower-field weight G0={G0_} G1={G1_}; sources {msrc.sum()}, lower verts {len(li)}, moved by >0.05 mm vs D0: {(np.linalg.norm(Pn[li] - P1[li], axis=1) > 0.05).sum()}")
    np.savez(ROOT + "Library/E11/e1_weights.npz", w=wlow, G=Graw, Gf=Gfin, lower=lower)
if OUT == "E12F2":                                                        # E1.2-F2: outer-canthus closure refinement (lower lid closed target only), see e12f2/field2.py
    sys.path.insert(0, "D:/Unity Project/RailwayRenaissance/tools/SuiyueHairV2/e12f2"); import field2
    dF2, wF2 = field2.delta(P0, T, cls, lower, ids, R["isl"], P1)
    li = np.where(wF2 > 1e-4)[0]; Pl[li] = P1[li] + dF2[li]; Pn[li] = Pl[li]
    print(f"F2: lower-lid outer-end refinement moves {len(li)} verts, max {np.linalg.norm(dF2, axis=1).max():.3f} mm {field2.PAR}")
    np.savez(ROOT + "Library/E11/f2_delta.npz", d=dF2, w=wF2, ids=ids)
np.savez(ROOT + f"Library/E11/lids_{OUT}.npz", P0=P0, P1=np.where(upper[:, None] | lower[:, None], np.where(lower[:, None] & ~upper[:, None], Pn if OUT == "E12E1" else Pl, Pn), P1), upper=upper, lower=lower, V0=V0, V1=V1, rim_x=lx, rim=rim * s_low, scale=s_low)

# ---------------- export -------------------------------------------------------------------------------------------------
changed = np.where((upper & ((np.linalg.norm(Pn - P1, axis=1) > 1e-3) | (np.linalg.norm(NrmS - N0, axis=1) > 1e-3))) | (lower & (np.linalg.norm(Pn - P1, axis=1) > 1e-3)))[0]
w = lambda v: (v / 1000.0 + ec).astype("<f4")
with open(ROOT + f"Library/E11/{OUT}.bin", "wb") as f:
    f.write(struct.pack("<i", len(changed)))
    for i in changed: f.write(struct.pack("<i", int(ids[i])) + w(Pn[i]).tobytes() + NrmS[i].astype("<f4").tobytes())
    f.write(struct.pack("<i", len(V0)))
    for k in range(len(V0)): f.write(w(V0[k]).tobytes() + w(V1[k]).tobytes() + struct.pack("<iif", *anchor[k]))
    f.write(struct.pack("<i", len(tris)))
    for t in tris: f.write(struct.pack("<iii", *t))
    f.write(struct.pack("<i", len(C0)))
    for k in range(len(C0)): f.write(w(C0[k]).tobytes() + w(C1[k]).tobytes() + CN0[k].astype("<f4").tobytes() + CN1[k].astype("<f4").tobytes() + struct.pack("<iff", canchor[k], *cuv[k]))
    f.write(struct.pack("<i", len(ctris)))
    for t in ctris: f.write(struct.pack("<iii", *t))

# ---------------- numbers ------------------------------------------------------------------------------------------------
def groove(P):
    G = height(P, cls != 1); out = []
    for x in (-12, -6, 0, 6, 12):
        i = int((x - GX[0]) / STEP); col = G[:, i]; e = np.interp(x, xs, edge1); m = (GY > e + 1) & (GY < e + 10) & (col > -1e8)
        c = np.polyfit(GY[m], col[m], 2); r = col[m] - np.polyval(c, GY[m]); out.append(round(float(r.max() - r.min()), 2))
    return out
z = np.load(ROOT + "Library/E11/line.npz"); lv = np.unique(T[z["ti"], :3])
def jitter(P):
    d = (P - P0)[lv, 1]; q_ = P0[lv]; x, y = q_[:, 0] / 20, (q_[:, 1] - 16) / 6; B = np.stack([x ** i * y ** j for i in range(5) for j in range(5 - i)], 1)
    c = np.linalg.lstsq(B, d, rcond=None)[0]; r = d - B @ c; return [round(float(np.sqrt((r ** 2).mean())), 3), round(float(np.abs(r).max()), 3)]
info = dict(k_width=K_WIDTH, bulge_mm=BULGE, skin_verts_changed=int(len(changed)), band_verts=len(V0), band_tris=len(tris),
            max_extra_move_mm=round(float(np.linalg.norm(Pn - P1, axis=1).max()), 2), mean_extra_move_mm=round(float(np.linalg.norm((Pn - P1)[changed], axis=1).mean()), 2),
            lid_edge_shift_mm_max=round(float(np.abs(edge1 - envelope(P1, upper & (P1[:, 2] > -9) & (np.abs(D[:, 1]) > 3) & (P0[:, 1] > 0), xs))[(xs > -16) & (xs < 20)].max()), 2),
            crease_line_motion_jitter_rms_max_mm=dict(C=jitter(P1), D=jitter(Pn)), closed_groove_mm_x_m12_to_12=dict(C=groove(P1), D=groove(Pn)),
            band_open_width_mm=round(float(np.mean(width0[20:100])), 2), band_closed_width_mm=round(float(w1.max()), 2))
json.dump(info, open(ROOT + f"Library/E11/design_{OUT}.json", "w"), indent=1)
print(json.dumps(info))

# ---------------- lab textures: skin albedo with the LEFT painted line removed + the strip textures (D 0.75, Ds 0.45 of the original line) ----
if OUT == "D":
    A = Image.open(ROOT + "Assets/Models/Characters/Suiyue/Textures/Suiyue_Meshy_Body_Albedo.png").convert("RGB"); AW, AH = A.size
    a = np.asarray(A).astype(float)
    mask = np.zeros((AH, AW), np.uint8)
    u2 = z["uv"][z["w"] > 0.035]
    mask[np.clip(((1 - u2[:, 1]) * AH).astype(int), 0, AH - 1), np.clip((u2[:, 0] * AW).astype(int), 0, AW - 1)] = 255
    mk = Image.fromarray(mask).filter(ImageFilter.MaxFilter(29)).filter(ImageFilter.GaussianBlur(5)); mk = np.asarray(mk).astype(float)[..., None] / 255
    # local skin colour: blur that ignores the dark line pixels
    keep = (mk[..., 0] < 0.02).astype(float)
    def blur(ch, r=28):
        for ax in (0, 1):
            pad = [(r + 1, r) if k == ax else (0, 0) for k in range(2)]; c = np.cumsum(np.pad(ch, pad, mode="edge"), axis=ax, dtype=np.float64)
            ch = (np.take(c, range(2 * r + 1, c.shape[ax]), axis=ax) - np.take(c, range(0, c.shape[ax] - 2 * r - 1), axis=ax)) / (2 * r + 1)
        return ch
    den = np.maximum(blur(keep), 1e-3)
    skin = np.stack([blur(a[..., c] * keep) / den for c in range(3)], -1)
    mk = np.clip(mk * 1.6, 0, 1); out = a * (1 - mk) + skin * mk
    Image.fromarray(np.clip(out, 0, 255).astype(np.uint8)).save(ROOT + "Library/E11/body_clean.png")
    print("clean albedo: changed pixels", int((np.abs(out - a).max(-1) > 2).sum()))
    # strip texture: along u the real line colour of that place, across v a soft profile that ends exactly in the local skin colour
    suv = z["uv"]; sw = z["w"]; sx = (P0[T[z["ti"], :3]] * z["bc"][:, :, None]).sum(1)[:, 0]
    px_ = np.clip((suv[:, 0] * AW).astype(int), 0, AW - 1); py_ = np.clip(((1 - suv[:, 1]) * AH).astype(int), 0, AH - 1)
    lum_ = a[py_, px_] @ np.array([.299, .587, .114])
    line_c = []; skin_c = []
    for x in cxs:
        m_ = np.abs(sx - x) < 1.0
        if m_.sum() < 10: m_ = np.argsort(np.abs(sx - x))[:200]
        idx_ = np.arange(len(sx))[m_]; dark = idx_[lum_[idx_] <= np.percentile(lum_[idx_], 10)]
        line_c.append(np.median(a[py_[dark], px_[dark]], axis=0)); skin_c.append(np.median(skin[py_[idx_], px_[idx_]], axis=0))
    line_c = np.array(line_c); skin_c = np.array(skin_c)
    for _ in range(6): line_c[1:-1] = 0.25 * line_c[:-2] + 0.5 * line_c[1:-1] + 0.25 * line_c[2:]; skin_c[1:-1] = 0.25 * skin_c[:-2] + 0.5 * skin_c[1:-1] + 0.25 * skin_c[2:]
    u_ = np.linspace(0, 1, 512); v_ = np.linspace(-1, 1, 128)
    lc = np.stack([np.interp(u_, np.linspace(0, 1, CM), line_c[:, c]) for c in range(3)], -1); sc = np.stack([np.interp(u_, np.linspace(0, 1, CM), skin_c[:, c]) for c in range(3)], -1)
    endf = np.clip(np.minimum(u_, 1 - u_) / 0.14, 0, 1)
    for nm, strength in (("crease_D", 0.75), ("crease_Ds", 0.45)):
        prof = np.exp(-(v_[:, None] / 0.36) ** 2) * (1 - sm(0.7, 0.95, np.abs(v_[:, None]))) * endf[None, :] * strength
        img = sc[None] * (1 - prof[..., None]) + lc[None] * prof[..., None]
        Image.fromarray(np.clip(img[::-1], 0, 255).astype(np.uint8)).save(ROOT + f"Library/E11/{nm}.png")

# ---------------- E1.2-A candidate B: short tapered line as a MULTIPLY tint (linear values), faded by a material property -----------------
if OUT == "E12":                                                          # (texture shared by E1.2-A and -B)
    A = Image.open(ROOT + "Assets/Models/Characters/Suiyue/Textures/Suiyue_Meshy_Body_Albedo.png").convert("RGB")
    Ds_ = np.asarray(Image.open(ROOT + "Library/E11/crease_Ds.png").convert("RGB")).astype(float)[::-1] / 255   # row 0 = v -1
    lin = lambda c: np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)
    H_, W_ = Ds_.shape[:2]; u_ = np.linspace(0, 1, W_); v_ = np.linspace(-1, 1, H_)
    skinc = Ds_[0]                                                         # outermost row of the Ds strip texture is pure local skin
    mid = Ds_[np.argmin(np.abs(v_))]; endf = np.clip(np.minimum(u_, 1 - u_) / 0.14, 0, 1)
    linec = skinc + (mid - skinc) / np.maximum(0.45 * endf[:, None] * np.exp(-(v_[np.argmin(np.abs(v_))] / 0.36) ** 2), 0.05)
    linec = np.clip(np.where((endf > 0.99)[:, None], linec, np.nan), 0, 1)
    for c in range(3): ok_ = ~np.isnan(linec[:, c]); linec[:, c] = np.interp(u_, u_[ok_], linec[ok_, c])
    along = sm(0.02, 0.26, u_) * (1 - sm(0.62, 0.94, u_))                   # short, biased to the outer-middle, fading at both ends
    sig = 0.34 * (0.35 + 0.65 * along)                                      # and getting thinner with it
    prof = np.exp(-(v_[:, None] / sig[None, :]) ** 2) * (1 - sm(0.7, 0.95, np.abs(v_[:, None]))) * along[None, :] * 0.43
    img = skinc[None] * (1 - prof[..., None]) + linec[None] * prof[..., None]
    tint = np.clip(lin(img) / np.maximum(lin(skinc[None]), 1e-3), 0, 1)
    Image.fromarray(np.round(tint[::-1] * 255).astype(np.uint8)).save(ROOT + "Library/E11/crease_B_tint.png")
    print("B tint: darkest", np.round(tint.min((0, 1)), 3), "visible u", np.round(u_[along > 0.1][[0, -1]], 2))
