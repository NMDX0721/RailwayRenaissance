"""F3-A figures: (1) real vs partition close-ups of the inner-side specks, (2) horizontal sections through the speck line of sight, (3) angle x weight statistics."""
import json
exec(open("tools/SuiyueHairV2/e12f2/lib2.py", encoding="utf-8").read())
exec(open("tools/SuiyueHairV2/e12f3/specks.py", encoding="utf-8").read().split("out = {}")[0].split("ids2, T2")[1].join(["ids2, T2", ""]) if False else "")
from PIL import Image, ImageDraw, ImageFont
F = lambda s: ImageFont.truetype("C:/Windows/Fonts/arial.ttf", s)
ids2, T2, cls2, S2 = load("F2")
EC = np.array([-0.0481, 1.5451, 0.0595]); TG = np.array([-0.050, 1.546, 0.085]); TAN = np.tan(np.radians(4.0))
SH = "Library/E12F3/shots/"
# ---- figure 1: real / partition at the speck, B95 B100, yaw 55 60 70 (crop 150x150 around the speck, x4)
cr = {55: (25, 273), 60: (48, 267), 70: (103, 263)}
fig = Image.new("RGB", (6 * 300, 2 * 300 + 70), "white"); d = ImageDraw.Draw(fig)
for r, w in enumerate((95, 100)):
    for c, yaw in enumerate((55, 60, 70)):
        x0, y0 = cr[yaw]
        for k, kind in enumerate(("real", "part")):
            im = Image.open(f"{SH}F2_{kind}_in{yaw}_{w}.png").convert("RGB").crop((x0 - 37, y0 - 37, x0 + 38, y0 + 38)).resize((300, 300), Image.NEAREST)
            fig.paste(im, ((c * 2 + k) * 300, r * 300)); d.rectangle([(c * 2 + k) * 300, r * 300, (c * 2 + k) * 300 + 250, r * 300 + 16], fill=(0, 0, 0)); d.text(((c * 2 + k) * 300 + 3, r * 300 + 1), f"F2 {kind} inner {yaw} deg, Blink {w}", fill=(255, 255, 0), font=F(11))
d.text((6, 604), "75x75 px crops (about 8.7 mm wide) of the 600x600 Unity renders around each residual eyeball speck. 'real' = actual materials, 'part' = flat structure partition (green = eyeball, magenta = Backing, orange = lash band, grey = skin).", fill="black", font=F(12))
d.text((6, 622), "The specks are 1-8 pixel slivers (0.01-0.1 mm2) visible only in the partition render; in the real-material render they are not discernible.", fill="black", font=F(12))
fig.save("tools/SuiyueHairV2/e12f3/boards/inner_specks_real_vs_partition.jpg", quality=90)
# ---- figure 2: horizontal sections y = const through the speck lines, B0 / B50 / B95 / B100, with the line of sight
COL = {"skin": (205, 130, 90), "eye": (0, 170, 200), "backing": (220, 40, 150), "lash": (30, 30, 30), "crease": (120, 120, 120)}
def section(P, yv):
    segs = []
    for t, c in enumerate(cls):
        if c not in COL: continue
        v = P[T[t]]; s = v[:, 1] - yv
        if s.min() > 0 or s.max() < 0: continue
        pts = []
        for a, b in ((0, 1), (1, 2), (2, 0)):
            if s[a] * s[b] < 0: u = s[a] / (s[a] - s[b]); pts.append(v[a] + u * (v[b] - v[a]))
        if len(pts) == 2: segs.append((c, pts[0], pts[1]))
    return segs
