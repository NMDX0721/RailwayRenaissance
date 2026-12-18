"""E1.2-D videos (T2 timing), curve plots and boards from Library/E12D/shots (+ measure.json). Videos are composed from per-weight Unity renders,
they are NOT a Play-mode capture. Run from the project root."""
import json, os, subprocess
import numpy as np
from PIL import Image, ImageDraw, ImageFont
S = "Library/E12D/shots/"; OUT = "tools/SuiyueHairV2/e12d/"; B = OUT + "boards/"; TMP = "Library/E12D/frames/"
V = ["D0", "D1", "D2", "L7"]
LABEL = {"D0": "D0 current (lower 40%)", "D1": "D1 lower +4%", "D2": "D2 lower +7%", "L7": "L7 ref: lower 7%"}
clip = lambda x: min(max(x, 0.0), 1.0)
smoother = lambda x: (lambda t: t ** 3 * (t * (6 * t - 15) + 10))(clip(x))
def T2(t):
    if t <= 0 or t >= 220: return 0.0
    if t <= 70: return 100 * smoother(t / 70)
    if t <= 85: return 100.0
    return 100 * (1 - smoother(((t - 85) / 135) ** 0.7))
font = lambda s: ImageFont.truetype("C:/Windows/Fonts/arial.ttf", s)
cache = {}
def img(name, size):
    if (name, size) not in cache: cache[(name, size)] = Image.open(S + name + ".png").convert("RGB").resize(size, Image.LANCZOS)
    return cache[(name, size)]
def tag(d, x, y, text, s=16):
    f = font(s); d.rectangle([x, y, x + d.textlength(text, font=f) + 10, y + s + 7], fill=(0, 0, 0)); d.text((x + 5, y + 2), text, font=f, fill=(255, 255, 0))
