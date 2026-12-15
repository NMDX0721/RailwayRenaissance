"""F2 local metrics on the Unity-skinned dumps (D0 vs F2): what moved, stretch / area / gradient, margin gaps and depth offsets at the outer end, lash, protected structures, fragments by 1 % sweep."""
import json
exec(open("tools/SuiyueHairV2/e12f1/common.py", encoding="utf-8").read())
ids2, T2, cls2, S2 = load("F2"); assert (ids2 == ids).all() and (T2 == T).all()
out = {}
D = {st: S2[st] - S[st] for st in S}
dm = np.linalg.norm(D["B100"], axis=1); mv = np.where(dm > 0.01)[0]
out["moved"] = dict(count=int(len(mv)), max_mm=float(dm.max()), by_island={int(k): int((isl_d[mv] == k).sum()) for k in np.unique(isl_d[mv])},
                    rest_x_range=[float(S["B0"][mv, 0].min()), float(S["B0"][mv, 0].max())], closed_x_range=[float(S["B100"][mv, 0].min()), float(S["B100"][mv, 0].max())],
                    mean_mm=float(dm[mv].mean()), classes=sorted({str(c) for v in mv for c in cls[np.where((T == v).any(1))[0]]}),
                    all_lower_lid_skin=bool(lo_d[mv].all()), any_upper=bool(up_d[mv].any()))
out["rest_identical_B0_max_mm"] = float(np.abs(D["B0"]).max())
HING = ix[188011]; out["hinge_motion_vs_D0_mm"] = float(np.abs(D["B100"][HING]).max())
lv = np.unique(T[cls == "lash"]); cv = np.unique(T[cls == "crease"]); ev = np.unique(T[cls == "eye"]); bv = np.unique(T[cls == "backing"])
out["max_diff_mm_by_structure_over_all_states"] = {n: float(max(np.abs(D[st][v]).max() for st in D)) for n, v in (("lash", lv), ("crease", cv), ("eyeball disc", ev), ("backing", bv), ("upper-lid skin", np.where(up_d)[0]))}
# weight dependence: the pose is linear, report displacement per weight at the largest mover
j = mv[np.argmax(dm[mv])]; out["largest_mover"] = dict(id=int(ids[j]), per_weight_mm={w: float(np.linalg.norm(D[f"B{w}"][j])) for w in (0, 25, 50, 75, 85, 90, 95, 100)})
# stretch / area / gradient around moved vertices
mvset = np.zeros(NV, bool); mvset[mv] = True
tri_aff = np.where(mvset[T].any(1) & (cls == "skin"))[0]
def tri_area(P, t): return 0.5 * np.linalg.norm(np.cross(P[T[t, 1]] - P[T[t, 0]], P[T[t, 2]] - P[T[t, 0]]), axis=1)
E = np.unique(np.sort(np.concatenate([T[tri_aff][:, [0, 1]], T[tri_aff][:, [1, 2]], T[tri_aff][:, [2, 0]]]), axis=1), axis=0)
res = {}
for st in ("B50", "B100"):
    l_d = np.linalg.norm(S[st][E[:, 0]] - S[st][E[:, 1]], axis=1); l_f = np.linalg.norm(S2[st][E[:, 0]] - S2[st][E[:, 1]], axis=1); ok = l_d > 0.05
    r = l_f[ok] / l_d[ok]; a_d = tri_area(S[st], tri_aff); a_f = tri_area(S2[st], tri_aff); oka = a_d > 0.02; ra = a_f[oka] / a_d[oka]
    l0 = np.linalg.norm(S["B0"][E[:, 0]] - S["B0"][E[:, 1]], axis=1); ok0 = l0 > 0.05
    n_d = np.cross(S[st][T[tri_aff, 1]] - S[st][T[tri_aff, 0]], S[st][T[tri_aff, 2]] - S[st][T[tri_aff, 0]]); n_f = np.cross(S2[st][T[tri_aff, 1]] - S2[st][T[tri_aff, 0]], S2[st][T[tri_aff, 2]] - S2[st][T[tri_aff, 0]])
    flips = int(((n_d * n_f).sum(1) < 0).sum()); cosang = (n_d * n_f).sum(1) / (np.linalg.norm(n_d, axis=1) * np.linalg.norm(n_f, axis=1) + 1e-12)
    grad = np.linalg.norm(D[st][E[:, 0]] - D[st][E[:, 1]], axis=1) / np.maximum(l_d, 0.05)
    res[st] = dict(edges=int(len(E)), edge_length_ratio_F2_over_D0_min_max=[float(r.min()), float(r.max())], edge_stretch_vs_rest_D0_max=float((l_d[ok0] / l0[ok0]).max()), edge_stretch_vs_rest_F2_max=float((l_f[ok0] / l0[ok0]).max()),
                   tri_area_ratio_min_max=[float(ra.min()), float(ra.max())], flipped_triangles_vs_D0=flips, max_normal_turn_deg=float(np.degrees(np.arccos(np.clip(cosang.min(), -1, 1)))),
                   displacement_gradient_max=float(grad.max()), displacement_gradient_p95=float(np.percentile(grad, 95)))
