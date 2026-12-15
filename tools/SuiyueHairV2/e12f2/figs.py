"""F2 boards: Unity close-ups D0 | F2, section comparison, displacement map, pixel-count curves, combination regression."""
import json
exec(open("tools/SuiyueHairV2/e12f1/common.py", encoding="utf-8").read())
ids2, T2, cls2, S2 = load("F2")
from PIL import Image, ImageDraw, ImageFont
font = lambda s: ImageFont.truetype("C:/Windows/Fonts/arial.ttf", s)
SH = "Library/E12F/shots/"; B = "tools/SuiyueHairV2/e12f2/boards/"
# ---- 1. Unity close-ups of the outer-end slit: rows = Blink weights, column pairs = views (D0 | F2) ----
W = 300; views = [(85, "side (character's left, yaw 85)"), (45, "outer 45"), (0, "front")]; ws = [85, 90, 95, 100]
fig = Image.new("RGB", (6 * W, 4 * W + 70), "white"); d = ImageDraw.Draw(fig)
for r, w in enumerate(ws):
    for v, (yaw, nm) in enumerate(views):
        for c, var in enumerate(("D0", "F2")):
            a = Image.open(f"{SH}{var}_slit{yaw}_{w}.png").convert("RGB").resize((W, W), Image.LANCZOS); x, y = (v * 2 + c) * W, r * W; fig.paste(a, (x, y))
            d.rectangle([x, y, x + 150, y + 18], fill=(0, 0, 0)); d.text((x + 4, y + 2), f"{var}  Blink {w}%", fill=(255, 255, 0), font=font(13))
for v, (yaw, nm) in enumerate(views): d.text((v * 2 * W + 6, 4 * W + 6), nm, fill="black", font=font(16))
d.text((6, 4 * W + 30), "Unity renders, real materials, hair off, gaze 0, same camera/light/resolution (3.4 deg fov, ~30 mm window) centred on the outer-end slit (lab point x -12.5 y -1.2 z -5 mm). Left eye of the character.", fill="black", font=font(14))
d.text((6, 4 * W + 48), "Frames are single renders at the stated Blink weight (not a video).", fill="black", font=font(14))
fig.save(B + "close_up_D0_vs_F2.jpg", quality=90)
# ---- 2. section comparison ----
src = open("tools/SuiyueHairV2/e12f1/f1b.py", encoding="utf-8").read(); exec(src[src.index("def section"):src.index("res = {}; panels")])
idx = {k: np.where(LAB == k)[0] for k in COL}
xs_ = [-13.5, -12.5, -11.5, -9.5]; wsec = [90, 95, 100]; cw, ch = 330, 250
fig = Image.new("RGB", (cw * len(wsec) + 70, ch * len(xs_) + 60), "white"); d = ImageDraw.Draw(fig)
for r, x0 in enumerate(xs_):
    zc = float(np.mean(S["B0"][np.unique(T[cls == "eye"])][:, 2][np.abs(S["B0"][np.unique(T[cls == "eye"])][:, 0] - x0) < 2.5]))
    for c, w in enumerate(wsec):
        ox, oy = 70 + c * cw, 30 + r * ch; d.rectangle([ox, oy, ox + cw - 6, oy + ch - 6], outline=(190, 190, 190))
        X = lambda z: ox + (z - (zc - 8)) / 16 * (cw - 6); Y = lambda y: oy + (ch - 6) - (y + 8) / 16 * (ch - 6)
        for var, SS, wide in (("D0", S, 1), ("F2", S2, 2)):
            P = SS[f"B{w}"]
            for k in ("upper lid", "lower lid", "eye", "lash"):
                col = COL[k] if var == "F2" else tuple(int(0.45 * v + 0.55 * 200) for v in COL[k])
                for y0, z0, y1, z1 in section(P, idx[k], x0): d.line([(X(z0), Y(y0)), (X(z1), Y(y1))], fill=col, width=3 if var == "F2" else 1)
        d.text((ox + 4, oy + 3), f"x={x0}  Blink {w}%", fill="black", font=font(13))
xs0 = 70
for k in ("upper lid", "lower lid", "eye", "lash"): d.line([(xs0, 14), (xs0 + 24, 14)], fill=COL[k], width=4); d.text((xs0 + 30, 6), k, fill="black", font=font(14)); xs0 += 120
d.text((xs0 + 10, 6), "thick = F2, thin pale = D0; plane x=const, viewer to the right, up = y, mm", fill="black", font=font(13))
fig.save(B + "sections_D0_vs_F2.jpg", quality=90)
# ---- 3. displacement map ----
mv = np.where(np.linalg.norm(S2["B100"] - S["B100"], axis=1) > 0.01)[0]; mag = np.linalg.norm(S2["B100"] - S["B100"], axis=1)
def shade(Z1, I1):
    h, w = I1.shape; im = np.full((h, w, 3), 245, np.uint8); m = I1 >= 0
    for l in set(LAB[I1[m]]): sel = m & (LAB[np.maximum(I1, 0)] == l); im[sel] = COL[l]
    return np.where(m[..., None], (im * 0.85).astype(np.uint8), im)
