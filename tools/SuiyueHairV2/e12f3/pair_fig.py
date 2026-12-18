"""Raking-light diagnostic (offline flat/vertex-averaged Lambert, NOT the Unity shader) around the new F2 crossing at Blink 100, D0 | F2."""
exec(open("tools/SuiyueHairV2/e12f1/common.py", encoding="utf-8").read())
ids2, T2, cls2, S2 = load("F2")
from PIL import Image, ImageDraw, ImageFont
font = lambda s: ImageFont.truetype("C:/Windows/Fonts/arial.ttf", s)
Q = np.array([-14.18, -0.97, -5.09]); sk = np.where(cls == "skin")[0]
def vnormals(P):
    n = np.cross(P[T[:, 1]] - P[T[:, 0]], P[T[:, 2]] - P[T[:, 0]]); vn = np.zeros((NV, 3))
    for k in range(3): np.add.at(vn, T[:, k], n)
    vn /= np.linalg.norm(vn, axis=1)[:, None] + 1e-12; return n / (np.linalg.norm(n, axis=1)[:, None] + 1e-12), vn
def render(P, yaw, light, flat):
    V = view_coords(P, yaw); keep = np.where(cls != "crease")[0]
    nrm = np.cross(P[T[:, 1]] - P[T[:, 0]], P[T[:, 2]] - P[T[:, 0]]); dv = ortho(None, yaw)[2]
    keep = np.where((cls == "lash") | ((nrm @ dv) > 0))[0]; Z1, I1, _, _ = raster(V, T[keep]); I1 = np.where(I1 >= 0, keep[np.maximum(I1, 0)], -1)
    fn, vn = vnormals(P); tn = fn if flat else vn[T].mean(1); tn = tn / (np.linalg.norm(tn, axis=1)[:, None] + 1e-12)
    lam = np.clip(tn @ light, 0, 1); lam = 0.25 + 0.75 * lam
    img = np.full(I1.shape + (3,), 235, np.uint8); m = I1 >= 0
    base = np.array([[222, 184, 135] if cls[t] != "lash" else [30, 30, 30] for t in range(len(T))])
    img[m] = (base[I1[m]] * lam[I1[m]][:, None]).astype(np.uint8); return img, V
def crop(img, yaw, P):
    c = view_coords(Q[None], yaw)[0]; i = int((c[0] + 30) / PX); j = int((22 - c[1]) / PX); r = 60
    return Image.fromarray(img[max(0, j - r):j + r, max(0, i - r):i + r]).resize((300, 300), Image.NEAREST)
L = lambda az, el: np.array([np.cos(el) * np.sin(az), np.sin(el), np.cos(el) * np.cos(az)])
setups = [("front, light from above-left", 0.0, L(-0.9, 0.7), False), ("outer 45, light from the nose side", -45.0, L(0.9, 0.2), False), ("side, light from above", -85.0, L(0, 1.2), False), ("outer 45, flat shading (worst case)", -45.0, L(0.6, 0.5), True)]
fig = Image.new("RGB", (8 * 300 // 2 * 1, 300 * 2 + 50), "white"); fig = Image.new("RGB", (4 * 300, 2 * 300 + 60), "white"); d = ImageDraw.Draw(fig)
for c, (nm, yaw, li, flat) in enumerate(setups):
    for r, (var, SS) in enumerate((("D0", S), ("F2", S2))):
        img, V = render(SS["B100"], yaw, li, flat); fig.paste(crop(img, yaw, SS["B100"]), (c * 300, r * 300)); dd = ImageDraw.Draw(fig); dd.rectangle([c * 300, r * 300, c * 300 + 290, r * 300 + 17], fill=(0, 0, 0)); dd.text((c * 300 + 3, r * 300 + 1), f"{var} {nm}", fill=(255, 255, 0), font=font(11))
d.text((6, 610), "Crop 12 mm wide around the new crossing (lab x -14.2, y -1.0, z -5.1), Blink 100%. Offline Lambert shading of the Unity-skinned lab mesh (vertex-averaged normals unless flat) - a diagnostic, not the game shader.", fill="black", font=font(12))
d.text((6, 628), "Tan = skin, dark = lash ribbon. A visible crease/step at the centre in F2 that is absent in D0 would mean a real surface defect.", fill="black", font=font(12))
fig.save("tools/SuiyueHairV2/e12f3/boards/f2_crossing_raking.jpg", quality=90)
