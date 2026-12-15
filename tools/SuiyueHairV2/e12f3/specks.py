"""F3-A: locate the real Unity eyeball specks (inner yaw scan, F2, flat partition renders) in lab space by unprojecting the pixels through the exact Unity camera and intersecting the eye-disc triangles of the Unity-skinned dump."""
exec(open("tools/SuiyueHairV2/e12f2/lib2.py", encoding="utf-8").read())
import json
from PIL import Image
ids2, T2, cls2, S2 = load("F2")
EC = np.array([-0.0481, 1.5451, 0.0595]); TG = np.array([-0.050, 1.546, 0.085]); TAN = np.tan(np.radians(4.0))
def ray(px, py, yawin):
    a = np.radians(yawin); d = np.array([np.sin(a), 0, np.cos(a)]); fw = -d; rt = np.cross([0, 1, 0], fw); rt /= np.linalg.norm(rt); up = np.cross(fw, rt)
    u = (px + .5 - 300) / 300; v = (300 - py - .5) / 300; o = TG + d * 0.5; dr = fw + u * TAN * rt + v * TAN * up; return (o - EC) * 1000, dr / np.linalg.norm(dr)
def hit(o, dr, P, tris):
    A = P[tris[:, 0]]; E1 = P[tris[:, 1]] - A; E2 = P[tris[:, 2]] - A; h = np.cross(dr, E2); a = (E1 * h).sum(1); ok = np.abs(a) > 1e-12; f = np.where(ok, 1 / np.where(ok, a, 1), 0)
    s = o - A; u = f * (s * h).sum(1); q = np.cross(s, E1); v = f * (q * dr).sum(1); t = f * (q * E2).sum(1); m = ok & (u >= 0) & (v >= 0) & (u + v <= 1) & (t > 0); return np.where(m)[0], t[m]
out = {}
for yaw in (50, 55, 60, 65, 70):
    for w in (95, 100):
        im = np.asarray(Image.open(f"Library/E12F3/shots/F2_part_in{yaw}_{w}.png").convert("RGB")).astype(int)
        m = (im[..., 1] > 120) & (im[..., 0] < 90) & (im[..., 2] < 120); lab, n = ndimage.label(m); P = S2[f"B{w}"]
        for L in range(1, n + 1):
            jj, ii = np.nonzero(lab == L); c = (jj.mean(), ii.mean()); o, dr = ray(ii.mean(), jj.mean(), yaw)
            ti, tt = hit(o, dr, P, T[cls == "eye"]); ti = np.where(cls == "eye")[0][ti] if len(ti) else ti
            ts, tts = hit(o, dr, P, T[(cls == "skin")]); ts = np.where(cls == "skin")[0][ts] if len(ts) else ts
            tb, ttb = hit(o, dr, P, T[(cls == "backing")]); 
            rec = dict(yaw=yaw, w=w, px=int(len(jj)), img=[round(c[1], 1), round(c[0], 1)])
            if len(ti):
                k = int(np.argmin(tt)); pt = o + dr * tt[k]; rec["eye_hit"] = pt.round(1).tolist(); ds = [float(x) for x in tts if x < tt[k] - 0.02]; rec["skin_in_front_of_hit"] = len(ds); rec["skin_hits_behind_or_at"] = int(len(tts) - len(ds)); rec["backing_in_front"] = int(sum(1 for x in ttb if x < tt[k] - 0.02))
            else: rec["eye_hit"] = None
            out[f"{yaw}|{w}|{L}"] = rec; print(rec)
json.dump(out, open("tools/SuiyueHairV2/e12f3/specks.json", "w"))
