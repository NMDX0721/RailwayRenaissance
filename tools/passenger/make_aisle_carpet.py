"""Retro railway aisle runner: deep red ground, cream/gold border lines, a chain of lozenge medallions. 512x512, one tile = 0.6 m wide (set material tiling) x 0.25 m long.
Run: python tools/passenger/make_aisle_carpet.py"""
from pathlib import Path
from PIL import Image, ImageDraw
import random
OUT = Path(__file__).resolve().parents[2] / 'Assets/Art/Materials/Detail/aisle_carpet.png'
S = 512
im = Image.new('RGB', (S, S), (104, 20, 24))
d = ImageDraw.Draw(im)
r = random.Random(7)
for y in range(0, S, 4):                                   # woven rows
    for x in range(0, S, 4):
        k = r.randint(-7, 7)
        d.rectangle([x, y, x + 3, y + 3], fill=(104 + k, 20 + k // 3, 24 + k // 3))
B = 58                                                     # borders
for x0, x1 in ((0, B), (S - B, S)):
    d.rectangle([x0, 0, x1, S], fill=(66, 12, 16))
for x in (B - 14, B - 6, S - B + 6, S - B + 14):
    d.rectangle([x - 2, 0, x + 2, S], fill=(214, 186, 120) if x in (B - 6, S - B + 6) else (150, 126, 84))
cx = S // 2
d.polygon([(cx, 40), (cx + 120, 256), (cx, S - 40), (cx - 120, 256)], fill=(150, 30, 34), outline=(214, 186, 120))
d.polygon([(cx, 100), (cx + 66, 256), (cx, S - 100), (cx - 66, 256)], fill=(104, 20, 24), outline=(190, 162, 104))
d.ellipse([cx - 20, 236, cx + 20, 276], fill=(214, 186, 120))
for sx in (-1, 1):                                          # small side diamonds between medallions
    for yy in (0, S):
        d.polygon([(cx + sx * 190, yy - 40), (cx + sx * 160, yy), (cx + sx * 190, yy + 40), (cx + sx * 220, yy)], fill=(190, 162, 104))
im.save(OUT)
print('carpet ok', OUT)
