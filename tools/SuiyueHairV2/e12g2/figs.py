"""G2 figures: weight logs (time - Blink - request - smoothed - final), per-fps comparison, dynamic videos (per-weight Unity renders sequenced by the simulated controller; NOT a Play Mode recording)."""
import csv, subprocess, shutil, os
from PIL import Image, ImageDraw, ImageFont
F = lambda s: ImageFont.truetype("C:/Windows/Fonts/arial.ttf", s)
LG = "tools/SuiyueHairV2/e12g2/logs/"; B = "tools/SuiyueHairV2/e12g2/boards/"; S = "Library/E12G2/shots/"
def rows(n): return list(csv.DictReader(open(LG + n + ".csv")))
def plot(file, series, title, W=980, H=320, tmax=None):
    t = Image.new("RGB", (W, H + 40), "white"); d = ImageDraw.Draw(t); L, R, Tp, Bm = 50, 15, 30, 28; tm = tmax or max(max(s[2]) for s in series); ph = H - Bm - Tp + 10
    d.text((6, 4), title, fill="black", font=F(12)); d.rectangle([L, Tp, W - R, Tp + ph], outline=(150, 150, 150))
    for g in range(5): yy = Tp + ph * g / 4; d.text((6, yy - 6), f"{100 * (1 - g / 4):.0f}", fill="black", font=F(10))
    for k in range(0, int(tm) + 1, 50): xx = L + (W - R - L) * k / tm; d.text((xx - 8, Tp + ph + 3), f"{k}", fill="black", font=F(10)); d.line([xx, Tp, xx, Tp + ph], fill=(238, 238, 238))
    d.text((W // 2 - 30, H + 16), "time (ms)", fill="black", font=F(10))
    for i, (name, ys, ts, col, wd, dots) in enumerate(series):
        pts = [(L + (W - R - L) * x / tm, Tp + ph - ph * min(max(y, 0), 100) / 100) for x, y in zip(ts, ys)]
        d.line(pts, fill=col, width=wd)
        if dots:
            for p in pts: d.ellipse([p[0] - 2, p[1] - 2, p[0] + 2, p[1] + 2], fill=col)
        d.text((L + 8 + i * 170, Tp + 3), name, fill=col, font=F(11))
    t.save(file, quality=92)
def series(r, dots=False):
    ts = [float(x["t"]) for x in r]; g = lambda k: [float(x[k]) for x in r]
    return [("Blink (T2)", g("blink"), ts, (0, 0, 0), 2, dots), ("Eye_Wide request", g("req"), ts, (150, 150, 150), 2, dots), ("Eye_Wide smoothed", g("smooth"), ts, (30, 120, 200), 2, dots), ("Eye_Wide final (G2c)", g("final"), ts, (200, 30, 120), 2, dots)]
for sn, tm in (("fix85", 450), ("rise35", 450), ("drop130", 450), ("cancel50", 450), ("double", 650), ("restart150", 450)):
    plot(B + f"log_{sn}_60fps.png", series(rows(f"{sn}_60"), True), f"{sn} @ 60 fps: Blink, request, smoothed and final Eye_Wide (one dot per frame)", tmax=tm)
# fps comparison for the steady 85 case
W = 980; im = Image.new("RGB", (W, 4 * 360), "white")
for k, fps in enumerate(("20", "30", "120", "jitter")):
    plot(B + "tmp.png", series(rows(f"fix85_{fps}"), True), f"fix85 @ {fps if fps == 'jitter' else fps + ' fps'}", tmax=450); im.paste(Image.open(B + "tmp.png"), (0, k * 360))
im.save(B + "fps_compare_fix85.jpg", quality=90); os.remove(B + "tmp.png")
# videos
tmp = "Library/E12G2/frames"; shutil.rmtree(tmp, ignore_errors=True); os.makedirs(tmp)
def comp(sn, n, r):
    cv = Image.new("RGB", (2 * 400, 400 + 40), "white"); d = ImageDraw.Draw(cv)
    for c, k in enumerate(("G0", "G2c")): cv.paste(Image.open(f"{S}d_{sn}_{k}_{n:02d}_rF.png").convert("RGB").resize((400, 400)), (c * 400, 40))
    d.text((6, 4), f"G0 (smoothed Eye_Wide direct)", fill=(200, 30, 30), font=F(13)); d.text((406, 4), "G2c (coordinated)", fill=(140, 30, 160), font=F(13))
    d.text((6, 22), f"t {float(r['t']):.0f} ms  Blink {float(r['blink']):.0f}  request {float(r['req']):.0f}  smoothed {float(r['smooth']):.1f}  final {float(r['final']):.1f}", fill="black", font=F(12)); return cv
for sn in ("rise35", "cancel50", "double"):
    rs = [r for r in rows(f"{sn}_60") if float(r["t"]) <= {"rise35": 400, "cancel50": 400, "double": 560}[sn]]; imgs = [comp(sn, n, r) for n, r in enumerate(rs)]
    for name, rep, lead in ((f"{sn}_normal_60fps", 1, 10), (f"{sn}_slow10x_60fps", 10, 20)):
        seq = [0] * lead + [i for i in range(len(imgs)) for _ in range(rep)] + [len(imgs) - 1] * lead
        for k, i in enumerate(seq): imgs[i].save(f"{tmp}/{name}_{k:04d}.png")
        subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-framerate", "60", "-i", f"{tmp}/{name}_%04d.png", "-c:v", "libx264", "-pix_fmt", "yuv420p", B + name + ".mp4"], check=True)
# diff board for the 58 pairs question
rowsd = [("B80", "rF"), ("B85", "rF"), ("B88", "rF"), ("B85", "rCO"), ("B85", "rL45")]
from PIL import ImageChops
W2 = 300; bd = Image.new("RGB", (4 * W2, len(rowsd) * W2 + 40), "white")
for r_, (b, v) in enumerate(rowsd):
    a = Image.open(f"{S}v_blink_{b}_{v}.png").convert("RGB"); c = Image.open(f"{S}v_G2c_{b}_{v}.png").convert("RGB"); g = Image.open(f"{S}v_G0_{b}_{v}.png").convert("RGB"); df = ImageChops.difference(a, c).point(lambda x: min(255, x * 6))
    for k, (t, img) in enumerate((("pure Blink", a), ("G2c", c), ("G0", g), ("diff G2c-Blink x6", df))):
        x = img.resize((W2, W2)); d = ImageDraw.Draw(x); d.rectangle([0, 0, 175, 13], fill=(0, 0, 0)); d.text((3, 1), f"{t} {b} {v}", fill=(255, 255, 0), font=F(11)); bd.paste(x, (k * W2, r_ * W2))
d = ImageDraw.Draw(bd); d.text((6, len(rowsd) * W2 + 4), "Eye_Wide request 85. Real materials, left eye (F2), hair off. In the difference column the only changes are at the lash/lid margin; none on the skin (see skin_diff.txt).", fill="black", font=F(11))
bd.save(B + "pairs_real_render_diff.jpg", quality=92)
print("ok")
