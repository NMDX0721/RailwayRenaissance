"""Side-by-side before/after sheets for the cab upgrade: tools/ato_track/review/ends/{before,after}_*.png -> compare_*.png (left = 改前, right = 改后)."""
import sys
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

D = Path(__file__).resolve().parents[1] / 'ato_track/review/ends'
font = ImageFont.truetype('C:/Windows/Fonts/msyhbd.ttc', 40)
n = 0
for b in sorted(D.glob('before_*.png')):
    a = D / b.name.replace('before_', 'after_', 1)
    if not a.exists():
        continue
    L, R = Image.open(b).convert('RGB'), Image.open(a).convert('RGB')
    w, h = L.size
    sheet = Image.new('RGB', (w * 2 + 8, h), (255, 255, 255))
    sheet.paste(L, (0, 0))
    sheet.paste(R, (w + 8, 0))
    dr = ImageDraw.Draw(sheet)
    for x, txt, col in ((16, 'LEFT = BEFORE', (200, 60, 50)), (w + 24, 'RIGHT = AFTER', (30, 150, 80))):
        box = dr.textbbox((x, 14), txt, font=font)
        dr.rectangle((box[0] - 10, box[1] - 6, box[2] + 10, box[3] + 8), fill=(0, 0, 0))
        dr.text((x, 14), txt, font=font, fill=col)
    out = D / b.name.replace('before_', 'compare_', 1)
    sheet.save(out)
    n += 1
print('compare sheets:', n)
