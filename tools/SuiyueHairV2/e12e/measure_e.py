"""E1.2-E1 measurements, D0 vs E1: displacement profile vs skin-surface distance, neighbour gradient, layer consistency, protection, skinned vertex tracks. mm, eye-centre coordinates
(x+ = nose, y up, z = viewer; Unity world: this eye is -x). Run after design.py ... E12B / E12E1 and SuiyueEyeLabE12E.Run."""
import sys, json, numpy as np
sys.path.insert(0, "tools/SuiyueHairV2/e11")
from lib import load
from PIL import Image, ImageDraw, ImageFont
R = load(); T = R["tri"]; isl = R["isl"]; cls = T[:, 3]; ec = R["ec"]; S = R["S"]; n = len(isl); ids = R["ids"]
P0 = (S["C0"][0] - ec) * 1000
a = np.load("Library/E11/lids_E12B.npz"); b = np.load("Library/E11/lids_E12E1.npz"); e = np.load("Library/E11/e1_weights.npz")
Da, Db = a["P1"] - P0, b["P1"] - P0; G = e["G"]; low = e["lower"]; W = e["w"]
skin = np.zeros(n, bool); skin[np.unique(T[cls != 1, :3])] = True
front = P0[:, 2] > -9
out = {}
# ---- protection: what E1 changed ----
chg = np.linalg.norm(Db - Da, axis=1) > 1e-4
out["changed_vertices"] = int(chg.sum()); out["changed_all_in_lower_mask"] = bool((chg <= low).all())
out["changed_vertex_classes"] = {k: int(sum(1 for v in np.where(chg)[0] if k in {int(c) for c in cls[np.where((T[:, :3] == v).any(1))[0]]})) for k in (0, 1, 2, 3)}
marg = np.zeros(n, bool); marg[np.unique(T[cls == 3, :3])] = True
out["margin_vertices_changed"] = int((chg & marg & (G < 3.01)).sum()); out["max_change_within_3mm_of_margin_mm"] = float(np.linalg.norm(Db - Da, axis=1)[skin & (G <= 3.0)].max())
out["max_change_mm"] = float(np.linalg.norm(Db - Da, axis=1).max())
lipband = chg & (P0[:, 1] < -25.1)
out["verts_changed_below_lip_band_y<1.52_world"] = int(lipband.sum()); out["their_max_change_mm"] = float(np.linalg.norm(Db - Da, axis=1)[lipband].max()) if lipband.any() else 0.0
out["their_rest_y_range_mm_rel_eye"] = [float(P0[lipband, 1].min()), float(P0[lipband, 1].max())] if lipband.any() else None
# ---- profile vs skin distance ----
bands = [(0, 2), (2, 5), (5, 10), (10, 15), (15, 20), (20, 25), (25, 30), (30, 40)]
prof = []
for lo, hi in bands:
    m = skin & front & (G >= lo) & (G < hi) & (P0[:, 1] < 4)
    if not m.sum(): continue
    prof.append(dict(band=f"{lo}-{hi}", n=int(m.sum()), D0_dy=float(Da[m, 1].mean()), E1_dy=float(Db[m, 1].mean()), D0_max=float(Da[m, 1].max()), E1_max=float(Db[m, 1].max()),
                     D0_dz=float(Da[m, 2].mean()), E1_dz=float(Db[m, 2].mean()), D0_dx=float(Da[m, 0].mean()), E1_dx=float(Db[m, 0].mean()),
                     D0_tot=float(np.linalg.norm(Da[m], axis=1).mean()), E1_tot=float(np.linalg.norm(Db[m], axis=1).mean()), islands=sorted(set(int(i) for i in isl[m]))))
out["profile"] = prof
# ---- gradient |dD|/edge length on skin edges, front side, by distance band ----
E = np.concatenate([T[cls != 1][:, [0, 1]], T[cls != 1][:, [1, 2]], T[cls != 1][:, [2, 0]]]); E = np.unique(np.sort(E, 1), axis=0)
l0 = np.linalg.norm(P0[E[:, 0]] - P0[E[:, 1]], axis=1); ok = (l0 > 0.3) & front[E[:, 0]] & front[E[:, 1]] & (P0[E[:, 0], 1] < 4)
gm = 0.5 * (G[E[:, 0]] + G[E[:, 1]]); gr = {}
for lo, hi in bands:
    m = ok & (gm >= lo) & (gm < hi)
    if not m.sum(): continue
    ga = np.linalg.norm(Da[E[m, 0]] - Da[E[m, 1]], axis=1) / l0[m]; gb = np.linalg.norm(Db[E[m, 0]] - Db[E[m, 1]], axis=1) / l0[m]
    gr[f"{lo}-{hi}"] = dict(n=int(m.sum()), D0=[float(ga.mean()), float(np.percentile(ga, 95)), float(ga.max())], E1=[float(gb.mean()), float(np.percentile(gb, 95)), float(gb.max())])
