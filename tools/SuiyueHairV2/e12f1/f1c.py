"""F1-C: trace the visible eyeball pixels of D0 at Blink 85/90/95/100 % in four fixed ortho views (front, inner 45, outer 45, side) to a cause.
Causes (multi-label per fragment, from per-pixel samples): A real 3D gap between the lid edges; B lids overlap in the front projection but are separated in depth;
C disc in front of the skin surface away from the lid edges; D hole in the skin cover away from the lid edges; E lash separated from the skin; F visible only because back faces are culled."""
import json
exec(open("tools/SuiyueHairV2/e12f1/common.py", encoding="utf-8").read())
from scipy import ndimage
from PIL import Image, ImageDraw, ImageFont
font = lambda s: ImageFont.truetype("C:/Windows/Fonts/arial.ttf", s)
VIEWS_ = {"front": 0.0, "inner45": 45.0, "outer45": -45.0, "side": -85.0}; STATES_ = [85, 90, 95, 100]
SKT = SK; LASHT = np.where(cls == "lash")[0]
def ptri(p, A, B, C):
    ab, ac, ap = B - A, C - A, p - A; d1 = (ab * ap).sum(1); d2 = (ac * ap).sum(1); out = np.zeros_like(A)
    bp = p - B; d3 = (ab * bp).sum(1); d4 = (ac * bp).sum(1); cp = p - C; d5 = (ab * cp).sum(1); d6 = (ac * cp).sum(1)
    vc = d1 * d4 - d3 * d2; vb = d5 * d2 - d1 * d6; va = d3 * d6 - d5 * d4
    for i in range(len(A)):
        if d1[i] <= 0 and d2[i] <= 0: out[i] = A[i]
        elif d3[i] >= 0 and d4[i] <= d3[i]: out[i] = B[i]
        elif vc[i] <= 0 and d1[i] >= 0 and d3[i] <= 0: out[i] = A[i] + d1[i] / (d1[i] - d3[i]) * ab[i]
        elif d6[i] >= 0 and d5[i] <= d6[i]: out[i] = C[i]
        elif vb[i] <= 0 and d2[i] >= 0 and d6[i] <= 0: out[i] = A[i] + d2[i] / (d2[i] - d6[i]) * ac[i]
        elif va[i] <= 0 and (d4[i] - d3[i]) >= 0 and (d5[i] - d6[i]) >= 0: out[i] = B[i] + (d4[i] - d3[i]) / ((d4[i] - d3[i]) + (d5[i] - d6[i])) * (C[i] - B[i])
        else: den = 1 / (va[i] + vb[i] + vc[i]); out[i] = A[i] + ab[i] * vb[i] * den + ac[i] * vc[i] * den
    return out
def nearest_tri(p, tris, P):
    A, B, C = P[T[tris, 0]], P[T[tris, 1]], P[T[tris, 2]]
    box = (np.minimum(np.minimum(A, B), C) - 4 < p).all(1) & (np.maximum(np.maximum(A, B), C) + 4 > p).all(1)
    sel = np.where(box)[0]
    if len(sel) == 0: return None, 1e9, None
    cp = ptri(p, A[sel], B[sel], C[sel]); d = np.linalg.norm(cp - p, axis=1); k = np.argmin(d); t = tris[sel[k]]
    n = np.cross(B[sel[k]] - A[sel[k]], C[sel[k]] - A[sel[k]]); n /= np.linalg.norm(n) + 1e-12
    return t, float(d[k]), float((p - cp[k]) @ n)
