"""H1: corner close-ups (Unity co_/ci_ renders, fov 3.2) beside the ownership overlay computed with the same camera."""
import sys, numpy as np
from PIL import Image, ImageDraw, ImageFont
sys.path.insert(0, "tools/SuiyueHairV2/e12h1")
from lib import *
import attribute as A
from boards import HI, M, B, F

TGT = {"co": (-0.064, 1.548, 0.082), "ci": (-0.034, 1.546, 0.085)}

def pair(kind, name, st, yaw):
    r = np.array(Image.open(f"{LAB}/shots/{kind}_{name}_{st}_y{yaw}.png").convert("RGB"), float)
    base = A.camera
    A.camera = lambda y: base(y, TGT[kind], 3.2)
    cat, T, D, Bb = A.categories(M[name], st, yaw)
    A.camera = base
    o = r.copy()
    for n, c in HI.items():
        s = cat == A.CATS.index(n); o[s] = 0.45 * o[s] + 0.55 * np.array(c)
    return Image.fromarray(r.astype(np.uint8)), Image.fromarray(o.astype(np.uint8)), (cat, T, D, Bb)

def board(out, title, cases, size=430):
    cv = Image.new("RGB", (size * 4, 24 + len(cases) * (size + 18)), "white"); d = ImageDraw.Draw(cv); d.text((6, 5), title, fill="black", font=F(13))
    for i, (name, st, yaw, label) in enumerate(cases):
        y = 24 + i * (size + 18); d.text((6, y + 3), label + "   | outer corner: render, ownership | inner corner: render, ownership", fill=(150, 30, 120), font=F(12))
        for j, kind in enumerate(("co", "ci")):
            r, o, _ = pair(kind, name, st, yaw)
            cv.paste(r.resize((size, size), Image.LANCZOS), (j * 2 * size, y + 18)); cv.paste(o.resize((size, size), Image.LANCZOS), ((j * 2 + 1) * size, y + 18))
    cv.save(out, quality=92)

if __name__ == "__main__":
    board(B + "corners_front.jpg", "Corners, front view (red = painted skin on the eyeball, magenta = white where the painted lash was, cyan = backing, yellow = loose skin island)",
          [("O", "W0_B0", 0, "O Blink 0"), ("F2", "W0_B0", 0, "F2 Blink 0"), ("F2", "W85_B0", 0, "F2 Wide 85"), ("F2", "W0_B50", 0, "F2 Blink 50"), ("F2", "W0_B95", 0, "F2 Blink 95")])
    board(B + "corners_outer45.jpg", "Corners, camera 45 deg to the outer side",
          [("O", "W0_B0", 45, "O Blink 0"), ("F2", "W0_B0", 45, "F2 Blink 0"), ("F2", "W85_B0", 45, "F2 Wide 85"), ("F2", "W0_B75", 45, "F2 Blink 75"), ("F2", "W0_B100", 45, "F2 Blink 100")])
    print("ok")
