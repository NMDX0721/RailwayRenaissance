"""Before/after sheets for the cab rear: tools/ato_track/review/cabrear/{before,after}_*.png -> compare_*.png (LEFT = BEFORE, RIGHT = AFTER)."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
D = Path(__file__).resolve().parents[1] / 'ato_track/review/cabrear'
font = ImageFont.truetype('C:/Windows/Fonts/msyhbd.ttc', 44)
for b in sorted(D.glob('before_*.png')):
    a = D / b.name.replace('before_', 'after_', 1)
    if not a.exists():
        continue
    L, R = Image.open(b).convert('RGB'), Image.open(a).convert('RGB')
    w, h = L.size
    s = Image.new('RGB', (w * 2 + 8, h), (255, 255, 255)); s.paste(L, (0, 0)); s.paste(R, (w + 8, 0))
    dr = ImageDraw.Draw(s)
    for x, t, c in ((16, '改前 BEFORE', (220, 80, 60)), (w + 24, '改后 AFTER', (60, 200, 110))):
        bb = dr.textbbox((x, 14), t, font=font); dr.rectangle((bb[0] - 10, bb[1] - 6, bb[2] + 10, bb[3] + 8), fill=(0, 0, 0)); dr.text((x, 14), t, font=font, fill=c)
    s.save(D / b.name.replace('before_', 'compare_', 1))
