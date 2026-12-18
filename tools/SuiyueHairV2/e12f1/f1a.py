"""F1-A: structure breakdown of the D0 lab mesh + eyeball-disc shape measurement + diagnostic-colour structure figure."""
import json, os
exec(open("tools/SuiyueHairV2/e12f1/common.py", encoding="utf-8").read())
from PIL import Image, ImageDraw, ImageFont
font = lambda s: ImageFont.truetype("C:/Windows/Fonts/arial.ttf", s)
out = {}
cnt = {k: int((LAB == k).sum()) for k in COL}; out["triangles_by_structure"] = cnt; print(cnt)
# ---- the disc: plane / sphere / quadric ----
P = S["B0"]; dv = np.unique(T[cls == "eye"]); Q = P[dv]; c = Q.mean(0); U, sv, vt = np.linalg.svd(Q - c); n = vt[2]
if n[2] < 0: n = -n
e1, e2 = vt[0], vt[1]; uu = (Q - c) @ e1; vv = (Q - c) @ e2; hh = (Q - c) @ n
M_ = np.c_[np.ones(len(Q)), uu, vv, 0.5 * uu ** 2, uu * vv, 0.5 * vv ** 2]; co = np.linalg.lstsq(M_, hh, rcond=None)[0]; res = hh - M_ @ co
H = np.array([[co[3], co[4]], [co[4], co[5]]]); k = np.linalg.eigvalsh(H)
A_ = np.c_[2 * Q, np.ones(len(Q))]; sol = np.linalg.lstsq(A_, (Q ** 2).sum(1), rcond=None)[0]; cen = sol[:3]; Rs = float(np.sqrt(sol[3] + cen @ cen)); rs = np.linalg.norm(Q - cen, axis=1) - Rs
tn = np.cross(P[T[cls == "eye"][:, 1]] - P[T[cls == "eye"][:, 0]], P[T[cls == "eye"][:, 2]] - P[T[cls == "eye"][:, 0]]); tn /= np.linalg.norm(tn, axis=1)[:, None]
ang = np.degrees(np.arccos(np.clip(tn @ n, -1, 1)))
out["disc"] = dict(vertices=int(len(dv)), triangles=int((cls == "eye").sum()), centroid_mm=c.round(2).tolist(), extent_min_mm=Q.min(0).round(1).tolist(), extent_max_mm=Q.max(0).round(1).tolist(),
                   plane_normal_world=n.round(3).tolist(), plane_tilt_deg_from_view_axis=float(np.degrees(np.arccos(n[2]))), plane_fit_rms_mm=float(np.sqrt((hh ** 2).mean())), plane_fit_max_mm=float(np.abs(hh).max()),
                   in_plane_rms_extent_mm=[float(sv[0] / np.sqrt(len(Q))), float(sv[1] / np.sqrt(len(Q)))], depth_range_along_plane_normal_mm=[float(hh.min()), float(hh.max())],
                   quadric_curvature_1_per_mm=k.tolist(), quadric_radii_mm=[float(1 / x) if abs(x) > 1e-6 else None for x in k], quadric_fit_rms_mm=float(np.sqrt((res ** 2).mean())),
                   sphere_fit_radius_mm=Rs, sphere_fit_centre_mm=cen.round(1).tolist(), sphere_fit_rms_mm=float(np.sqrt((rs ** 2).mean())), sphere_fit_max_mm=float(np.abs(rs).max()),
                   triangle_normal_angle_to_mean_deg_p50_p95_max=[float(np.percentile(ang, 50)), float(np.percentile(ang, 95)), float(ang.max())])
print(json.dumps(out["disc"], indent=1))
# ---- structure figure ----
def shade(Z1, I1, labs, zref):
    h, w = I1.shape; im = np.full((h, w, 3), 245, np.uint8)
    m = I1 >= 0
    for l in set(labs[I1[m]]):
        sel = m & (labs[np.maximum(I1, 0)] == l); im[sel] = COL[l]
    zz = np.clip((Z1 - zref) / 12.0, -1, 1); sh = (0.78 + 0.22 * zz)[..., None]; im = np.where(m[..., None], (im * sh).astype(np.uint8), im)
    return im
panels = []
for st, label in (("B0", "Blink 0%"), ("B100", "Blink 100%")):
    for yaw, vn in ((0.0, "front"), (-45.0, "outer 45"), (-85.0, "side (outer)")):
        Pw = S[st]; V = view_coords(Pw, yaw); Z1, I1, Z2, I2 = raster(V, T)
        panels.append((f"{label} {vn}", shade(Z1, I1, LAB, 0.0)))
fig = Image.new("RGB", (3 * 440, 2 * 330 + 160), "white"); d = ImageDraw.Draw(fig)
for i, (t, a) in enumerate(panels):
    im = Image.fromarray(a).crop((60, 40, 500, 370)) if False else Image.fromarray(a)
    im = im.resize((int(im.size[0] * 0.73), int(im.size[1] * 0.73)), Image.NEAREST).crop((0, 0, 440, 322)); x, y = (i % 3) * 440, (i // 3) * 330
    fig.paste(im, (x, y)); d.rectangle([x, y, x + 210, y + 22], fill=(0, 0, 0)); d.text((x + 5, y + 3), "D0 " + t + " (lab mesh, ortho)", fill=(255, 255, 0), font=font(14))
y = 2 * 330 + 8; xs = 12
for k, c in COL.items():
    d.rectangle([xs, y, xs + 18, y + 18], fill=c); d.text((xs + 24, y), f"{k} ({cnt[k]})", fill="black", font=font(16)); xs += 24 + int(d.textlength(f"{k} ({cnt[k]})", font=font(16))) + 18
dd = out["disc"]
d.text((12, y + 34), f"Eyeball disc: not a sphere and not flat. Shallow bowl, {dd['vertices']} vertices, {dd['extent_max_mm'][0]-dd['extent_min_mm'][0]:.0f} x {dd['extent_max_mm'][1]-dd['extent_min_mm'][1]:.0f} mm, depth {dd['extent_max_mm'][2]-dd['extent_min_mm'][2]:.0f} mm along z, plane tilted {dd['plane_tilt_deg_from_view_axis']:.0f} deg;", fill="black", font=font(16))
d.text((12, y + 58), f"quadric radii {dd['quadric_radii_mm'][0]:.0f} / {dd['quadric_radii_mm'][1]:.0f} mm (fit rms {dd['quadric_fit_rms_mm']:.2f}), best sphere R {dd['sphere_fit_radius_mm']:.0f} mm (rms {dd['sphere_fit_rms_mm']:.2f}, max {dd['sphere_fit_max_mm']:.1f}).  Shading = depth toward the viewer (darker = deeper).", fill="black", font=font(16))
d.text((12, y + 82), "Left eye of the character, mm relative to the eye centre. Outer views look from the character's left (outer side of this eye). Diagnostic colours show which structure is front-most at each pixel.", fill="black", font=font(16))
fig.save("tools/SuiyueHairV2/e12f1/boards/structure.jpg", quality=92)
json.dump(out, open("tools/SuiyueHairV2/e12f1/f1a.json", "w"), indent=1)