panels = []
for st, yaw, nm in (("B100", 0.0, "front, Blink 100%"), ("B100", -45.0, "outer 45, Blink 100%"), ("B100", -85.0, "side, Blink 100%")):
    P = S[st]; V = view_coords(P, yaw); Z1, I1, _, _ = raster(V, T); im = Image.fromarray(shade(Z1, I1)); dd = ImageDraw.Draw(im)
    for i in mv:
        a = view_coords(S[st][i][None], yaw)[0]; b = view_coords(S2[st][i][None], yaw)[0]
        pa = ((a[0] + 30) / PX, (22 - a[1]) / PX); pb = ((a[0] + 30 + 6 * (b[0] - a[0])) / PX, (22 - a[1] - 6 * (b[1] - a[1])) / PX)
        t = min(1, mag[i] / 0.8); col = (int(255 * t), int(60 * (1 - t)), int(255 * (1 - t))); dd.line([pa, pb], fill=col, width=3); dd.ellipse([pa[0] - 4, pa[1] - 4, pa[0] + 4, pa[1] + 4], outline=col, width=2)
    xs = view_coords(S[st][mv], yaw); cx = (xs[:, 0].mean() + 30) / PX; cy = (22 - xs[:, 1].mean()) / PX
    im = im.crop((int(cx - 160), int(cy - 140), int(cx + 160), int(cy + 140))).resize((480, 420), Image.NEAREST); panels.append((nm, im))
fig = Image.new("RGB", (3 * 480, 420 + 90), "white"); d = ImageDraw.Draw(fig)
for i, (nm, im) in enumerate(panels): fig.paste(im, (i * 480, 0)); d.rectangle([i * 480, 0, i * 480 + 230, 20], fill=(0, 0, 0)); d.text((i * 480 + 4, 3), nm, fill=(255, 255, 0), font=font(14))
d.text((6, 428), f"F2 moves {len(mv)} lower-lid skin vertices (both stacked shell layers), max {mag.max():.2f} mm, upward (+y) only. Arrows = displacement x6 (blue small -> red 0.8 mm). Colours = structure (blue upper lid, green lower lid, orange margin, cyan eyeball, red lash).", fill="black", font=font(13))
d.text((6, 448), f"Not moved: upper lid, lash ribbon, eyeball disc, backing, crease, hinge corner (all 0.000 mm vs D0 at every weight). Rest pose identical. Closed-pose x of the moved vertices: {S['B100'][mv,0].min():.1f} .. {S['B100'][mv,0].max():.1f} mm.", fill="black", font=font(13))
fig.save(B + "displacement_map.jpg", quality=90)
# ---- 4. pixel counts ----
pix = json.load(open("tools/SuiyueHairV2/e12f2/pix.json")); vs = [("F", "front"), ("L45", "outer 45"), ("Side", "side (yaw 85)"), ("Y75", "yaw 75"), ("Y95", "yaw 95"), ("R45", "inner 45")]
fig = Image.new("RGB", (3 * 420, 2 * 300), "white"); d = ImageDraw.Draw(fig)
for i, (v, nm) in enumerate(vs):
    ox, oy = (i % 3) * 420 + 50, (i // 3) * 300 + 30; mx = max(1, max(pix[f"D0|{v}"][str(w)][0] for w in range(90, 101)))
    X = lambda w: ox + (w - 90) / 10 * 340; Y = lambda c: oy + 220 - (min(c, mx) / mx) * 200
    d.rectangle([ox, oy, ox + 340, oy + 220], outline=(190, 190, 190)); d.text((ox, oy - 20), f"{nm}: eyeball pixels, Blink 90-100%", fill="black", font=font(13))
    for var, col in (("D0", (130, 130, 130)), ("F2", (200, 30, 30))):
        pts = [(X(w), Y(pix[f"{var}|{v}"][str(w)][0])) for w in range(90, 101)]; d.line(pts, fill=col, width=3)
    d.text((ox + 4, oy + 4), f"max {mx} px   100%: D0 {pix['D0|' + v]['100'][0]} / F2 {pix['F2|' + v]['100'][0]}   98%: {pix['D0|' + v]['98'][0]} / {pix['F2|' + v]['98'][0]}", fill="black", font=font(12))
d.text((10, 585), "grey = D0, red = F2. Unity flat-partition renders, 600x600, same camera / mask (eyeball green).", fill="black", font=font(13))
fig.save(B + "pixel_counts.jpg", quality=90)
# ---- 5. combos ----
fig = Image.new("RGB", (6 * 240, 3 * 240 + 40), "white"); d = ImageDraw.Draw(fig)
for r, key in enumerate(("Eye_Smile", "Eye_Wide", "Mouth_A")):
    for v, vn in enumerate(("F", "L45", "Side")):
        for c, var in enumerate(("D0", "F2")):
            a = Image.open(f"{SH}{var}_combo_{key}_{vn}_100.png").convert("RGB"); w_, h_ = a.size; a = a.crop((w_ // 5, h_ // 4, w_ * 4 // 5, h_ * 3 // 4)).resize((240, 240), Image.LANCZOS); x = (v * 2 + c) * 240; fig.paste(a, (x, r * 240))
            d.rectangle([x, r * 240, x + 190, r * 240 + 16], fill=(0, 0, 0)); d.text((x + 3, r * 240 + 1), f"{var} {key} + Blink 100", fill=(255, 255, 0), font=font(12))
d.text((6, 3 * 240 + 8), "Columns: front, outer 45, side. Real materials, hair off. Eye_Smile 44, Eye_Wide 85, Mouth_A 80, each with Blink 100.", fill="black", font=font(14))
fig.save(B + "combos_D0_vs_F2.jpg", quality=90)
print("figures written")
