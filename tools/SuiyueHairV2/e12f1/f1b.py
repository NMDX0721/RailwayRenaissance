"""F1-B: five fixed cross-sections (plane x = const, profile in y/z) of the D0 lab mesh, Blink 0/50/75/85/90/95/100 %: relative depths, true 3D gaps, lash root / protrusion, disc outside the skin wrap."""
import json
exec(open("tools/SuiyueHairV2/e12f1/common.py", encoding="utf-8").read())
from PIL import Image, ImageDraw, ImageFont
font = lambda s: ImageFont.truetype("C:/Windows/Fonts/arial.ttf", s)
STAT = {"inner corner (x=27)": 27.0, "nasal quarter (x=18)": 18.0, "centre (x=6.5)": 6.5, "outer quarter (x=-5)": -5.0, "outer corner (x=-14)": -14.0}
STATES = [0, 50, 75, 85, 90, 95, 100]
def section(P, tri_idx, x0):
    """segments (y0,z0,y1,z1) where the plane x=x0 cuts the given triangles"""
    segs = []
    for t in tri_idx:
        a, b, c = P[T[t]]; pts = []
        for p, q in ((a, b), (b, c), (c, a)):
            if (p[0] - x0) * (q[0] - x0) < 0 or abs(p[0] - x0) < 1e-9 and abs(q[0] - x0) >= 1e-9:
                s = (x0 - p[0]) / (q[0] - p[0]); pts.append(p + s * (q - p))
        if len(pts) >= 2: segs.append((pts[0][1], pts[0][2], pts[1][1], pts[1][2]))
    return np.array(segs) if segs else np.zeros((0, 4))
def zat(segs, y):
    """z of the section at height y: max over segments that span y (front-most surface point)"""
    best = None
    for y0, z0, y1, z1 in segs:
        lo, hi = min(y0, y1), max(y0, y1)
        if lo - 1e-9 <= y <= hi + 1e-9:
            z = z0 if abs(y1 - y0) < 1e-9 else z0 + (y - y0) / (y1 - y0) * (z1 - z0)
            best = z if best is None else max(best, z)
    return best
