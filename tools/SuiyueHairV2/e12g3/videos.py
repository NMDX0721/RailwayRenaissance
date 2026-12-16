"""G3 videos from frames CAPTURED INSIDE the real Play Mode run (Time.captureFramerate = recording rate: deltaTime is exactly 1/fps per frame, frames saved at the end of each LateUpdate).
Composited here only for the HUD text and the side-by-side layout. Not a screen recording of the Editor window (batch mode has none)."""
import csv, os, subprocess, shutil, sys
from PIL import Image, ImageDraw, ImageFont
F = lambda s: ImageFont.truetype("C:/Windows/Fonts/arial.ttf", s)
REC = "Library/E12G3/rec/"; LOG = "Library/E12G3/logs/"; B = "tools/SuiyueHairV2/e12g3/boards/"; os.makedirs(B, exist_ok=True)
def rows(n): return [{k: float(v) for k, v in r.items()} for r in csv.DictReader(open(f"{LOG}{n}.csv"))]
def frame(runs, f, title):
    n = len(runs); W = 360; cv = Image.new("RGB", (n * 2 * W, W + 48), "white"); d = ImageDraw.Draw(cv)
    for i, (rn, label) in enumerate(runs):
        R = rows(rn); r = R[min(f, len(R) - 1)]
        for j, v in enumerate(("F", "L45")): cv.paste(Image.open(f"{REC}{rn}/{v}_{min(f, len(R) - 1):03d}.png").convert("RGB").resize((W, W)), ((i * 2 + j) * W, 48))
        d.text((i * 2 * W + 6, 3), label, fill=(150, 30, 120), font=F(13))
        d.text((i * 2 * W + 6, 22), f"game {r['game_ms']:.0f} ms  dt {r['dt_ms']:.1f}  Blink {r['blink']:.0f}  req {r['req_wide']:.0f}  smooth {r['smoothed_wide']:.0f}  final {r['final_wide']:.0f}", fill="black", font=F(11))
    d.text((6, 36), title, fill=(90, 90, 90), font=F(10)); return cv
def make(name, runs, title, fps, slow=10):
    n = min(len(rows(r)) for r, _ in runs); tmp = "Library/E12G3/frames"; os.makedirs(tmp, exist_ok=True)
    for tag, rep in (("normal", 1), ("slow10x", slow)):
        k = 0
        for f in [0] * (fps // 3) + list(range(n)) + [n - 1] * (fps // 3):
            img = frame(runs, f, title)
            for _ in range(1 if f in (0, n - 1) and tag == "normal" else rep): img.save(f"{tmp}/{name}_{tag}_{k:04d}.png"); k += 1
        subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-framerate", str(fps), "-i", f"{tmp}/{name}_{tag}_%04d.png", "-c:v", "libx264", "-pix_fmt", "yuv420p", f"{B}{name}_{tag}.mp4"], check=True)
if __name__ == "__main__":
    for scn in ("fix85", "rise35", "cancel50", "double"):
        make(f"play_{scn}_60fps", [(f"r_{scn}_60_p00_g0", f"{scn} @60 fps captured in Play Mode (T2 + G2c)")], "frames saved inside Play Mode at Time.captureFramerate=60 (encode 60 fps; slow = each frame x10)", 60)
