"""F1-D: where do the lid contact line, the lash ribbon and the visible eyeball end, relative to the true corner (hinge)? D0 lab mesh, fixed vertices / x-sections."""
import json
exec(open("tools/SuiyueHairV2/e12f1/common.py", encoding="utf-8").read())
STRUCT_COL = dict(COL)
src = open("tools/SuiyueHairV2/e12f1/f1b.py", encoding="utf-8").read(); exec(src[src.index("def section"):src.index("res = {}; panels")])
exec(open("tools/SuiyueHairV2/e12e2/figs.py", encoding="utf-8").read().split('if __name__')[0].replace('M = json.load(open("tools/SuiyueHairV2/e12e2/diag.json"));', 'M = json.load(open("tools/SuiyueHairV2/e12e2/diag.json"));').replace("exec(open(\"tools/SuiyueHairV2/e11/geom.py\", encoding=\"utf-8\").read().replace(\"\\nmain()\\n\", \"\\n\"))\nids, T, cls, S = load(\"D0\")", ""))
COL = STRUCT_COL
M2 = json.load(open("tools/SuiyueHairV2/e12e2/diag.json"))["markers"]
hin = {"inner": M2["inner_hinge_skin_corner"]["dump_index"], "outer": M2["outer_hinge_skin_corner"]["dump_index"]}
lv = np.unique(T[cls == "lash"]); lv = lv[np.argsort(ids[lv])]; Mn = len(lv) // 3; rows = [lv[:Mn], lv[Mn:2 * Mn], lv[2 * Mn:]]
res = {}; XS = np.arange(-17.0, 32.01, 0.5)
idx = {k: np.where(LAB == k)[0] for k in COL}
def span_data(P):
    yu = np.full(len(XS), np.nan); yl = yu.copy(); zu = yu.copy(); zl = yu.copy(); dlo = yu.copy(); dhi = yu.copy()
    for i, x in enumerate(XS):
        up = section(P, idx["upper lid"], x); lo = section(P, idx["lower lid"], x); dsc = section(P, idx["eye"], x)
        if len(up): pts = np.concatenate([up[:, :2], up[:, 2:]]); k = np.argmin(pts[:, 0]); yu[i], zu[i] = pts[k]
        if len(lo): pts = np.concatenate([lo[:, :2], lo[:, 2:]]); k = np.argmax(pts[:, 0]); yl[i], zl[i] = pts[k]
        if len(dsc): pts = np.concatenate([dsc[:, :2], dsc[:, 2:]]); dlo[i], dhi[i] = pts[:, 0].min(), pts[:, 0].max()
    return yu, yl, zu, zl, dlo, dhi
for st in (0, 50, 90, 100):
    P = S[f"B{st}"]; yu, yl, zu, zl, dlo, dhi = span_data(P); ok = ~np.isnan(yu) & ~np.isnan(yl)
    gap3 = np.hypot(yu - yl, zu - zl); app = yu - yl
    def ends(mask):
        m = mask & ok
        return (None, None) if not m.any() else (float(XS[m].max()), float(XS[m].min()))                      # (inner end, outer end): x+ = nose side
    r = dict(upper_lower_edges_both_present=ends(np.ones(len(XS), bool)), closure_line_in_front_view=ends(app <= 0.05), contact_3d_lt_0p5mm=ends(gap3 < 0.5), contact_3d_lt_1mm=ends(gap3 < 1.0))
    lash_row_x = [(float(P[r_[0], 0]), float(P[r_[-1], 0])) for r_ in rows]
    r["lash_rows_outer_x_inner_x"] = lash_row_x
    wid = [float(np.linalg.norm(P[rows[0][j]] - P[rows[2][j]])) for j in range(Mn)]; r["lash_ribbon_width_mm_first5_last5_cols"] = [round(x, 2) for x in wid[:5] + wid[-5:]]
    r["hinge_x"] = {k: float(P[v, 0]) for k, v in hin.items()}
    dv_ = P[np.unique(T[cls == "eye"])]; r["disc_x_extent"] = [float(dv_[:, 0].max()), float(dv_[:, 0].min())]
    res[f"B{st}"] = r; print(st, json.dumps(r)[:900])
    res[f"B{st}_profile"] = dict(x=XS.tolist(), y_up=np.round(yu, 2).tolist(), y_low=np.round(yl, 2).tolist(), gap3d=np.round(gap3, 2).tolist())
# distances at 100 %
b0 = res["B0"]; b100 = res["B100"]
inner_h = b100["hinge_x"]["inner"]; lash_in0 = max(b0["lash_rows_outer_x_inner_x"][0][1], b0["lash_rows_outer_x_inner_x"][2][1])
res["summary"] = dict(inner_hinge_x=inner_h, outer_hinge_x=b100["hinge_x"]["outer"], lash_inner_end_x=lash_in0, lash_outer_end_x=min(b0["lash_rows_outer_x_inner_x"][0][0], b0["lash_rows_outer_x_inner_x"][2][0]),
                      disc_visible_inner_end_x_rest=29.8, disc_visible_outer_end_x_rest=-16.8,
                      lash_end_to_hinge_inner_mm=inner_h - lash_in0, lash_end_to_disc_end_inner_mm=29.8 - lash_in0, lash_end_to_hinge_outer_mm=min(b0["lash_rows_outer_x_inner_x"][0][0], b0["lash_rows_outer_x_inner_x"][2][0]) - b100["hinge_x"]["outer"])
