"""G3: weight curves from the real Play Mode per-frame logs (one dot = one real frame)."""
import csv
from PIL import Image, ImageDraw, ImageFont
F = lambda s: ImageFont.truetype("C:/Windows/Fonts/arial.ttf", s)
LOG = "tools/SuiyueHairV2/e12g3/logs/"; B = "tools/SuiyueHairV2/e12g3/boards/"
rows = lambda n: [{k: float(v) for k, v in r.items()} for r in csv.DictReader(open(f"{LOG}{n}.csv"))]
def plot(name, title, W=980, H=300, tmax=450):
    t = Image.new("RGB", (W, H + 40), "white"); dr = ImageDraw.Draw(t); L, Rr, Tp, Bm = 50, 15, 30, 28; ph = H - Bm - Tp + 10; dr.text((6, 4), title, fill="black", font=F(12)); dr.rectangle([L, Tp, W - Rr, Tp + ph], outline=(150, 150, 150))
    for g in range(5): dr.text((6, Tp + ph * g / 4 - 6), f"{100 * (1 - g / 4):.0f}", fill="black", font=F(10))
    for k in range(0, tmax + 1, 50): xx = L + (W - Rr - L) * k / tmax; dr.text((xx - 8, Tp + ph + 3), f"{k}", fill="black", font=F(10)); dr.line([xx, Tp, xx, Tp + ph], fill=(238, 238, 238))
    dr.text((W // 2 - 30, H + 20), "game time (ms)", fill="black", font=F(10)); R = rows(name); ts = [r["game_ms"] for r in R]
    for i, (k, col, lab) in enumerate((("blink", (0, 0, 0), "Blink (T2)"), ("req_wide", (150, 150, 150), "Eye_Wide request"), ("smoothed_wide", (30, 120, 200), "Eye_Wide smoothed"), ("final_wide", (200, 30, 120), "Eye_Wide final = renderer weight"))):
        pts = [(L + (W - Rr - L) * x / tmax, Tp + ph - ph * min(max(r[k], 0), 100) / 100) for x, r in zip(ts, R)]; dr.line(pts, fill=col, width=2)
        for p in pts: dr.ellipse([p[0] - 2, p[1] - 2, p[0] + 2, p[1] + 2], fill=col)
        dr.text((L + 8 + i * 185, Tp + 3), lab, fill=col, font=F(11))
    return t
for scn in ("fix85", "rise35", "drop130", "cancel50", "double", "repeat150"): plot(f"t_{scn}_60_p00_g0", f"PLAY MODE log: {scn} @60 fps (one dot per real frame, T2 + G2c)").save(B + f"log_{scn}_60.png")
for name, lab in (("t_fix85_20_p00_g0", "20 fps phase 0: plain T2 (never reaches full closure)"), ("t_fix85_20_p00_g1", "20 fps phase 0: closure guard"), ("t_fix85_0_p00_g0", "jitter (60 fps target + random sleeps) plain T2")):
    plot(name, "PLAY MODE log: " + lab).save(B + f"log_{name}.png")
print("ok")
