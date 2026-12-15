"""E1.2-E2-A: which structure is which at the eye corners (D0), and fixed-marker 3D tracks over Blink 0..100 in head-local axes.
Fixed vertices only (Unity vertex ids of the lab mesh); nothing is re-searched per weight. mm, eye-centre coordinates: x+ = towards the nose (= -head Right), y up, z toward the viewer (world).
Run from the project root after SuiyueEyeLabE12E.Run (Library/E11/geo_D0.bin) and SuiyueEyeLabE2A.Axes."""
import sys, json, numpy as np
sys.path.insert(0, "tools/SuiyueHairV2/e11")
exec(open("tools/SuiyueHairV2/e11/geom.py", encoding="utf-8").read().replace("\nmain()\n", "\n"))
from lib import load as load_region
ids, T, cls, S = load("D0"); ix = {int(i): k for k, i in enumerate(ids)}
reg = load_region(); T4 = reg["tri"]; rcls = T4[:, 3]; rid = reg["ids"]; risl = reg["isl"]; ecw = reg["ec"]
P0r = (reg["S"]["C0"][0] - ecw) * 1000; P1r = (reg["S"]["C100"][0] - ecw) * 1000; Dr = P1r - P0r
lids = np.load("Library/E11/lids_E12B.npz"); upper, lower = lids["upper"], lids["lower"]
ax = {l.split()[0]: np.array(l.split()[1:], float) for l in open("Library/E12E2/axes.txt") if l.split()[0] in ("right", "up", "forward")}
Rm = np.stack([ax["right"], ax["up"], ax["forward"]])            # rows: head Right, Up, Forward (world components)
B0 = S["B0"]
# ---- visible eyeball at rest (front render of the lab triangles) ----
ras = raster(view_coords(B0, 0.0), T); I1 = ras[1]
vis = np.unique(I1[I1 >= 0]); vis_eye = vis[cls[vis] == "eye"]; vv = np.unique(T[vis_eye])
xs = B0[vv, 0]
inner_eye = vv[np.argmax(xs)]; outer_eye = vv[np.argmin(xs)]
print("visible eyeball vertices", len(vv), " extremes: inner", B0[inner_eye].round(1), " outer", B0[outer_eye].round(1))
# ---- margin ring ----
marg_r = np.unique(T4[rcls == 3, :3]); 
def nearest(pt, cand): return cand[np.argmin(np.linalg.norm(P0r[cand] - pt, axis=1))]
corner = {}; ends = {}; wall_top = {}
cu = np.where(upper)[0]; cl = np.where(lower)[0]; cm = marg_r[np.isin(marg_r, cu)]; cn = marg_r[np.isin(marg_r, cl)]
for side, ev in (("inner", inner_eye), ("outer", outer_eye)):
    e = B0[ev]; end = marg_r[(P0r[marg_r, 0] > 25) if side == "inner" else (P0r[marg_r, 0] < -12)]
    end = end[(P0r[end, 2] > -11) & (P0r[end, 1] < 12)]
    # hinge = the margin vertex where Blink displacement crosses zero between the upper-lid and lower-lid motion (|D| ~ 0), furthest towards the end of the opening
    z0 = end[np.abs(Dr[end, 1]) < 0.05 & (np.abs(P0r[end, 1]) < 8)] if False else end[(np.abs(Dr[end, 1]) < 0.05) & (np.abs(P0r[end, 1]) < 8)]
    corner[side] = z0[np.argmax(np.abs(P0r[z0, 0]))]
    ends[side] = dict(upper=int(nearest(P0r[corner[side]], cm)), lower=int(nearest(P0r[corner[side]], cn)))
    wall_top[side] = int(nearest(np.array([e[0], e[1], e[2]]), marg_r))       # the margin vertex at the visible eyeball end (what E1.2-D/E1 called "the corner")
    print(side, "hinge (zero-motion) skin corner", P0r[corner[side]].round(1), "D", Dr[corner[side]].round(2), "| nearest upper-margin vertex", P0r[ends[side]["upper"]].round(1), Dr[ends[side]["upper"]].round(2), "| nearest lower-margin vertex", P0r[ends[side]["lower"]].round(1), Dr[ends[side]["lower"]].round(2), "| end-wall top", P0r[wall_top[side]].round(1), Dr[wall_top[side]].round(2))
