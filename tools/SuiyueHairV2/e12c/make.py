"""E1.2-C: apply the time curves to the per-weight renders (Library/E12C/shots), write videos, GIFs, curve plots, tables. Run from the project root
after measure.py. T0 is SuiyueFaceController.LateUpdate with the prefab value blinkDuration = 0.14; it samples at t = n * dt (n >= 1)."""
import csv, shutil, subprocess
import numpy as np
from PIL import Image, ImageDraw, ImageFont
S = "Library/E12C/shots/"; OUT = "tools/SuiyueHairV2/e12c/"; B = OUT + "boards/"; TMP = "Library/E12C/frames/"
NAMES = ["T0", "T1", "T2", "T3"]
PARAM = {"T1": (50, 10, 100), "T2": (70, 15, 135), "T3": (90, 20, 150)}      # close, hold, open (ms)
clip = lambda x: min(max(x, 0.0), 1.0)
smooth = lambda x: (lambda t: t * t * (3 - 2 * t))(clip(x))                  # Mathf.SmoothStep
smoother = lambda x: (lambda t: t ** 3 * (t * (6 * t - 15) + 10))(clip(x))   # zero velocity and acceleration at both ends
def weight(n, t):
    """Blink weight at t ms after the blink starts."""
    if n == "T0":
        d = 140.0; h = d * 0.45
        if t <= 0 or t > d: return 0.0
        return 100 * smooth(t / h) if t <= h else 100 * (1 - smooth((t - h) / (d - h)))
    c, hold, o = PARAM[n]
    if t <= 0 or t >= c + hold + o: return 0.0
    if t <= c: return 100 * smoother(t / c)
    if t <= c + hold: return 100.0
    return 100 * (1 - smoother(((t - c - hold) / o) ** 0.7))                 # opening: quicker start, long soft landing
rows = list(csv.DictReader(open(OUT + "aperture.csv")))
W = np.array([float(r["blink_weight"]) for r in rows]); H = np.array([float(r["centre_height_mm"]) for r in rows]); E = np.array([float(r["lash_lower_edge_drop_mm"]) for r in rows])
height = lambda w: float(np.interp(w, W, H))
font = lambda s: ImageFont.truetype("C:/Windows/Fonts/arial.ttf", s)

# ---------- tables ----------
lines = []
def p(s): lines.append(s); print(s)
p("nominal timing and what is visible (0.1 ms resolution)")
ts = np.arange(0, 300, 0.1)
for n in NAMES:
    w = np.array([weight(n, t) for t in ts]); h = np.array([height(x) for x in w]) / H[0]
    peak = ts[np.argmax(w >= 99.999)]
    shut = ts[h <= 0.005]; closing = ts[(h <= 0.9) & (ts <= peak)][0]; closed10 = ts[(h <= 0.1) & (ts <= peak)][0]
    reopen10 = ts[(h >= 0.1) & (ts > peak)][0]; reopen90 = ts[(h >= 0.9) & (ts > peak)][0]
    total = 140 if n == "T0" else sum(PARAM[n])
    p(f"{n}: total {total} ms | eye hidden (opening 0 mm) {shut[0]:.0f}-{shut[-1]:.0f} ms = {shut[-1]-shut[0]:.0f} ms | closing 10->90% {closed10-closing:.0f} ms | reopening 10->90% {reopen90-reopen10:.0f} ms | max lid speed close {np.max(np.diff(w)[ts[:-1] < peak])*10:.1f}, open {-np.min(np.diff(w))*10:.1f} weight/ms")
p("")
p("T0 as the real controller samples it (constant frame time): weight on each frame")
for fps in (30, 60, 120, 144):
    seq = [weight("T0", i * 1000 / fps) for i in range(1, int(0.14 * fps) + 2)]
    p(f"  {fps:3d} fps: " + " ".join(f"{x:.0f}" for x in seq) + f"   (max {max(seq):.2f}, frames with eye fully hidden (w>=90.5): {sum(x >= 90.5 for x in seq)})")
p("")
p("frames at 60 fps with the eye fully hidden, per candidate: " + ", ".join(f"{n} {sum(weight(n, i * 1000 / 60) >= 90.5 for i in range(1, 30))}" for n in NAMES))
open(OUT + "timing.txt", "w").write("\n".join(lines) + "\n")