out["gradient_mean_p95_max"] = gr
m = ok & np.isfinite(gm)
ga = np.linalg.norm(Da[E[m, 0]] - Da[E[m, 1]], axis=1) / l0[m]; gb = np.linalg.norm(Db[E[m, 0]] - Db[E[m, 1]], axis=1) / l0[m]
out["gradient_overall"] = dict(D0=[float(ga.mean()), float(np.percentile(ga, 95)), float(ga.max()), int((ga > 1).sum())], E1=[float(gb.mean()), float(np.percentile(gb, 95)), float(gb.max()), int((gb > 1).sum())])
# ---- layer consistency: skin vertices of DIFFERENT islands closer than 1 mm at rest must move together ----
from scipy.spatial import cKDTree
sk = np.where(skin & front)[0]; tr = cKDTree(P0[sk]); pr = tr.query_pairs(1.0, output_type="ndarray")
pr = np.array([(sk[i], sk[j]) for i, j in pr if isl[sk[i]] != isl[sk[j]]])
sa = np.linalg.norm(Da[pr[:, 0]] - Da[pr[:, 1]], axis=1); sb = np.linalg.norm(Db[pr[:, 0]] - Db[pr[:, 1]], axis=1)
out["layer_pairs_lt1mm"] = dict(n=int(len(pr)), D0_shear_max=float(sa.max()), D0_shear_gt0p5=int((sa > 0.5).sum()), E1_shear_max=float(sb.max()), E1_shear_gt0p5=int((sb > 0.5).sum()), E1_minus_D0_max=float(np.abs(sb - sa).max()))
# ---- skinned tracks from the Unity dump ----
sys.argv = ["x"]; exec(open("tools/SuiyueHairV2/e11/geom.py", encoding="utf-8").read().replace("\nmain()\n", "\n"))
tracks = {}; pts = {"lower_margin_centre": 265, "cheek_pt_28mm_below_eye_centre(~12mm below margin)": 572, "inner_corner": 383, "outer_corner": 457}
cand = np.where(skin & front & (np.abs(P0[:, 0]) < 3) & (P0[:, 1] < -5))[0]
for gtarget in (5, 10, 15, 20, 25):
    cc = cand[np.isfinite(G[cand])]; pts[f"column_x0_G{gtarget}mm"] = int(cc[np.argmin(np.abs(G[cc] - gtarget))])
for v in ("D0", "E1"):
    gids, gT, gcls, gS = load(v); ix = {int(i): k for k, i in enumerate(gids)}
    tracks[v] = {nm: [round(float((gS[f"B{p}"][ix[int(ids[i])]] - gS["B0"][ix[int(ids[i])]])[1]), 3) for p in range(0, 101, 5)] for nm, i in pts.items()}
out["tracks_dy_mm_by_weight_5pct"] = tracks
out["track_points"] = {nm: dict(region_index=i, rest_mm=P0[i].round(2).tolist(), skin_distance_mm=float(G[i]), island=int(isl[i]), D0_dy=float(Da[i, 1]), E1_dy=float(Db[i, 1])) for nm, i in pts.items()}
json.dump(out, open("tools/SuiyueHairV2/e12e/measure.json", "w"), indent=1)
for k, v in out.items():
    if k not in ("tracks_dy_mm_by_weight_5pct",): print(k, json.dumps(v)[:900])
# ---- plots (PIL) ----
def plot(path, title, series, xl, yl, xr, yr, size=(1100, 520)):
    im = Image.new("RGB", size, "white"); d = ImageDraw.Draw(im); f = ImageFont.load_default(); L, Rr, Tp, B = 70, size[0] - 30, 40, size[1] - 55
    X = lambda x: L + (x - xr[0]) / (xr[1] - xr[0]) * (Rr - L); Y = lambda y: B - (y - yr[0]) / (yr[1] - yr[0]) * (B - Tp)
    d.text((L, 12), title, fill="black", font=f)
    for t in np.linspace(yr[0], yr[1], 6): d.line([(L, Y(t)), (Rr, Y(t))], fill=(225, 225, 225)); d.text((8, Y(t) - 5), f"{t:.1f}", fill="black", font=f)
    for t in np.linspace(xr[0], xr[1], 9): d.line([(X(t), Tp), (X(t), B)], fill=(240, 240, 240)); d.text((X(t) - 8, B + 6), f"{t:.0f}", fill="black", font=f)
    d.text((Rr - 200, B + 24), xl, fill="black", font=f); d.text((8, 22), yl, fill="black", font=f)
    for k, (name, col, xs, ys, kind) in enumerate(series):
        if kind == "dots":
            for x, y in zip(xs, ys): d.ellipse([X(x) - 2, Y(y) - 2, X(x) + 2, Y(y) + 2], fill=col)
        else: d.line([(X(x), Y(y)) for x, y in zip(xs, ys)], fill=col, width=3)
        d.text((L + 10 + 140 * k, Tp + 4), name, fill=col, font=f)
    im.save(path)
m = skin & front & np.isfinite(G) & (P0[:, 1] < 4) & (G < 40)
bx = np.array([0.5 * (lo + hi) for lo, hi in bands if any(p["band"] == f"{lo}-{hi}" for p in prof)])
plot("tools/SuiyueHairV2/e12e/boards/curve_profile.png", "Blink 100 %: vertical displacement of skin below the eye vs skin-surface distance from the lower lid margin (dots = vertices, lines = band means)",
     [("D0 vertices", (120, 120, 120), G[m], Da[m, 1], "dots"), ("E1 vertices", (255, 150, 150), G[m], Db[m, 1], "dots"), ("D0 mean", (0, 0, 0), bx, [p["D0_dy"] for p in prof], "line"), ("E1 mean", (200, 30, 30), bx, [p["E1_dy"] for p in prof], "line")],
     "skin-surface distance from lower lid margin (mm)", "dy (mm)", (0, 40), (-1, 12))
