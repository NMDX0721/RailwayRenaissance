"""H1: outer / inner corner crops taken from the 700 px renders at the projected corner position (any yaw), and the see-through evidence board."""
import sys, numpy as np
from PIL import Image, ImageDraw, ImageFont
sys.path.insert(0, "tools/SuiyueHairV2/e12h1")
from lib import *
from boards import overlay, B, F

CORNER = {"outer": [-0.0635, 1.5515, 0.058], "inner": [-0.031, 1.546, 0.078]}
def crop(im, which, yaw, half=75, size=400):
    p, _ = project(np.array([CORNER[which]]), camera(yaw)); x, y = p[0]
    return im.crop((int(x) - half, int(y) - half, int(x) + half, int(y) + half)).resize((size, size), Image.LANCZOS)

def board(out, title, cases, size=400):
    cv = Image.new("RGB", (size * 4, 24 + len(cases) * (size + 18)), "white"); d = ImageDraw.Draw(cv); d.text((6, 5), title, fill="black", font=F(13))
    for i, (name, st, yaw, label) in enumerate(cases):
        y = 24 + i * (size + 18); d.text((6, y + 3), label + "   | outer corner: render, ownership | inner corner: render, ownership", fill=(150, 30, 120), font=F(12))
        r, o, _ = overlay(name, st, yaw)
        for j, which in enumerate(("outer", "inner")):
            cv.paste(crop(r, which, yaw), (j * 2 * size, y + 18)); cv.paste(crop(o, which, yaw), ((j * 2 + 1) * size, y + 18))
    cv.save(out, quality=92)

board(B + "corners_outer45.jpg", "Corners, camera 45 deg to the outer side (red = painted skin on the eyeball, magenta = white where the painted lash was, cyan = backing)",
      [("O", "W0_B0", 45, "O Blink 0"), ("F2", "W0_B0", 45, "F2 Blink 0"), ("F2", "W85_B0", 45, "F2 Wide 85"), ("F2", "W0_B75", 45, "F2 Blink 75"), ("F2", "W0_B100", 45, "F2 Blink 100")])

# see-through: background colour visible inside the head. Pure red marks those pixels on the real render.
cases = [("O", "W85_B0", 0), ("F2", "W85_B0", 0), ("O", "W85_B0", -30), ("F2", "W85_B0", -30), ("O", "W0_B0", -45), ("F2", "W0_B0", -45)]
cv = Image.new("RGB", (1200, 24 + 3 * 420), "white"); d = ImageDraw.Draw(cv); d.text((6, 5), "See-through (left: render, right: the background pixels painted red). O = official, F2 = lab", fill="black", font=F(14))
from scipy import ndimage
for i, (n, st, yaw) in enumerate(cases):
    im = Image.open(f"{LAB}/shots/{n}_{st}_y{yaw}.png").convert("RGB"); a = np.array(im, int)
    bg = np.abs(a - np.array([235, 235, 240])).max(2) <= 2; L, k = ndimage.label(bg)
    edge = np.unique(np.concatenate([L[0], L[-1], L[:, 0], L[:, -1]])); hole = bg & ~np.isin(L, edge)
    m = a.copy(); m[hole] = (255, 0, 0); ys, xs = np.nonzero(hole)
    if len(xs): cx, cy = int(np.median(xs)), int(np.median(ys))
    half = 90 if yaw != -45 else 150
    box = (cx - half, cy - half, cx + half, cy + half); x, y = (i % 2) * 600, 24 + (i // 2) * 420
    cv.paste(im.crop(box).resize((300, 300), Image.LANCZOS), (x, y + 20)); cv.paste(Image.fromarray(m.astype(np.uint8)).crop(box).resize((300, 300), Image.NEAREST), (x + 300, y + 20))
    d.text((x + 6, y + 4), f"{n} {st} yaw {yaw}: {hole.sum() * (2 * 500 * np.tan(np.radians(4)) / 700) ** 2:.2f} mm2", fill=(150, 30, 120), font=F(13))
cv.save(B + "seethrough.jpg", quality=92)
print("ok")