# ---------- curve plots ----------
COL = {"T0": (40, 40, 40), "T1": (214, 63, 63), "T2": (40, 110, 200), "T3": (30, 150, 80)}
def plot(file, fn, ymax, ystep, ylabel, title):
    k = 2; WID, HEI = 1200 * k, 560 * k; im = Image.new("RGB", (WID, HEI), (255, 255, 255)); d = ImageDraw.Draw(im)
    x0, x1, y0, y1 = 80 * k, 1170 * k, 500 * k, 60 * k
    X = lambda t: x0 + (x1 - x0) * t / 280; Y = lambda v: y0 + (y1 - y0) * v / ymax
    for t in range(0, 281, 20): d.line([(X(t), y0), (X(t), y1)], fill=(228, 228, 228), width=k); d.text((X(t), y0 + 8 * k), str(t), font=font(15 * k), fill=(0, 0, 0), anchor="mt")
    for v in np.arange(0, ymax + 1e-6, ystep): d.line([(x0, Y(v)), (x1, Y(v))], fill=(228, 228, 228), width=k); d.text((x0 - 8 * k, Y(v)), f"{v:g}", font=font(15 * k), fill=(0, 0, 0), anchor="rm")
    d.text((x0, 18 * k), title, font=font(20 * k), fill=(0, 0, 0)); d.text(((x0 + x1) // 2, 530 * k), "time after blink start (ms)   dots = 60 fps frames", font=font(15 * k), fill=(0, 0, 0), anchor="mt")
    d.text((8 * k, 40 * k), ylabel, font=font(14 * k), fill=(0, 0, 0))
    for j, n in enumerate(NAMES):
        d.line([(X(t), Y(fn(weight(n, t)))) for t in np.arange(0, 280.01, 0.5)], fill=COL[n], width=3 * k, joint="curve")
        for i in range(1, 17):
            t = i * 1000 / 60; x, y = X(t), Y(fn(weight(n, t))); d.ellipse([x - 4 * k, y - 4 * k, x + 4 * k, y + 4 * k], fill=COL[n])
        d.rectangle([x1 - 190 * k + j * 48 * k, 24 * k, x1 - 176 * k + j * 48 * k, 36 * k], fill=COL[n]); d.text((x1 - 173 * k + j * 48 * k, 22 * k), n, font=font(15 * k), fill=(0, 0, 0))
    im.resize((WID // k, HEI // k), Image.LANCZOS).save(B + file)
plot("curve_weight.png", lambda w: w, 100, 20, "Blink weight", "Time - Blink weight")
plot("curve_aperture.png", height, 28, 4, "eye opening (mm)", "Time - eye opening height at the centre of the left eye (measured)")
plot("curve_lash_edge.png", lambda w: float(np.interp(w, W, E)), 20, 4, "lash drop (mm)", "Time - drop of the lash lower edge (keeps moving after the opening is gone)")

# ---------- videos / GIFs ----------
cache = {}
def img(view, w, size):
    key = (view, int(round(w * 2)), size)
    if key not in cache: cache[key] = Image.open(f"{S}{view}_{key[1]:03d}.png").convert("RGB").resize(size, Image.LANCZOS)
    return cache[key]
def frame(layout, t):
    kind, size = layout
    cols, rowsv = {"eye": (4, ["eyeF", "eyeL45"]), "talk": (2, ["talk"]), "face": (4, ["face"])}[kind]
    gridrows = 2 if kind == "talk" else len(rowsv)
    f = Image.new("RGB", (cols * size[0], gridrows * size[1])); d = ImageDraw.Draw(f)
    for j, n in enumerate(NAMES):
        for r, view in enumerate(rowsv):
            x, y = ((j % 2) * size[0], (j // 2) * size[1]) if kind == "talk" else (j * size[0], r * size[1])
            f.paste(img(view, weight(n, t), size), (x, y))
            if r == 0:
                d.rectangle([x, y, x + 150, y + 24], fill=(0, 0, 0)); d.text((x + 6, y + 3), f"{n}  {140 if n == 'T0' else sum(PARAM[n])} ms", font=font(17), fill=(255, 255, 0))
    return f
LAYOUT = {"eye": ("eye", (360, 360)), "talk": ("talk", (640, 360)), "face": ("face", (360, 360))}
def mp4(name, layout, times, fps):
    d = TMP + name + "/"; shutil.os.makedirs(d, exist_ok=True)
    for i, t in enumerate(times): frame(layout, t).save(f"{d}{i:05d}.png")
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-framerate", str(fps), "-i", d + "%05d.png", "-frames:v", str(len(times)), "-c:v", "libx264", "-pix_fmt", "yuv420p", "-crf", "16", B + name + ".mp4"], check=True)
def gif(name, layout, times, ms, hold):
    fr = [frame(layout, t) for t in times]; dur = [ms] * len(fr); dur[0] = hold
    fr[0].save(B + name + ".gif", save_all=True, append_images=fr[1:], duration=dur, loop=0, optimize=True)
# normal speed, 60 fps: exactly what a 60 fps game shows (frame n at n/60 s); three blinks with one second of open eyes between them
period = 78
normal60 = [((i % period) - 60) * 1000 / 60 if (i % period) >= 60 else -1.0 for i in range(period * 3)]
slow = [t for t in np.arange(0, 290.01, 2.0)]                                  # 2 ms of blink per 20 ms of playback = 10x slower
for k, lay in LAYOUT.items():
    mp4(f"{k}_normal_60fps", lay, normal60, 60)
    mp4(f"{k}_slow10x", lay, [-1.0] * 25 + slow, 50)
for k in ("eye", "talk"):
    gif(f"{k}_normal_50fps", LAYOUT[k], [i * 20.0 for i in range(15)], 20, 900)
    gif(f"{k}_slow10x", ("eye", (240, 240)) if k == "eye" else ("talk", (480, 270)), slow, 20, 600)
d = Image.open(B + "eye_normal_50fps.gif"); durs = []
for i in range(d.n_frames): d.seek(i); durs.append(d.info["duration"])
print("gif check eye_normal: frames", d.n_frames, "delays", sorted(set(durs)))