def panel(yv, yaw, ws, title, W=420):
    X0, X1, Z0, Z1 = -10, 46, -12, 14; sc = W / (X1 - X0); H = int((Z1 - Z0) * sc)
    out = Image.new("RGB", (len(ws) * W, H + 20), "white"); dd = ImageDraw.Draw(out)
    a = np.radians(yaw); d_ = np.array([np.sin(a), 0, np.cos(a)])
    for i, w in enumerate(ws):
        P = S2[f"B{w}"]
        for c, p, q in section(P, yv):
            f = lambda pt: (i * W + (pt[0] - X0) * sc, (Z1 - pt[2]) * sc + 20)
            dd.line([f(p), f(q)], fill=COL[c], width=2)
        # line of sight toward the viewer through the speck (lab x at z=7.1 for this yaw), drawn as a thin line
        p0 = np.array([{55: 26.1, 60: 23.3, 70: 13.5}[yaw], yv, 7.1])
        for s in np.linspace(0, 60, 2):
            pass
        pe = p0 + d_ * 40
        dd.line([(i * W + (p0[0] - X0) * sc, (Z1 - p0[2]) * sc + 20), (i * W + (pe[0] - X0) * sc, (Z1 - pe[2]) * sc + 20)], fill=(255, 0, 0), width=1)
        dd.text((i * W + 4, 2), f"{title}  Blink {w}%", fill="black", font=F(12))
    return out
rows = [panel(4.6, 60, (0, 50, 95, 100), "y=4.6"), panel(5.1, 70, (0, 50, 95, 100), "y=5.1")]
ff = Image.new("RGB", (rows[0].width, sum(r.height for r in rows) + 60), "white"); y = 0
for r in rows: ff.paste(r, (0, y)); y += r.height
dd = ImageDraw.Draw(ff)
dd.text((6, y + 4), "Horizontal sections of the Unity-skinned F2 lab mesh, top view (x to the right = nose side, z up = toward viewer, mm). skin=tan, eyeball=cyan, Backing=magenta, lash=black. Red = line of sight from the inner-side camera (yaw 60 top, yaw 70 bottom) through the speck.", fill="black", font=F(12))
dd.text((6, y + 22), "At Blink 95-100 the eyeball front (z~7) stays exposed along the grazing line because no skin triangle crosses it; at Blink 0 the upper-lid skin island 684 was in the path.", fill="black", font=F(12))
ff.save("tools/SuiyueHairV2/e12f3/boards/inner_channel_sections.jpg", quality=90)
# ---- figure 3: statistics (Unity pixel counts and the offline patch result), table image
pix = json.load(open("tools/SuiyueHairV2/e12f3/pix3.json"))
ANG = [30, 45, 50, 55, 60, 65, 70, 75, 85]; WS = [0, 50, 75, 85, 90, 95, 98, 100]
tab = Image.new("RGB", (1150, 80 + 24 * (len(ANG) + 1)), "white"); t = ImageDraw.Draw(tab)
t.text((6, 4), "Unity eyeball pixels (600x600, 0.117 mm/px -> 1 px = 0.0136 mm2), F2 flat-partition renders, inner-side yaw x Blink weight; bracket = connected components. D0 identical at 95/100.", fill="black", font=F(12))
t.text((6, 22), "Offline patch raster (45 mm radius dump) reports 17.7 mm2 at yaw 60 / Blink 100; Unity reports 8 px = 0.11 mm2. The offline figure is a truncation artifact (see REPORT).", fill=(160, 0, 0), font=F(12))
t.text((10, 50), "yaw", fill="black", font=F(12))
for j, w in enumerate(WS): t.text((70 + j * 130, 50), f"Blink {w}%", fill="black", font=F(12))
for i, a in enumerate(ANG):
    t.text((10, 76 + i * 24), f"{a}", fill="black", font=F(13))
    for j, w in enumerate(WS):
        n, cnt = pix[f"F2|{a}|{w}"]; late = w >= 95 and n > 0
        t.text((70 + j * 130, 76 + i * 24), f"{n} ({cnt})", fill=(190, 0, 0) if late else "black", font=F(13))
tab.save("tools/SuiyueHairV2/e12f3/boards/inner_angle_weight_stats.jpg", quality=92)
print("ok")