PRI = ["A", "B", "C", "D", "E", "F"]; PCOL = {"A": (230, 40, 200), "B": (255, 150, 0), "C": (40, 110, 255), "D": (130, 40, 190), "E": (30, 170, 60), "F": (150, 90, 40), "none": (110, 110, 110), "main": (0, 200, 220)}
res = []; tiles = {}
rng = np.random.RandomState(3)
UMi = np.where(marg_d & up_d)[0]; LMi = np.where(marg_d & lo_d)[0]; LV = np.unique(T[LASHT])
for st in STATES_:
    P = S[f"B{st}"]
    nrm = np.cross(P[T[:, 1]] - P[T[:, 0]], P[T[:, 2]] - P[T[:, 0]])
    for vn, yaw in VIEWS_.items():
        V = view_coords(P, yaw); dv = ortho(None, yaw)[2]
        keep = np.where((cls == "lash") | (cls == "crease") | ((nrm @ dv) > 0))[0]            # single-sided: back faces of skin / disc / backing are culled, lash and crease ribbons are two-sided
        Zs, Is, _, _ = raster(V, T[keep]); Is = np.where(Is >= 0, keep[np.maximum(Is, 0)], -1)
        Zd, Id, _, _ = raster(V, T)
        skin_keep = np.where(cls == "skin")[0]; Zk, Ik, _, _ = raster(V, T[skin_keep]); Ik = np.where(Ik >= 0, skin_keep[np.maximum(Ik, 0)], -1)
        Em = (Is >= 0) & (cls[np.maximum(Is, 0)] == "eye"); lab, nlab = ndimage.label(Em)
        areas = ndimage.sum(Em, lab, range(1, nlab + 1)) * PX * PX if nlab else []
        main = 1 + int(np.argmax(areas)) if nlab and max(areas) >= 2.0 and st <= 95 else None
        tile = np.zeros(Em.shape, np.uint8); tilemap = {}
        for L in range(1, nlab + 1):
            jj, ii = np.nonzero(lab == L); area = len(jj) * PX * PX
            if L == main: tilemap[L] = "main"; continue
            sel = rng.choice(len(jj), min(25, len(jj)), replace=False); votes = {k: 0 for k in PRI}; xs_ = []; extra = []
            for s_ in sel:
                x, y = pix2mm(jj[s_], ii[s_]); zv = Zs[jj[s_], ii[s_]]; p = unproject(np.array([x]), np.array([y]), np.array([zv]), yaw)[0]; xs_.append(p[0])
                u = UMi[np.argmin(np.linalg.norm(P[UMi] - p, axis=1))]; l = LMi[np.argmin(np.linalg.norm(P[LMi] - p, axis=1))]
                g3 = float(np.linalg.norm(P[u] - P[l])); dyf = float(P[u, 1] - P[l, 1]); dm = float(min(np.linalg.norm(P[u] - p), np.linalg.norm(P[l] - p)))
                lab_s = set()
                if g3 >= 0.25 and dm < 2.5: lab_s.add("A" if dyf >= 0.2 else "B")
                if dm > 1.0:
                    t_, dist, sg = nearest_tri(p, skin_keep, P)
                    if t_ is not None and dist < 1.5 and sg > 0.05: lab_s.add("C")
                    if Ik[jj[s_], ii[s_]] < 0: lab_s.add("D")
                lq = LV[np.linalg.norm(P[LV] - p, axis=1) < 1.5]
                if len(lq):
                    dd = [nearest_tri(P[q], skin_keep, P)[1] for q in lq[:: max(1, len(lq) // 6)]]
                    if max(dd) > 0.3: lab_s.add("E")
                if not (Id[jj[s_], ii[s_]] >= 0 and cls[Id[jj[s_], ii[s_]]] == "eye"): lab_s.add("F")
                for k in lab_s: votes[k] += 1
                extra.append((g3, dyf, dm))
            labels = [k for k in PRI if votes[k] / len(sel) >= 0.3]; prim = labels[0] if labels else "none"
            tilemap[L] = prim
            e = np.array(extra); res.append(dict(view=vn, blink=st, area_mm2=round(area, 3), pixels=len(jj), centroid_x_mm=round(float(np.mean(xs_)), 1), labels=labels, primary=prim, vote_fraction={k: round(votes[k] / len(sel), 2) for k in PRI},
                                                  g3_median=round(float(np.median(e[:, 0])), 2), front_dy_median=round(float(np.median(e[:, 1])), 2), margin_dist_median=round(float(np.median(e[:, 2])), 2)))
        tiles[(vn, st)] = (lab, tilemap, Is, Em, main)
        mm = {k: round(sum(r["area_mm2"] for r in res if r["view"] == vn and r["blink"] == st and r["primary"] == k), 3) for k in PCOL if k != "main"}
        print(vn, st, "components", nlab, "main", None if main is None else round(float(areas[main - 1]), 1), "fragments", sum(1 for r in res if r["view"] == vn and r["blink"] == st), "area by primary cause mm2", {k: v for k, v in mm.items() if v})
json.dump(res, open("tools/SuiyueHairV2/e12f1/f1c.json", "w"), indent=1)
# ---- figure: crop around the eye, one tile per view/state ----
cx0, cx1, cy0, cy1 = 0, 0, 0, 0
W = 400; H = 190; fig = Image.new("RGB", (len(STATES_) * W, len(VIEWS_) * H + 80), "white"); d = ImageDraw.Draw(fig)
for r_, vn in enumerate(VIEWS_):
    for c_, st in enumerate(STATES_):
        lab, tilemap, Is, Em, main = tiles[(vn, st)]; h, w = Em.shape
        img = np.full((h, w, 3), 236, np.uint8); m = Is >= 0
        for k, col in (("skin", (226, 190, 160)), ("lash", (40, 30, 30)), ("backing", (226, 190, 160)), ("crease", (205, 170, 145))): img[m & (cls[np.maximum(Is, 0)] == k)] = col
        for L, pr in tilemap.items(): img[lab == L] = PCOL[pr]
        ys, xs = np.nonzero(Em | (m & (cls[np.maximum(Is, 0)] == "lash")))
        x0, x1, y0, y1 = (xs.min() - 25, xs.max() + 25, ys.min() - 25, ys.max() + 25) if len(xs) else (0, w, 0, h)
        im = Image.fromarray(img[max(0, y0):y1, max(0, x0):x1]); im = im.resize((W - 4, H - 4), Image.NEAREST); fig.paste(im, (c_ * W + 2, r_ * H + 2))
        nfr = sum(1 for r in res if r["view"] == vn and r["blink"] == st); ar = sum(r["area_mm2"] for r in res if r["view"] == vn and r["blink"] == st)
        d.rectangle([c_ * W + 2, r_ * H + 2, c_ * W + 230, r_ * H + 20], fill=(0, 0, 0)); d.text((c_ * W + 6, r_ * H + 4), f"{vn}  Blink {st}%  {nfr} fragments {ar:.2f} mm2", fill=(255, 255, 0), font=font(13))
x = 10; y = len(VIEWS_) * H + 6
for k, nm in (("main", "normal remaining opening"), ("A", "A real 3D gap"), ("B", "B depth mismatch (closed in front view)"), ("C", "C disc in front of skin"), ("D", "D hole in skin cover"), ("E", "E lash separated"), ("F", "F back-face cull"), ("none", "no cause found")):
    d.rectangle([x, y, x + 16, y + 16], fill=PCOL[k]); d.text((x + 22, y), nm, fill="black", font=font(14)); x += 40 + int(d.textlength(nm, font=font(14)))
d.text((10, y + 26), "Fragment colour = primary cause (priority A..F, a fragment can carry several, see f1c.json). Dark = lash ribbon, tan = skin. Single-sided render of the Unity-skinned D0 lab mesh, orthographic, 0.1 mm per pixel.", fill="black", font=font(14))
d.text((10, y + 48), "Views: front; inner 45 = camera on the nose side; outer 45 and side = camera on the character's left (outer side of this eye).", fill="black", font=font(14))
fig.save("tools/SuiyueHairV2/e12f1/boards/fragments.jpg", quality=90)