out["local_mesh"] = res; out["affected_skin_triangles"] = int(len(tri_aff))
# margin gaps and depth offset at stations (same method as F1-B)
src = open("tools/SuiyueHairV2/e12f1/f1b.py", encoding="utf-8").read(); exec(src[src.index("def section"):src.index("res = {}; panels")])
idx = {k: np.where(LAB == k)[0] for k in COL}
def edge(segs, lowest):
    if len(segs) == 0: return None
    pts = np.concatenate([segs[:, :2], segs[:, 2:]]); i = np.argmin(pts[:, 0]) if lowest else np.argmax(pts[:, 0]); return pts[i]
st_rows = {}
for x0 in (-14.5, -13.5, -12.5, -11.5, -10.5, -9.5):
    for w in (85, 90, 95, 100):
        row = {}
        for nm, SS in (("D0", S), ("F2", S2)):
            P = SS[f"B{w}"]; yu = edge(section(P, idx["upper lid"], x0), True); yl = edge(section(P, idx["lower lid"], x0), False)
            row[nm] = None if yu is None or yl is None else dict(gap3d=round(float(np.hypot(*(yu - yl))), 2), apparent_dy=round(float(yu[0] - yl[0]), 2), dz=round(float(yu[1] - yl[1]), 2), upper=yu.round(2).tolist(), lower=yl.round(2).tolist())
        st_rows[f"x{x0}|B{w}"] = row
out["stations"] = st_rows
# fragments (offline raster, 1 % steps) and yaw scan
from scipy import ndimage
VIEWS2 = {"front": 0.0, "inner45": 45.0, "outer45": -45.0, "side": -85.0}
def eye_map(P, yaw):
    V = view_coords(P, yaw); dv = ortho(None, yaw)[2]
    nrm = np.cross(P[T[:, 1]] - P[T[:, 0]], P[T[:, 2]] - P[T[:, 0]])
    keep = np.where((cls == "lash") | (cls == "crease") | ((nrm @ dv) > 0))[0]
    Zs, Is, _, _ = raster(V, T[keep]); Is = np.where(Is >= 0, keep[np.maximum(Is, 0)], -1)
    return Zs, Is
def eye_area(P, yaw):
    Zs, Is = eye_map(P, yaw); em = (Is >= 0) & (cls[np.maximum(Is, 0)] == "eye"); lab, n = ndimage.label(em); return round(float(em.sum() * PX * PX), 3), int(n)
P_REST = S["B0"]; 
def posed(SS, w): return SS["B0"] + (SS["B100"] - SS["B0"]) * (w / 100.0)
sweep = {}
for vn, yaw in VIEWS2.items():
    sweep[vn] = {w: (eye_area(posed(S, w), yaw), eye_area(posed(S2, w), yaw)) for w in range(85, 101)}
out["sweep_1pct"] = {vn: {str(w): v for w, v in d.items()} for vn, d in sweep.items()}
yaws = {}
for yaw in (-100, -90, -85, -80, -75, -70, -60, -50, -40, -30, -20, 0, 20, 40, 60):
    yaws[str(yaw)] = {w: (eye_area(posed(S, w), yaw)[0], eye_area(posed(S2, w), yaw)[0]) for w in (95, 98, 100)}
out["yaw_scan"] = yaws
json.dump(out, open("tools/SuiyueHairV2/e12f2/local.json", "w"), indent=1, default=lambda o: o.item() if hasattr(o, "item") else str(o))
print(json.dumps({k: out[k] for k in ("moved", "rest_identical_B0_max_mm", "hinge_motion_vs_D0_mm", "max_diff_mm_by_structure_over_all_states", "largest_mover", "local_mesh", "affected_skin_triangles")}, indent=1, default=str))
for k, v in out["stations"].items(): print(k, v["D0"] and (v["D0"]["gap3d"], v["D0"]["apparent_dy"], v["D0"]["dz"]), v["F2"] and (v["F2"]["gap3d"], v["F2"]["apparent_dy"], v["F2"]["dz"]))
for vn in sweep: print(vn, {w: v for w, v in sweep[vn].items() if w in (90, 95, 96, 97, 98, 99, 100)})
print("yaw scan (D0,F2) areas at 95/98/100:")
for y, v in yaws.items(): print(" ", y, v)