print(json.dumps(res["summary"], indent=1))
json.dump(res, open("tools/SuiyueHairV2/e12f1/f1d.json", "w"), indent=1)
# ---- figure: 1D span chart (rest and closed) + corner close-ups with the five structures ----
from PIL import Image, ImageDraw, ImageFont
font = lambda s: ImageFont.truetype("C:/Windows/Fonts/arial.ttf", s)
W = 1780; fig = Image.new("RGB", (W, 900), "white"); d = ImageDraw.Draw(fig)
xl, xr = -20, 35; X = lambda x: 90 + (xr - x) / (xr - xl) * (W - 150)               # nose side (x+) on the LEFT like the front view of this eye
rowsd = [("Blink 0%", "B0"), ("Blink 100%", "B100")]
for ri, (nm, key) in enumerate(rowsd):
    y0 = 40 + ri * 150; P = S[key]; r = res[key]; d.text((8, y0 + 40), nm, fill="black", font=font(16))
    bars = [("eyelid margins (both edges present)", r["upper_lower_edges_both_present"], (150, 150, 150)), ("closure line seen from the front (upper edge at/below lower edge)", r["closure_line_in_front_view"], (60, 120, 255)),
            ("true 3D contact (gap < 0.5 mm)", r["contact_3d_lt_0p5mm"], (0, 160, 60)), ("lash ribbon", (max(r["lash_rows_outer_x_inner_x"][0][1], r["lash_rows_outer_x_inner_x"][2][1]), min(r["lash_rows_outer_x_inner_x"][0][0], r["lash_rows_outer_x_inner_x"][2][0])), (230, 40, 40)),
            ("disc (whole)", tuple(r["disc_x_extent"]), (0, 190, 210))]
    for bi, (lab, (a, b), col) in enumerate(bars):
        if a is None: d.text((100, y0 + bi * 22), lab + ": none", fill="black", font=font(12)); continue
        d.rectangle([X(a), y0 + bi * 22, X(b), y0 + bi * 22 + 14], fill=col); d.text((X(b) + 6 if False else 96, y0 + bi * 22 - 1), "", fill="black")
        d.text((X(a) + 6 if a > 30 else X(b) - 0, y0 + bi * 22 + 15), "", fill="black")
        d.text((X(a) + 8, y0 + bi * 22), f"{lab}   {b:.1f} .. {a:.1f}", fill="black", font=font(12)) if False else d.text((W - 480, y0 + bi * 22), f"{lab}: x {b:.1f} .. {a:.1f}", fill="black", font=font(12))
    for hx in (r["hinge_x"]["inner"], r["hinge_x"]["outer"]): d.line([(X(hx), y0 - 6), (X(hx), y0 + 118)], fill=(255, 0, 255), width=2)
for xv in range(-20, 36, 5): d.text((X(xv) - 8, 330), f"{xv}", fill="black", font=font(12)); d.line([(X(xv), 322), (X(xv), 328)], fill="black")
d.text((90, 346), "x (mm from the eye centre, nose side on the left like the front view); magenta = true corners (hinge)", fill="black", font=font(13))
# close-ups with projected markers (Unity renders of D0)
def lashend(P, side): 
    r_ = rows[0]; return P[r_[-1]] if side == "inner" else P[r_[0]]
def closure_pt(key, side):
    r = res[key]; px = res[f"{key}_profile"]; x_end = r["closure_line_in_front_view"][0 if side == "inner" else 1]
    if x_end is None: return None
    k = int(np.argmin(np.abs(np.array(px["x"]) - x_end))); return np.array([x_end, px["y_up"][k], np.nan])
for ci, (vname, side) in enumerate((("CI", "inner"), ("CO", "outer"))):
    for ri, (nm, key, sname) in enumerate((("Blink 0%", "B0", "0"), ("Blink 100%", "B100", "100"))):
        im = Image.open(f"Library/E12E/shots/D0_chk{vname}_{sname}.png").convert("RGB"); dd = ImageDraw.Draw(im); P = S[key]
        marks = [("hinge", P[hin[side]], (255, 0, 255)), ("lash end", lashend(P, side), (255, 40, 40))]
        dvv = P[np.unique(T[cls == "eye"])]; 
        if key == "B0": e = dvv[np.argmax(dvv[:, 0] if side == "inner" else -dvv[:, 0])]; marks.append(("disc end", e, (0, 200, 220)))
        for lab_, pt, col in marks:
            pp = project((EC + pt / 1000)[None, :], vname, 600)[0]; dd.ellipse([pp[0] - 8, pp[1] - 8, pp[0] + 8, pp[1] + 8], outline=col, width=3); dd.text((pp[0] + 10, pp[1] - 8), lab_, fill=col, font=font(15))
        im = im.resize((420, 420), Image.LANCZOS); fig.paste(im, (20 + (ci * 2 + ri) * 435, 400)); d2 = ImageDraw.Draw(fig); d2.rectangle([20 + (ci * 2 + ri) * 435, 400, 20 + (ci * 2 + ri) * 435 + 200, 420], fill=(0, 0, 0)); d2.text((24 + (ci * 2 + ri) * 435, 402), f"D0 {side} end, {nm}", fill=(255, 255, 0), font=font(13))
s = res["summary"]
d.text((20, 830), f"Inner end: lash ribbon ends at x {s['lash_inner_end_x']:.1f}; visible eyeball ends at 29.8 (rest); true corner at {s['inner_hinge_x']:.1f}.  Lash end to disc end {s['lash_end_to_disc_end_inner_mm']:.1f} mm, to corner {s['lash_end_to_hinge_inner_mm']:.1f} mm.", fill="black", font=font(15))
d.text((20, 855), f"Outer end: lash ribbon ends at x {s['lash_outer_end_x']:.1f}, corner at {s['outer_hinge_x']:.1f}: {s['lash_end_to_hinge_outer_mm']:.1f} mm.   Unity renders, real materials, hair off; circles = fixed vertices.", fill="black", font=font(15))
fig.save("tools/SuiyueHairV2/e12f1/boards/corner_lash_relation.jpg", quality=92)
