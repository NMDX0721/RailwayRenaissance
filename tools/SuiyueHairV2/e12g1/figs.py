"""G1 figures and videos from Library/E12G1 renders and the offline JSON data. Videos are per-weight Unity renders sequenced by the T2 blink curve at 60 fps (NOT a play-mode recording)."""
import json, subprocess, shutil, os
from PIL import Image, ImageDraw, ImageFont
F = lambda s: ImageFont.truetype("C:/Windows/Fonts/arial.ttf", s)
S = "Library/E12G1/shots/"; B = "tools/SuiyueHairV2/e12g1/boards/"; os.makedirs(B, exist_ok=True)
G0 = json.load(open("tools/SuiyueHairV2/e12g1/matrix_G0.json"))["G0"]; CD = json.load(open("tools/SuiyueHairV2/e12g1/matrix_cand.json")); DY = json.load(open("tools/SuiyueHairV2/e12g1/dyn.json"))
BS = [0, 25, 50, 75, 85, 90, 95, 100]; WS = [0, 25, 50, 75, 85, 100]
# ---- 1. matrix board: three heat tables over Blink (rows) x Eye_Wide (cols)
def heat(v, lo, hi): t = min(max((v - lo) / (hi - lo + 1e-9), 0), 1); return (int(255), int(255 - 150 * t), int(255 - 200 * t))
def table(d, key, title, lo, hi, fmt, x0, im, W=70, H=24):
    dr = ImageDraw.Draw(im); dr.text((x0, 6), title, fill="black", font=F(12))
    for j, e in enumerate(WS): dr.text((x0 + 60 + j * W + 18, 26), f"W{e}", fill="black", font=F(11))
    for i, b in enumerate(BS):
        dr.text((x0, 46 + i * H + 4), f"B{b}", fill="black", font=F(11))
        for j, e in enumerate(WS):
            v = d[f"{b}|{e}"][key]; dr.rectangle([x0 + 50 + j * W, 44 + i * H, x0 + 50 + (j + 1) * W - 2, 44 + (i + 1) * H - 2], fill=heat(v, lo, hi)); dr.text((x0 + 56 + j * W, 48 + i * H), fmt.format(v), fill="black", font=F(11))
im = Image.new("RGB", (3 * 500, 300 + 100), "white")
table(G0, "eye_front", "G0 eyeball area, front view (mm2)", 0, 60, "{:.1f}", 0, im); table(G0, "eye_outer45", "G0 eyeball area, outer 45 (mm2)", 0, 60, "{:.1f}", 500, im); table(G0, "lash_bend", "G0 lash-ribbon bend (max 2nd difference of centreline, mm)", 0.2, 0.7, "{:.2f}", 1000, im)
dr = ImageDraw.Draw(im); dr.text((6, 250), "48 real Unity-skinned F2 states (Blink x Eye_Wide, direct sum). Compare each Blink row against its W0 column: at B95-B100 the front/outer-45 eyeball area rises from ~0 with Eye_Wide (6 / 7 mm2 at B100 W100) and the lash ribbon bends (0.23 -> 0.69 mm). Larger areas at B<=90 are normal half-closed eye, not defects.", fill="black", font=F(11))
dr.text((6, 268), "Eye_Wide alone (B0) already adds visible lid-layer crossings (13-27 at W50-W100). Intersection counts and the other views are in matrix_G0.json.", fill="black", font=F(11))
im.save(B + "matrix_G0.jpg", quality=92)
# ---- 2. failure and repair board (real Unity renders)
C = ["G0", "G1", "G2a", "G2b", "G2c"]; rows = [("B85", "c_{}_B85_rF"), ("B95", "c_{}_B95_rF"), ("B100", "c_{}_B100_rF"), ("B95 L45", "c_{}_B95_rL45"), ("B100 outer corner", "c_{}_B100_rCO")]
W = 240; sheet = Image.new("RGB", (len(C) * W, len(rows) * W + 60), "white")
for r, (t, pat) in enumerate(rows):
    for c, k in enumerate(C):
        a = Image.open(S + pat.format(k) + ".png").convert("RGB").resize((W, W)); d = ImageDraw.Draw(a); d.rectangle([0, 0, 150, 14], fill=(0, 0, 0)); d.text((3, 1), f"{k}  {t}", fill=(255, 255, 0), font=F(11)); sheet.paste(a, (c * W, r * W))