idx = {k: np.where(LAB == k)[0] for k in COL}
skin_idx = np.concatenate([idx[k] for k in ("upper lid", "lower lid", "margin/end wall", "other skin", "sheet")])
res = {}; panels = {}
for sname, x0 in STAT.items():
    for w in STATES:
        P = S[f"B{w}"]; sec = {k: section(P, idx[k], x0) for k in COL}
        up = sec["upper lid"]; lo = sec["lower lid"]; dsc = sec["eye"]; lash = sec["lash"]
        # lid edges: lowest point of the upper-lid section / highest point of the lower-lid section (front half: z within 6 mm of the disc front)
        def edge(segs, lowest):
            if len(segs) == 0: return None
            pts = np.concatenate([segs[:, :2], segs[:, 2:]]); i = np.argmin(pts[:, 0]) if lowest else np.argmax(pts[:, 0]); return pts[i]
        yu = edge(up, True); yl = edge(lo, False)
        r = dict(station=sname, blink=w)
        if yu is not None:
            r["upper_edge_y_z"] = yu.round(2).tolist(); zd = zat(dsc, yu[0]); r["upper_edge_depth_vs_disc_mm"] = None if zd is None else round(float(yu[1] - zd), 2)
        if yl is not None:
            r["lower_edge_y_z"] = yl.round(2).tolist(); zd = zat(dsc, yl[0]); r["lower_edge_depth_vs_disc_mm"] = None if zd is None else round(float(yl[1] - zd), 2)
        if yu is not None and yl is not None:
            r["gap_3d_mm"] = round(float(np.hypot(*(yu - yl))), 2); r["apparent_front_gap_mm(y_up - y_low)"] = round(float(yu[0] - yl[0]), 2); r["depth_offset_z_up_minus_low_mm"] = round(float(yu[1] - yl[1]), 2)
        if len(lash) and yu is not None:
            lp = np.concatenate([lash[:, :2], lash[:, 2:]]); dl = np.linalg.norm(lp - yu, axis=1); r["lash_root_to_upper_edge_mm"] = round(float(dl.min()), 2)
            r["lash_forward_of_upper_edge_mm"] = round(float(lp[:, 1].max() - yu[1]), 2); r["lash_y_range"] = [round(float(lp[:, 0].min()), 2), round(float(lp[:, 0].max()), 2)]
        # disc outside the skin wrap: disc z above the skin z at the same height where skin covers the disc
        worst = 0.0; wy = None
        if len(dsc):
            skin_sec = np.concatenate([sec[k] for k in ("upper lid", "lower lid", "margin/end wall", "other skin", "sheet") if len(sec[k])]) if any(len(sec[k]) for k in ("upper lid", "lower lid", "margin/end wall", "other skin", "sheet")) else np.zeros((0, 4))
            dp = np.concatenate([dsc[:, :2], dsc[:, 2:]])
            for y_, z_ in dp[:: max(1, len(dp) // 120)]:
                if yu is not None and yl is not None and yl[0] <= y_ <= yu[0] and yu[0] > yl[0]: continue       # inside the opening
                zs = zat(skin_sec, y_)
                if zs is not None and z_ - zs > worst: worst = float(z_ - zs); wy = float(y_)
        r["disc_in_front_of_skin_max_mm"] = round(worst, 2); r["disc_in_front_of_skin_at_y"] = None if wy is None else round(wy, 1)
        res[f"{sname}|{w}"] = r; panels[(sname, w)] = sec
json.dump(res, open("tools/SuiyueHairV2/e12f1/f1b.json", "w"), indent=1)
# ---- figure: rows = stations, cols = states; horizontal z, vertical y ----
cw, ch = 250, 220; fig = Image.new("RGB", (cw * len(STATES) + 80, ch * len(STAT) + 70), "white"); d = ImageDraw.Draw(fig)
lw = {"eye": 3, "upper lid": 2, "lower lid": 2, "lash": 3, "backing": 1, "margin/end wall": 2, "crease": 1, "other skin": 1, "sheet": 1}
for r_, (sname, x0) in enumerate(STAT.items()):
    zc = np.mean(S["B0"][np.unique(T[cls == "eye"])][:, 2][np.abs(S["B0"][np.unique(T[cls == "eye"])][:, 0] - x0) < 2.5]) if True else 0
    for c_, w in enumerate(STATES):
        ox, oy = 80 + c_ * cw, 40 + r_ * ch; d.rectangle([ox, oy, ox + cw - 6, oy + ch - 6], outline=(190, 190, 190))
        X = lambda z: ox + (z - (zc - 12)) / 24 * (cw - 6); Y = lambda y: oy + (ch - 6) - (y + 18) / 36 * (ch - 6)
        sec = panels[(sname, w)]
        for k in ("crease", "other skin", "sheet", "backing", "upper lid", "lower lid", "margin/end wall", "eye", "lash"):
            for y0, z0, y1, z1 in sec[k]: d.line([(X(z0), Y(y0)), (X(z1), Y(y1))], fill=COL[k], width=lw[k])
        rr = res[f"{sname}|{w}"]
        d.text((ox + 4, oy + 3), f"Blink {w}%  gap3D {rr.get('gap_3d_mm', '-')}  disc>skin {rr['disc_in_front_of_skin_max_mm']}", fill="black", font=font(12))
    d.text((4, 40 + r_ * ch + 90), sname.replace(" (", "\n("), fill="black", font=font(13))
xs = 80
for k in ("eye", "upper lid", "lower lid", "lash", "backing", "margin/end wall", "crease"):
    d.line([(xs, 18), (xs + 24, 18)], fill=COL[k], width=4); d.text((xs + 30, 10), k, fill="black", font=font(14)); xs += 40 + int(d.textlength(k, font=font(14))) + 14
d.text((xs + 10, 10), "profile of plane x=const, viewer to the right (z), up = y, mm; label: true 3D gap between the two lid edges / how far the disc sits in front of the skin at the same height", fill="black", font=font(12))
fig.save("tools/SuiyueHairV2/e12f1/boards/sections.jpg", quality=90)
for sname in STAT:
    print(sname)
    for w in STATES:
        r = res[f"{sname}|{w}"]; print(f"  {w:3d}% gap3D {r.get('gap_3d_mm')} app {r.get('apparent_front_gap_mm(y_up - y_low)')} dz {r.get('depth_offset_z_up_minus_low_mm')} | up-vs-disc {r.get('upper_edge_depth_vs_disc_mm')} low-vs-disc {r.get('lower_edge_depth_vs_disc_mm')} | lash root {r.get('lash_root_to_upper_edge_mm')} fwd {r.get('lash_forward_of_upper_edge_mm')} | disc>skin {r['disc_in_front_of_skin_max_mm']}@{r['disc_in_front_of_skin_at_y']}")
