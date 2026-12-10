"""E1.2-D measurements for D0 / D1 / D2 / L7, in millimetres, Unity world (x relative to the left-eye centre, + = towards the nose; y up; z towards the viewer).
 1. skinned vertex tracks from Library/E11/geo_{v}.bin: upper and lower lid margin at the centre, inner and outer corner, cheek below the eye
 2. aperture from the flat-colour front renders: opening height, lower boundary rise, lash lower edge drop, contact weight and contact height per column
 3. lash top row to nearest skin distance
Run from the project root after SuiyueEyeLabE12D.Run."""
import sys, json, numpy as np
from PIL import Image
exec(open("tools/SuiyueHairV2/e11/geom.py", encoding="utf-8").read().replace("\nmain()\n", "\n"))
sys.path.insert(0, "tools/SuiyueHairV2/e11")
from lib import load as load_region
OUT = "tools/SuiyueHairV2/e12d/"; S_ = "Library/E12D/shots/"; V = ("D0", "D1", "D2", "L7")
res = {}
reg = load_region(); rid = reg["ids"]
z = np.load("Library/E11/lids_E12B.npz"); P0, upper, lower = z["P0"], z["upper"], z["lower"]
D = z["P1"] - P0
def pick(mask, key): i = np.where(mask)[0]; return int(rid[i[np.argmax(key[i])]])
front = P0[:, 2] > -9
pts = {
    "upper_margin_centre": pick(upper & front & (np.abs(P0[:, 0]) < 1.5) & (P0[:, 1] > 0) & (D[:, 1] < -3), -P0[:, 1]),
    "lower_margin_centre": pick(lower & front & (np.abs(P0[:, 0]) < 1.5), P0[:, 1]),
}
ids0, T0, cls0, S0 = load("D0")
ball = np.unique(T0[cls0 == "eye"]); pb = S0["B0"][ball]
skinset = ids0[np.unique(T0[cls0 == "skin"])]
allp = {int(i): S0["B0"][k] for k, i in enumerate(ids0)}
for nm, tgt in (("inner_corner", pb[np.argmax(pb[:, 0])]), ("outer_corner", pb[np.argmin(pb[:, 0])])):
    pts[nm] = int(min(skinset, key=lambda i: np.linalg.norm(allp[int(i)][:2] - tgt[:2])))
