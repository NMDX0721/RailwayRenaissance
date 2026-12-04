"""Seat-position plates for the luggage rack front (row number | seat letter + zh + en), two seats per side. Run: python tools/cab/build_rack_labels.py"""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'Assets/Art/Materials/Detail/ends/rack_labels'
OUT.mkdir(parents=True, exist_ok=True)
FB = ROOT / 'Assets/Resources/Fonts/MiSans-Semibold.ttf'
FR = ROOT / 'Assets/Resources/Fonts/MiSans-Regular.ttf'
def font(sz, bold=True): return ImageFont.truetype(str(FB if bold else FR), sz)
W, H, S = 1200, 208, 2
ink = (22, 26, 42, 255)
for side, seats in (('AB', (('A', '窗侧', 'Window'), ('B', '过道侧', 'Aisle'))), ('CD', (('C', '过道侧', 'Aisle'), ('D', '窗侧', 'Window')))):
    for n in range(1, 13):
        im = Image.new('RGBA', (W * S, H * S), (0, 0, 0, 0)); d = ImageDraw.Draw(im)
        d.rounded_rectangle((0, 0, W * S - 1, H * S - 1), radius=H * S // 2 - 6, fill=(238, 238, 234, 255))
        d.text((190 * S, H * S // 2), str(n), font=font(150 * S), fill=ink, anchor='mm')
        d.line((360 * S, 26 * S, 340 * S, (H - 26) * S), fill=ink, width=4 * S)
        for i, (letter, zh, en) in enumerate(seats):
            x0 = (400 + i * 400) * S
            d.text((x0, H * S // 2 + 6 * S), letter, font=font(130 * S), fill=ink, anchor='lm')
            d.text((x0 + 120 * S, H * S // 2 - 30 * S), zh, font=font(50 * S), fill=ink, anchor='lm')
            d.text((x0 + 120 * S, H * S // 2 + 34 * S), en, font=font(42 * S, False), fill=ink, anchor='lm')
        im.resize((W, H), Image.LANCZOS).save(OUT / f'rack_{side}_{n}.png')
print('ok')
