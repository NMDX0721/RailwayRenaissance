"""E1.2-E1 videos (T2 timing), boards and curves from Library/E12E/shots + measure.json. Videos are composed from per-weight Unity renders (Blink weight steps of 1),
they are NOT a Play-mode capture. Run from the project root."""
import json, os, subprocess
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageChops
S = "Library/E12E/shots/"; OUT = "tools/SuiyueHairV2/e12e/"; B = OUT + "boards/"; TMP = "Library/E12E/frames/"
V = ["D0", "E1"]; LABEL = {"D0": "D0 current", "E1": "E1 cheek decoupled"}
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
        f = Image.new("RGB", (720, 1080)); d = ImageDraw.Draw(f)
        for j, v in enumerate(V):
            for r, view in enumerate(("eyeF", "cheekF", "cheekL45")): f.paste(img(f"{v}_{view}_{w:03d}", (360, 360)), (j * 360, r * 360))
            tag(d, j * 360, 0, LABEL[v] + f"  w{w}")
    else:
        f = Image.new("RGB", (1280, 360)); d = ImageDraw.Draw(f)
        for j, v in enumerate(V): f.paste(img(f"{v}_talk_{w:03d}", (640, 360)), (j * 640, 0)); tag(d, j * 640, 0, LABEL[v])
    return f
def mp4(name, kind, times, fps):
    d = TMP + name + "/"; os.makedirs(d, exist_ok=True)
    for i, t in enumerate(times): frame(kind, t).save(f"{d}{i:05d}.png")
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-framerate", str(fps), "-i", d + "%05d.png", "-frames:v", str(len(times)), "-vf", "pad=ceil(iw/2)*2:ceil(ih/2)*2", "-c:v", "libx264", "-pix_fmt", "yuv420p", "-crf", "17", B + name + ".mp4"], check=True)
period = 78
normal60 = [((i % period) - 60) * 1000 / 60 if (i % period) >= 60 else -1.0 for i in range(period * 3)]
slow = [-1.0] * 25 + [float(t) for t in np.arange(0, 240.01, 2.0)]
if __name__ == "__main__":
    for kind in ("eye", "talk"): mp4(f"{kind}_T2_normal_60fps", kind, normal60, 60); mp4(f"{kind}_T2_slow10x", kind, slow, 50)
    def board(name, cell, rows, cols, label, diff=False):
        f = Image.new("RGB", (len(cols) * cell, (len(rows) + (1 if diff else 0)) * cell)); d = ImageDraw.Draw(f)
        for i, r in enumerate(rows):
            for j, c in enumerate(cols): f.paste(img(label(r, c), (cell, cell)), (j * cell, i * cell)); tag(d, j * cell, i * cell, f"{r} {c}%", 14)
        if diff:
            for j, c in enumerate(cols):
                a = img(label(rows[0], c), (cell, cell)); b = img(label(rows[1], c), (cell, cell)); df = ImageChops.difference(a, b).convert("L").point(lambda v: min(255, v * 6))
                f.paste(Image.merge("RGB", (df, df, df)), (j * cell, len(rows) * cell)); tag(d, j * cell, len(rows) * cell, f"|D0-E1| x6  {c}%", 14)
        f.save(B + name, quality=90)
    ST = [0, 25, 50, 75, 100]
    board("stages_cheekF.jpg", 400, V, ST, lambda r, c: f"{r}_cheekF_s{c}", True)
    board("stages_cheekL45.jpg", 400, V, ST, lambda r, c: f"{r}_cheekL45_s{c}", True)
    board("stages_eyeF.jpg", 400, V, ST, lambda r, c: f"{r}_chkF_{c}", True)
    board("stages_eyeL45.jpg", 400, V, ST, lambda r, c: f"{r}_chkL45_{c}", True)
    board("stages_inner45.jpg", 400, V, ST, lambda r, c: f"{r}_chkR45_{c}", True)
    board("stages_side.jpg", 400, V, ST, lambda r, c: f"{r}_chkSide_{c}", True)
    board("stages_face.jpg", 400, V, [0, 50, 100], lambda r, c: f"{r}_face_{c}", True)
    board("stages_85_90_95_eyeF.jpg", 400, V, [85, 90, 95], lambda r, c: f"{r}_chkF_{c}", True)
    for key in ("Eye_Smile", "Eye_Wide", "Mouth_A"): board(f"combo_{key}.jpg", 340, V, [0, 50, 100], lambda r, c: f"{r}_combo_{key}_{c}", True)
    # time curves of cheek-column vertex motion under T2
    M = json.load(open(OUT + "measure.json")); tr = M["tracks_dy_mm_by_weight_5pct"]; ws = np.arange(0, 101, 5)
    def dy(v, nm, w): return float(np.interp(w, ws, tr[v][nm]))
    names = [k for k in tr["D0"] if k.startswith("column") or k.startswith("cheek") or k.startswith("lower")]
    cols = [(0, 0, 0), (200, 30, 30)]; W, H = 1200, 560; im = Image.new("RGB", (W, H), "white"); d = ImageDraw.Draw(im); L, Rr, Tp, Bt = 70, W - 30, 70, H - 60
    X = lambda t: L + t / 240 * (Rr - L); Y = lambda y: Bt - (y + 1) / 14 * (Bt - Tp)
    d.text((L, 12), "vertical motion over a T2 blink: lower-lid margin and skin at 5/10/15/20/25 mm distance below it (solid D0, dashed E1)", fill="black", font=font(15))
    for yy in range(-1, 13, 2): d.line([(L, Y(yy)), (Rr, Y(yy))], fill=(228, 228, 228)); d.text((10, Y(yy) - 7), f"{yy}", fill="black", font=font(13))
    for tt in range(0, 241, 20): d.text((X(tt) - 8, Bt + 8), f"{tt}", fill="black", font=font(13))
    d.text((Rr - 220, Bt + 30), "time after blink start (ms)", fill="black", font=font(14)); d.text((10, 30), "dy (mm)", fill="black", font=font(13))
    pal = [(0, 0, 0), (60, 110, 200), (40, 160, 90), (220, 140, 20), (170, 60, 170), (120, 120, 120), (200, 30, 30)]
    for k, nm in enumerate(names):
        for v in V:
            pts = [(X(t), Y(dy(v, nm, T2(t)))) for t in np.arange(0, 240.01, 1.0)]
            if v == "D0": d.line(pts, fill=pal[k % 7], width=3)
            else:
                for a_ in range(0, len(pts) - 1, 4): d.line([pts[a_], pts[a_ + 1]], fill=pal[k % 7], width=3)
        d.text((L + 8 + 260 * (k % 4), Tp - 12 + 16 * (k // 4)), nm.replace("_pt_28mm_below_eye_centre(~12mm below margin)", "")[:30], fill=pal[k % 7], font=font(12))
    im.save(B + "curve_time.png")