chk = np.where(lower & front & (np.abs(P0[:, 0]) < 3) & (np.abs(P0[:, 1] + 28) < 4))[0]
if len(chk): pts["cheek_28mm_below"] = int(rid[chk[np.argmax(P0[chk, 2])]])
MM = 2 * 500 * np.tan(np.radians(4)) / 900
def masks(a):
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    return (g > 120) & (r < 90) & (b < 120), (r > 180) & (g > 90) & (g < 190) & (b < 70)
img = lambda n: np.asarray(Image.open(S_ + n + ".png").convert("RGB")).astype(int)
e0, _ = masks(img("D0_pF_000")); cols = np.where(e0.any(0))[0]; x0, x1 = cols.min(), cols.max()
STATIONS = {"inner": 0.12, "mid_inner": 0.3, "centre": 0.5, "mid_outer": 0.7, "outer": 0.88}          # screen left = nose side
for v in V:
    ids, T, cls, S = load(v); ix = {int(i): k for k, i in enumerate(ids)}
    states = [p for p in range(0, 101, 5)]
    tr = {n: [(S[f"B{p}"][ix[i]] - S["B0"][ix[i]]).round(3).tolist() for p in states] for n, i in pts.items() if i in ix}
    ap = {}
    for st, f in STATIONS.items():
        x = int(x0 + f * (x1 - x0)); col = slice(x - 5, x + 6)
        h, low, up = [], [], []
        for w in range(101):
            eye, band = masks(img(f"{v}_pF_{w:03d}"))
            h.append(float(np.median(eye[:, col].sum(0)) * MM))
            ys = [np.where(eye[:, c])[0] for c in range(col.start, col.stop)]; yb = [np.where(band[:, c])[0] for c in range(col.start, col.stop)]
            low.append(float(np.median([y.max() for y in ys if len(y)])) if any(len(y) for y in ys) else None)
            up.append(float(np.median([y.max() for y in yb if len(y)])) if any(len(y) for y in yb) else None)
        contact = next((w for w in range(101) if h[w] <= 0.15), None)
        low_rise = [None if l is None else (low[0] - l) * MM for l in low]
        ap[st] = dict(open_mm=h[0], height=h, lower_rise=low_rise, upper_drop=[(u - up[0]) * MM for u in up],
                      contact_weight=contact, contact_height_above_open_lower_lid_mm=None if contact is None else (low[0] - up[contact]) * MM,
                      closed_line_height_above_open_lower_lid_mm=(low[0] - up[100]) * MM)
    # lash top row to skin
    lv = np.unique(T[cls == "lash"]); lv = lv[np.argsort(ids[lv])]; M = len(lv) // 3; sk = T[cls == "skin"]
    def ptri(p, a, b, c):
        ab, ac, ap_ = b - a, c - a, p - a
        d1, d2 = (ab * ap_).sum(1), (ac * ap_).sum(1); bp = p - b; d3, d4 = (ab * bp).sum(1), (ac * bp).sum(1); cp = p - c; d5, d6 = (ab * cp).sum(1), (ac * cp).sum(1)
        va, vb, vc = d3 * d6 - d5 * d4, d5 * d2 - d1 * d6, d1 * d4 - d3 * d2; s = va + vb + vc; den = 1 / np.where(np.abs(s) < 1e-12, 1e-12, s)
        q = a + ab * (vb * den)[:, None] + ac * (vc * den)[:, None]
        d = np.where((va >= 0) & (vb >= 0) & (vc >= 0), np.linalg.norm(p - q, axis=1), 1e9)
        for u_, w_ in ((a, b), (b, c), (c, a)):
            e = w_ - u_; t = np.clip(((p - u_) * e).sum(1) / np.maximum((e * e).sum(1), 1e-12), 0, 1); d = np.minimum(d, np.linalg.norm(p - (u_ + e * t[:, None]), axis=1))
        return d.min()
    lash = {}
    for p in (0, 50, 85, 100):
        P = S[f"B{p}"]; a, b, c = P[sk[:, 0]], P[sk[:, 1]], P[sk[:, 2]]
        d = [ptri(P[lv[2 * M + i]], a, b, c) for i in range(4, M - 4, 3)]
        lash[f"B{p}"] = dict(mean=float(np.mean(d)), max=float(np.max(d)))
    res[v] = dict(weights=states, tracks=tr, aperture=ap, lash_top_to_skin_mm=lash)
json.dump(res, open(OUT + "measure.json", "w"))
H = res["D0"]["aperture"]["centre"]["open_mm"]
print(f"open height at centre {H:.1f} mm")
for v in V:
    r = res[v]; a = r["aperture"]
    t = r["tracks"]; end = lambda n: np.array(t[n][-1]) if n in t else None
    print(f"== {v}")
    for n in t: print(f"   {n:20s} at 100%: dx {t[n][-1][0]:+6.2f} dy {t[n][-1][1]:+6.2f} dz {t[n][-1][2]:+6.2f} (|{np.linalg.norm(t[n][-1]):.2f}|)")
    c = a["centre"]
    print(f"   centre opening mm at w 0/25/50/75/85/90: " + " ".join(f"{c['height'][w]:.1f}" for w in (0, 25, 50, 75, 85, 90)))
    print(f"   lower boundary rise mm w 25/50/75/85: " + " ".join(f"{c['lower_rise'][w]:.1f}" for w in (25, 50, 75, 85)) + f"  upper(lash) drop w 25/50/75/100: " + " ".join(f"{c['upper_drop'][w]:.1f}" for w in (25, 50, 75, 100)))
    print("   contact weight / contact height / final line height (mm above the open lower lid): " + "; ".join(f"{k} {a[k]['contact_weight']} / {a[k]['contact_height_above_open_lower_lid_mm'] and round(a[k]['contact_height_above_open_lower_lid_mm'],1)} / {a[k]['closed_line_height_above_open_lower_lid_mm']:.1f}" for k in STATIONS))
    print("   lash top to skin mean/max:", {k: (round(x['mean'], 2), round(x['max'], 2)) for k, x in r["lash_top_to_skin_mm"].items()})