# ---- lash ribbon ends (fixed vertices: first / last column of each of the 3 rows) ----
lv = np.unique(T[cls == "lash"]); lv = lv[np.argsort(ids[lv])]; M = len(lv) // 3
lash = {"outer_top": lv[0], "outer_mid": lv[M], "outer_bot": lv[2 * M], "inner_top": lv[M - 1], "inner_mid": lv[2 * M - 1], "inner_bot": lv[3 * M - 1]}
# ---- marker set (dump indices) ----
mk = {}
rix = lambda r: ix[int(rid[r])]
for side in ("inner", "outer"):
    mk[f"{side}_hinge_skin_corner"] = rix(corner[side]); mk[f"{side}_upper_margin_next_to_hinge"] = rix(ends[side]["upper"]); mk[f"{side}_lower_margin_next_to_hinge"] = rix(ends[side]["lower"]); mk[f"{side}_end_wall_top(=E1 point)"] = rix(wall_top[side])
    mk[f"{side}_lash_end(top row)"] = lash[f"{side}_top"]; mk[f"{side}_lash_end(bottom row)"] = lash[f"{side}_bot"]
    mk[f"{side}_visible_eyeball_end"] = inner_eye if side == "inner" else outer_eye
mk["E1.2-E1 'inner corner' point (region 383)"] = rix(383); mk["E1.2-E1 'outer corner' point (region 457)"] = rix(457)
own = lambda k: sorted(set(cls[np.where((T == k).any(1))[0]]))
states = [f"B{p}" for p in range(0, 101, 5)]
out = dict(axes_world={k: v.tolist() for k, v in ax.items()}, markers={})
for nm, k in mk.items():
    tr = np.array([S[s][k] - S["B0"][k] for s in states])          # world mm
    loc = tr @ Rm.T                                                 # head-local (Right, Up, Forward)
    out["markers"][nm] = dict(dump_index=int(k), unity_vertex=int(ids[k]), classes=own(k), rest_world_mm=S["B0"][k].round(2).tolist(), disp100_world=tr[-1].round(2).tolist(), disp100_head_local_RUF=loc[-1].round(2).tolist(),
                              path_len_mm=float(np.linalg.norm(np.diff(tr, axis=0), axis=1).sum()), track_head_local_RUF=loc.round(3).tolist())
    print(f"{nm:44s} ids {int(ids[k]):7d} {own(k)}  rest {S['B0'][k].round(1)}  100%: world {tr[-1].round(2)}  head-local R/U/F {loc[-1].round(2)}  |d| {np.linalg.norm(tr[-1]):.2f}")
# gap between lower and upper margin ends at the corners over the blink (fixed vertices)
for side in ("inner", "outer"):
    g = [float(np.linalg.norm(S[s][mk[f"{side}_upper_margin_next_to_hinge"]] - S[s][mk[f"{side}_lower_margin_next_to_hinge"]])) for s in states]
    out[f"{side}_margin_end_gap_mm"] = [round(x, 2) for x in g]; print(side, "upper-lower margin end gap by 5%:", [round(x, 1) for x in g])
out["lash_end_to_end_wall_top_gap_mm"] = {side: [round(float(np.linalg.norm(S[s][mk[f"{side}_lash_end(top row)"]] - S[s][mk[f"{side}_end_wall_top(=E1 point)"]])), 2) for s in states] for side in ("inner", "outer")}
out["lash_end_to_hinge_gap_mm"] = {side: [round(float(np.linalg.norm(S[s][mk[f"{side}_lash_end(top row)"]] - S[s][mk[f"{side}_hinge_skin_corner"]])), 2) for s in states] for side in ("inner", "outer")}
print("lash end -> hinge distance 0%/50%/100%:", {k: [v[0], v[10], v[20]] for k, v in out["lash_end_to_hinge_gap_mm"].items()}); print("lash end -> end-wall top 0/50/100%:", {k: [v[0], v[10], v[20]] for k, v in out["lash_end_to_end_wall_top_gap_mm"].items()})
json.dump(out, open("tools/SuiyueHairV2/e12e2/diag.json", "w"), indent=1)

wall = {}
for side in ("inner", "outer"):
    sel = marg_r[(P0r[marg_r, 0] > 25) if side == "inner" else (P0r[marg_r, 0] < -12)]; sel = sel[(P0r[sel, 2] > -11) & (P0r[sel, 1] < 12)]
    o = sel[np.argsort(-P0r[sel, 1])]; wall[side] = [[round(float(P0r[v, 1]), 2), round(float(Dr[v, 1]), 2)] for v in o]
out["end_wall_profile_rest_y_vs_D_y"] = wall
json.dump(out, open("tools/SuiyueHairV2/e12e2/diag.json", "w"), indent=1)
