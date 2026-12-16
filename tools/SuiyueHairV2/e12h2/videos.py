"""H2 dynamic evidence from frames captured INSIDE Play Mode (G3 runner, Time.captureFramerate = 60): F2 (top) vs H2-B1 (bottom),
views front / outer 45 / inner 45. Also writes a stage board (png) per scenario and checks that both variants ran with identical weights."""
import csv, os, subprocess
from PIL import Image, ImageDraw, ImageFont
F = lambda s: ImageFont.truetype("C:/Windows/Fonts/arial.ttf", s)
REC, LOG, B, TMP = "Library/E12H2/rec/", "Library/E12H2/logs/", "tools/SuiyueHairV2/e12h2/boards/", "Library/E12H2/frames"
VIEWS = (("F", "front"), ("L45", "outer 45"), ("R45", "inner 45"))
rows = lambda n: [{k: float(v) for k, v in r.items()} for r in csv.DictReader(open(f"{LOG}{n}.csv"))]
os.makedirs(TMP, exist_ok=True)

def frame(scn, f, W=360):
    cv = Image.new("RGB", (3 * W, 2 * W + 26), "white"); d = ImageDraw.Draw(cv); R = rows(f"H2_{scn}_60"); r = R[min(f, len(R) - 1)]
    d.text((6, 6), f"{scn}  game {r['game_ms']:.0f} ms   Blink {r['blink']:.0f}   Eye_Wide final {r['final_wide']:.0f}   (Play Mode frames, T2 + G2c)", fill="black", font=F(13))
    for i, v in enumerate(("F2", "H2")):
        for j, (vk, lab) in enumerate(VIEWS):
            cv.paste(Image.open(f"{REC}{v}_{scn}_60/{vk}_{min(f, len(R) - 1):03d}.png").convert("RGB").resize((W, W)), (j * W, 26 + i * W))
            d.text((j * W + 6, 30 + i * W), f"{'F2' if v == 'F2' else 'H2-B1'}  {lab}", fill=(160, 20, 110), font=F(13))
    return cv

for scn in ("fix0", "fix85", "cancel50", "double"):
    a, b = rows(f"F2_{scn}_60"), rows(f"H2_{scn}_60")
    same = len(a) == len(b) and all(abs(x["blink"] - y["blink"]) < 0.01 and abs(x["final_wide"] - y["final_wide"]) < 0.01 for x, y in zip(a, b))
    print(scn, "frames", len(a), len(b), "identical weights F2/H2:", same, "peak blink", max(r["blink"] for r in b))
    n = len(b); k = 0
    for f in [0] * 8 + list(range(n)) + [n - 1] * 8:
        img = frame(scn, f)
        for _ in range(6): img.save(f"{TMP}/{scn}_{k:04d}.png"); k += 1          # each game frame shown 6x at 60 fps = 10 fps slow motion
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-framerate", "60", "-i", f"{TMP}/{scn}_%04d.png", "-c:v", "libx264", "-pix_fmt", "yuv420p", f"{B}play_{scn}_slow6x.mp4"], check=True)
    # stage board: distinct blink values along the closing half plus one opening frame
    # chronological: request / closing frames, the closed frame, then the reopening
    peak = next(i for i in range(n) if b[i]["blink"] >= 99); last = max(i for i in range(n) if b[i]["blink"] >= 99)
    after = lambda lim: next((i for i in range(last, n) if b[i]["blink"] <= lim), n - 1)
    pick = sorted({0, max(0, peak - 2), max(0, peak - 1), peak, after(75), after(50), after(20), n - 1})
    W = 220; cv = Image.new("RGB", (len(pick) * W, 2 * 3 * W // 1 + 20), "white"); d = ImageDraw.Draw(cv)
    for c, f in enumerate(pick):
        d.text((c * W + 4, 4), f"{b[f]['game_ms']:.0f} ms B{b[f]['blink']:.0f} W{b[f]['final_wide']:.0f}", fill="black", font=F(12))
        for j, (vk, _) in enumerate(VIEWS):
            for i, v in enumerate(("F2", "H2")):
                cv.paste(Image.open(f"{REC}{v}_{scn}_60/{vk}_{f:03d}.png").convert("RGB").resize((W, W)), (c * W, 20 + (2 * j + i) * W))
    for j, (_, lab) in enumerate(VIEWS):
        for i, v in enumerate(("F2", "H2-B1")): d.text((4, 24 + (2 * j + i) * W), f"{v} {lab}", fill=(160, 20, 110), font=F(12))
    cv.save(f"{B}play_{scn}_stages.jpg", quality=90)