def frame(kind, t):
    w = int(round(T2(t)))
    if kind == "eye":
        size = (360, 360); f = Image.new("RGB", (4 * 360, 3 * 360)); d = ImageDraw.Draw(f)
        for j, v in enumerate(V):
            for r, view in enumerate(("eyeF", "eyeL45", "eyeSide")): f.paste(img(f"{v}_{view}_{w:03d}", size), (j * 360, r * 360))
            tag(d, j * 360, 0, LABEL[v])
    else:
        size = (640, 360); f = Image.new("RGB", (1280, 720)); d = ImageDraw.Draw(f)
        for j, v in enumerate(V):
            x, y = (j % 2) * 640, (j // 2) * 360; f.paste(img(f"{v}_talk_{w:03d}", size), (x, y)); tag(d, x, y, LABEL[v])
    return f
def mp4(name, kind, times, fps):
    d = TMP + name + "/"; os.makedirs(d, exist_ok=True)
    for i, t in enumerate(times): frame(kind, t).save(f"{d}{i:05d}.png")
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-framerate", str(fps), "-i", d + "%05d.png", "-frames:v", str(len(times)), "-c:v", "libx264", "-pix_fmt", "yuv420p", "-crf", "17", B + name + ".mp4"], check=True)
period = 78                                                                  # 1 s open, then one 220 ms blink, three times
normal60 = [((i % period) - 60) * 1000 / 60 if (i % period) >= 60 else -1.0 for i in range(period * 3)]
slow = [-1.0] * 25 + [float(t) for t in np.arange(0, 240.01, 2.0)]          # 2 ms of blink per 20 ms of playback = 10x slower
for kind in ("eye", "talk"):
    mp4(f"{kind}_T2_normal_60fps", kind, normal60, 60); mp4(f"{kind}_T2_slow10x", kind, slow, 50)

# ---------- boards: the five main stages ----------
def board(name, cell, rows, cols, label):
    f = Image.new("RGB", (len(cols) * cell, len(rows) * cell)); d = ImageDraw.Draw(f)
    for i, r in enumerate(rows):
        for j, c in enumerate(cols): f.paste(img(label(r, c), (cell, cell)), (j * cell, i * cell)); tag(d, j * cell, i * cell, f"{r} {c}" if not isinstance(c, int) else f"{r} {c}%", 14)
    f.save(B + name, quality=90)
STAGES = [0, 50, 75, 90, 100]
for view, nm in (("chkF", "front_nohair"), ("hairF", "front_hair"), ("chkL45", "outer45"), ("chkR45", "inner45"), ("chkSide", "side"), ("face", "face")):
    board(f"stages_{nm}.jpg", 400, V, STAGES, lambda r, c: f"{r}_{view}_{c}")
board("stages_25_85_95_front.jpg", 400, V, [25, 85, 95], lambda r, c: f"{r}_chkF_{c}")
board("corners_100.jpg", 400, V, ["chkCI", "chkCO"], lambda r, c: f"{r}_{c}_100")
for key in ("Eye_Smile", "Eye_Wide", "Mouth_A"):
    board(f"combo_{key}.jpg", 340, V, [0, 50, 100], lambda r, c: f"{r}_combo_{key}_{c}")
    board(f"comboface_{key}.jpg", 340, V, [0, 50, 100], lambda r, c: f"{r}_comboface_{key}_{c}")

# ---------- curves over T2 ----------
M = json.load(open(OUT + "measure.json"))
COL = {"D0": (40, 40, 40), "D1": (40, 110, 200), "D2": (214, 63, 63), "L7": (30, 150, 80)}
def plot(file, title, ylabel, series, ymin, ymax, ystep):
    k = 2; im = Image.new("RGB", (1200 * k, 560 * k), (255, 255, 255)); d = ImageDraw.Draw(im)
    x0, x1, y0, y1 = 80 * k, 1170 * k, 500 * k, 60 * k
    X = lambda t: x0 + (x1 - x0) * t / 240; Y = lambda v: y0 + (y1 - y0) * (v - ymin) / (ymax - ymin)
    for t in range(0, 241, 20): d.line([(X(t), y0), (X(t), y1)], fill=(228, 228, 228), width=k); d.text((X(t), y0 + 8 * k), str(t), font=font(15 * k), fill=(0, 0, 0), anchor="mt")
    for v in np.arange(ymin, ymax + 1e-6, ystep): d.line([(x0, Y(v)), (x1, Y(v))], fill=(228, 228, 228), width=k); d.text((x0 - 8 * k, Y(v)), f"{v:g}", font=font(15 * k), fill=(0, 0, 0), anchor="rm")
    d.text((x0, 18 * k), title, font=font(19 * k), fill=(0, 0, 0)); d.text(((x0 + x1) // 2, 530 * k), "time after blink start (ms), T2 timing", font=font(15 * k), fill=(0, 0, 0), anchor="mt"); d.text((8 * k, 40 * k), ylabel, font=font(14 * k), fill=(0, 0, 0))
    for j, v in enumerate(V):
        for fn, dash in series(v):
            pts = [(X(t), Y(fn(T2(t)))) for t in np.arange(0, 240.01, 1.0)]
            if dash:
                for i in range(0, len(pts) - 1, 8): d.line(pts[i:i + 5], fill=COL[v], width=3 * k)
            else: d.line(pts, fill=COL[v], width=3 * k, joint="curve")
        d.rectangle([x1 - 200 * k + j * 50 * k, 24 * k, x1 - 186 * k + j * 50 * k, 36 * k], fill=COL[v]); d.text((x1 - 183 * k + j * 50 * k, 22 * k), v, font=font(15 * k), fill=(0, 0, 0))
    im.resize((1200, 560), Image.LANCZOS).save(B + file)
def tr(v, point, comp):
    ws = M[v]["weights"]; ys = [p[comp] for p in M[v]["tracks"][point]]
    return lambda w: float(np.interp(w, ws, ys))
plot("curve_lids.png", "Lid margin vertex at the eye centre: solid = upper, dashed = lower", "vertical move (mm)", lambda v: [(tr(v, "upper_margin_centre", 1), False), (tr(v, "lower_margin_centre", 1), True)], -30, 14, 4)
plot("curve_corners.png", "Eye corners: solid = inner, dashed = outer", "vertical move (mm)", lambda v: [(tr(v, "inner_corner", 1), False), (tr(v, "outer_corner", 1), True)], -10, 2, 2)
plot("curve_cheek.png", "Skin 28 mm below the eye centre (cheek)", "vertical move (mm)", lambda v: [(tr(v, "cheek_28mm_below", 1), False)], 0, 12, 2)
plot("curve_opening.png", "Eye opening height at the centre (from the renders)", "mm", lambda v: [(lambda w, h=M[v]["aperture"]["centre"]["height"]: float(np.interp(w, range(101), h)), False)], 0, 28, 4)
plot("curve_closing_edge.png", "Eyeball lower boundary rise (solid, until covered) and lash lower edge drop (dashed)", "mm", lambda v: [(lambda w, a=M[v]["aperture"]["centre"]["lower_rise"]: float(np.interp(w, [i for i in range(101) if a[i] is not None], [x for x in a if x is not None])), False), (lambda w, a=M[v]["aperture"]["centre"]["upper_drop"]: float(np.interp(w, range(101), a)), True)], 0, 28, 4)
print("done")
