"""G3: stage boards from frames captured inside Play Mode."""
import csv
from PIL import Image, ImageDraw, ImageFont
F = lambda s: ImageFont.truetype("C:/Windows/Fonts/arial.ttf", s)
def board(run, frames, out, title):
    R = [{k: float(v) for k, v in r.items()} for r in csv.DictReader(open(f"Library/E12G3/logs/{run}.csv"))]; W = 240
    cv = Image.new("RGB", (len(frames) * W, 2 * W + 36), "white"); d = ImageDraw.Draw(cv); d.text((4, 3), title, fill="black", font=F(11))
    for i, f in enumerate(frames):
        r = R[f]; d.text((i * W + 4, 18), f"{r['game_ms']:.0f}ms B{r['blink']:.0f} fin{r['final_wide']:.0f}", fill=(150, 30, 120), font=F(11))
        for j, v in enumerate(("F", "L45")): cv.paste(Image.open(f"Library/E12G3/rec/{run}/{v}_{f:03d}.png").convert("RGB").resize((W, W)), (i * W, 36 + j * W))
    cv.save(out, quality=90)
B = "tools/SuiyueHairV2/e12g3/boards/"
board("r_cancel50_60_p00_g0", [0, 2, 3, 5, 6, 7, 8, 10, 13], B + "play_stages_cancel50_60.jpg", "Play Mode frames (60 fps capture), cancel Surprised at 50 ms: left eye front (top) and outer 45 deg (bottom)")
board("r_fix85_60_p00_g0", [0, 1, 2, 3, 4, 5, 6, 7, 9, 12], B + "play_stages_fix85_60.jpg", "Play Mode frames (60 fps capture), Surprised held, blink: left eye front (top) and outer 45 deg (bottom)")