d = ImageDraw.Draw(sheet); y = len(rows) * W
d.text((6, y + 4), "Eye_Wide request 85 (Surprised), Blink as labelled, left eye (F2), Unity real materials, hair off. G0 direct sum; G1 e(1-b); G2a e(1-smoothstep(0.30,0.95,b)); G2b smoothstep(0.55,1.0); G2c smoothstep(0.45,0.92).", fill="black", font=F(11))
d.text((6, y + 22), "G0 at B95/B100: wavy closing line and a pale sclera sliver under it. G1/G2 variants restore the clean closing line of pure Blink. Effective Eye_Wide at B85/B95/B100 (of 85): G1 12.8/4.3/0; G2a 5.4/0/0; G2b 22/2.9/0; G2c 5.1/0/0.", fill="black", font=F(11))
sheet.save(B + "failure_vs_fix.jpg", quality=92)
# ---- 3. time curves
def plot(file, series, title, ylab, W=900, H=300, ymax=None, notes=None):
    t = Image.new("RGB", (W, H + 40), "white"); d = ImageDraw.Draw(t); L, R_, T_, Bm = 55, 20, 28, 30; allv = [v for s in series for v in s[1]]; ym = ymax or max(allv) * 1.1 or 1; tm = max(series[0][2])
    d.text((6, 4), title, fill="black", font=F(12)); d.rectangle([L, T_, W - R_, H - Bm + 10], outline=(150, 150, 150))
    for g in range(0, 5): yy = T_ + (H - Bm + 10 - T_) * g / 4; d.text((4, yy - 6), f"{ym * (1 - g / 4):.0f}", fill="black", font=F(10))
    for k in range(0, int(tm) + 1, 50): xx = L + (W - R_ - L) * k / tm; d.text((xx - 8, H - Bm + 14), f"{k}", fill="black", font=F(10)); d.line([xx, T_, xx, H - Bm + 10], fill=(235, 235, 235))
    d.text((W // 2 - 40, H + 22), "time (ms)", fill="black", font=F(10)); d.text((4, 16), ylab, fill=(90, 90, 90), font=F(10))
    for i, (name, ys, ts, col, wd) in enumerate(series):
        pts = [(L + (W - R_ - L) * x / tm, H - Bm + 10 - (H - Bm + 10 - T_) * min(y, ym) / ym) for x, y in zip(ts, ys)]; d.line(pts, fill=col, width=wd); d.text((L + 8 + i * 125, T_ + 4), name, fill=col, font=F(11))
    t.save(file, quality=92)
COL = {"G0": (200, 30, 30), "G1": (30, 120, 200), "G2a": (30, 160, 60), "G2b": (170, 100, 0), "G2c": (140, 30, 160)}
for scn in DY:
    rows_ = DY[scn]["rows"]; ts = [r["t"] for r in rows_]
    ser = [("Blink", [r["blink"] for r in rows_], ts, (0, 0, 0), 2), ("Eye_Wide request", [r["wide_req"] for r in rows_], ts, (120, 120, 120), 2)] + [(k + " effective", [r[k]["e_eff"] for r in rows_], ts, COL[k], 2) for k in ("G1", "G2a", "G2c")]
    plot(B + f"curve_{scn}_weights.png", ser, f"{scn}: {DY[scn]['desc']}  - Blink (T2), requested and effective Eye_Wide", "weight (0-100)", ymax=100)
    ser2 = [("blink only", [r["blink_only"]["height"] for r in rows_], ts, (0, 0, 0), 2)] + [(k, [r[k]["height"] for r in rows_], ts, COL[k], 2) for k in ("G0", "G1", "G2a", "G2c")]
    plot(B + f"curve_{scn}_aperture.png", ser2, f"{scn}: actual eye opening (tallest eyeball column, front view, mm)", "mm", ymax=32)
# ---- 4. videos (per-weight Unity renders sequenced by T2; eye close-up + conversation distance), 60 fps normal and 10x slow
tmp = "Library/E12G1/frames"; shutil.rmtree(tmp, ignore_errors=True); os.makedirs(tmp)
def frame_img(n):
    cv = Image.new("RGB", (5 * 300, 300 + 120 + 24), "white"); d = ImageDraw.Draw(cv)
    for c, k in enumerate(C):
        a = Image.open(S + f"f_{k}_{n:02d}_rF.png").convert("RGB").resize((300, 300)); cv.paste(a, (c * 300, 24))
        tk = Image.open(S + f"f_{k}_{n:02d}_rTalk.png").convert("RGB").crop((180, 165, 420, 255)).resize((300, 112)); cv.paste(tk, (c * 300, 330))
        d.text((c * 300 + 6, 4), f"{k}", fill=COL[k], font=F(14))
    d.text((1330, 4), f"source frame {n} (t = {n * 1000 / 60:.0f} ms)", fill="black", font=F(12)); return cv
NF = 17; imgs = [frame_img(n) for n in range(NF)]
def write(name, repeat, lead):
    seq = [0] * lead + [i for i in range(NF) for _ in range(repeat)] + [NF - 1] * lead
    for k, i in enumerate(seq): imgs[i].save(f"{tmp}/{name}_{k:04d}.png")
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-framerate", "60", "-i", f"{tmp}/{name}_%04d.png", "-vf", "pad=ceil(iw/2)*2:ceil(ih/2)*2", "-c:v", "libx264", "-pix_fmt", "yuv420p", B + f"{name}.mp4"], check=True)
write("surprised_blink_normal_60fps", 1, 12); write("surprised_blink_slow10x_60fps", 10, 30)
print("figs ok")
