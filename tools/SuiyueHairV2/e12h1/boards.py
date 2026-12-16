"""H1 evidence boards: Unity real-material render | ownership overlay, per case; and the flat layer view."""
import sys, numpy as np
from PIL import Image, ImageDraw, ImageFont
sys.path.insert(0, "tools/SuiyueHairV2/e12h1")
from lib import *
from layers import classify, COL
from attribute import categories, CATS

B = "tools/SuiyueHairV2/e12h1/boards/"
F = lambda s: ImageFont.truetype("C:/Windows/Fonts/arial.ttf", s)
HI = {"ball_skin": (255, 0, 0), "ball_oldlash_white": (255, 0, 255), "backing": (0, 220, 255), "island": (255, 220, 0)}
M = {n: classify(load(n)) for n in ("O", "F2")}

def overlay(name, st, yaw):
    r = np.array(Image.open(f"{LAB}/shots/{name}_{st}_y{yaw}.png").convert("RGB"), float)
    cat, T, D, _ = categories(M[name], st, yaw)
    o = r.copy()
    for n, c in HI.items():
        s = cat == CATS.index(n); o[s] = 0.35 * o[s] + 0.65 * np.array(c)
    return Image.fromarray(r.astype(np.uint8)), Image.fromarray(o.astype(np.uint8)), cat

def eyebox(img, size=420):
    return img.crop((20, 130, 540, 540)).resize((size, int(size * 410 / 520)), Image.LANCZOS)

def board(out, title, cases, size=420):
    h = int(size * 410 / 520)
    cv = Image.new("RGB", (size * 3, 34 + len(cases) * (h + 20)), "white"); d = ImageDraw.Draw(cv)
    d.text((6, 4), title, fill="black", font=F(14)); d.text((6, 20), "real render | red = painted skin ON THE EYEBALL, magenta = white where the painted lash was, cyan = backing, yellow = loose skin island", fill=(90, 90, 90), font=F(11))
    for i, (name, st, yaw, label, x0) in enumerate(cases):
        y = 34 + i * (h + 20); d.text((6, y + 4), label, fill=(150, 30, 120), font=F(12))
        r, o, _ = overlay(name, st, yaw)
        box = (x0, 130, x0 + 520, 540)
        a = r.crop(box).resize((size, h), Image.LANCZOS); b = o.crop(box).resize((size, h), Image.LANCZOS)
        cx, cy = project(np.array([[-0.0635, 1.5515, 0.058]]), camera(yaw))[0][0]; hw = 80
        c = r.crop((int(cx) - hw, int(cy) - int(hw * 410 / 520), int(cx) + hw, int(cy) + int(hw * 410 / 520))).resize((size, h), Image.LANCZOS)      # outer corner
        cv.paste(a, (0, y + 20)); cv.paste(b, (size, y + 20)); cv.paste(c, (size * 2, y + 20))
    cv.save(out, quality=92)

if __name__ == "__main__":
    board(B + "defects_open.jpg", "Eyes open, official O vs lab F2 (right column: outer-corner zoom of the real render)",
          [("O", "W0_B0", 0, "O  Blink 0  front", 20), ("F2", "W0_B0", 0, "F2 Blink 0  front", 20), ("F2", "W85_B0", 0, "F2 Eye_Wide 85  front", 20),
           ("O", "W0_B0", 45, "O  Blink 0  outer 45", 60), ("F2", "W0_B0", 45, "F2 Blink 0  outer 45", 60), ("F2", "W85_B0", 45, "F2 Eye_Wide 85  outer 45", 60), ("F2", "W85_B0", 75, "F2 Eye_Wide 85  outer 75", 60)])
    board(B + "defects_halfclosed.jpg", "Half closed: who covers whom",
          [("O", "W0_B50", 0, "O  Blink 50  front", 20), ("F2", "W0_B50", 0, "F2 Blink 50  front", 20), ("O", "W0_B75", 45, "O  Blink 75  outer 45", 60), ("F2", "W0_B75", 45, "F2 Blink 75  outer 45", 60), ("F2", "W0_B75", -45, "F2 Blink 75  inner 45", 20), ("F2", "W0_B95", 45, "F2 Blink 95  outer 45", 60)])
    print("ok")
