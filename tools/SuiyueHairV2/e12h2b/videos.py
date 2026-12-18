"""H2-B2 dynamic evidence from frames captured INSIDE Play Mode (G3 runner, Time.captureFramerate = 60): four candidates in rows,
views front / outer 45 / inner 45. Normal speed (60 fps, played 3 times) and 6x slow, plus a chronological stage board."""
import csv, os, subprocess
from PIL import Image, ImageDraw, ImageFont
F = lambda s: ImageFont.truetype("C:/Windows/Fonts/arial.ttf", s)
REC, LOG, B, TMP = "Library/E12H2B/rec/", "Library/E12H2B/logs/", "tools/SuiyueHairV2/e12h2b/boards/", "Library/E12H2B/frames"
VIEWS = (("F", "front"), ("L45", "outer 45"), ("R45", "inner 45"), ("R60", "inner 60"))
VARS = (("F2", "F2"), ("B1", "H2-B1"), ("B20", "B2-0"), ("B24", "B2-4"))
rows = lambda n: [{k: float(v) for k, v in r.items()} for r in csv.DictReader(open(f"{LOG}{n}.csv"))]
os.makedirs(TMP, exist_ok=True); os.makedirs(B, exist_ok=True)

def frame(scn, f, W=270):
    cv = Image.new("RGB", (len(VIEWS) * W, 4 * W + 26), "white"); d = ImageDraw.Draw(cv); R = rows(f"B24_{scn}_60"); r = R[min(f, len(R) - 1)]
    d.text((6, 6), f"{scn}  game {r['game_ms']:.0f} ms  Blink {r['blink']:.0f}  Eye_Wide {r['final_wide']:.0f}  (Play Mode, T2 + G2c)", fill="black", font=F(13))
    for i, (v, name) in enumerate(VARS):
        for j, (vk, lab) in enumerate(VIEWS):
            cv.paste(Image.open(f"{REC}{v}_{scn}_60/{vk}_{min(f, len(R) - 1):03d}.png").convert("RGB").resize((W, W)), (j * W, 26 + i * W))
            d.text((j * W + 6, 30 + i * W), f"{name}  {lab}", fill=(160, 20, 110), font=F(13))
    return cv

def encode(name, frames, scn):
    for k, img in enumerate(frames): img.save(f"{TMP}/{name}_{k:04d}.png")
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-framerate", "60", "-i", f"{TMP}/{name}_%04d.png", "-frames:v", str(len(frames)), "-c:v", "libx264", "-pix_fmt", "yuv420p", f"{B}{name}.mp4"], check=True)

for scn in ("fix0", "fix85", "cancel50", "double"):
    logs = [rows(f"{v}_{scn}_60") for v, _ in VARS]; b = logs[-1]; n = len(b)
    same = all(len(a) == n and all(abs(x["blink"] - y["blink"]) < 0.01 and abs(x["final_wide"] - y["final_wide"]) < 0.01 for x, y in zip(a, b)) for a in logs)
    print(scn, "frames", n, "identical weights across the four:", same, "peak blink", max(r["blink"] for r in b))
    imgs = [frame(scn, f) for f in range(n)]
    encode(f"play_{scn}_1x", ([imgs[0]] * 30 + imgs + [imgs[-1]] * 30) * 3, scn)                       # normal speed
    encode(f"play_{scn}_slow6x", [im for f in [0] * 8 + list(range(n)) + [n - 1] * 8 for im in [imgs[f]] * 6], scn)
    peak = next(i for i in range(n) if b[i]["blink"] >= 99); last = max(i for i in range(n) if b[i]["blink"] >= 99)
    after = lambda lim: next((i for i in range(last, n) if b[i]["blink"] <= lim), n - 1)
    pick = sorted({0, max(0, peak - 2), max(0, peak - 1), peak, after(75), after(50), after(20), n - 1})
    W = 180; cv = Image.new("RGB", (len(pick) * W, 4 * len(VIEWS) * W + 20), "white"); d = ImageDraw.Draw(cv)
    for c, f in enumerate(pick):
        d.text((c * W + 4, 4), f"{b[f]['game_ms']:.0f} ms B{b[f]['blink']:.0f} W{b[f]['final_wide']:.0f}", fill="black", font=F(12))
        for j, (vk, _) in enumerate(VIEWS):
            for i, (v, _) in enumerate(VARS): cv.paste(Image.open(f"{REC}{v}_{scn}_60/{vk}_{f:03d}.png").convert("RGB").resize((W, W)), (c * W, 20 + (4 * j + i) * W))
    for j, (_, lab) in enumerate(VIEWS):
        for i, (_, name) in enumerate(VARS): d.text((4, 24 + (4 * j + i) * W), f"{name} {lab}", fill=(160, 20, 110), font=F(12))
    cv.save(f"{B}play_{scn}_stages.jpg", quality=88)
