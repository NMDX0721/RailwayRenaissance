"""Printed faces for the end-wall info screen and control panel (docs: end structures). Run: python tools/cab/build_end_textures.py"""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'Assets/Art/Materials/Detail/ends'
OUT.mkdir(parents=True, exist_ok=True)
F = ROOT / 'Assets/Resources/Fonts/MiSans-Semibold.ttf'
R = ROOT / 'Assets/Resources/Fonts/MiSans-Regular.ttf'
def font(sz, bold=True): return ImageFont.truetype(str(F if bold else R), sz)

# info screen 1024x352 : dark LCD, amber header, big temperature, service lines
W, H = 1024, 352
im = Image.new('RGB', (W, H), (6, 9, 11)); d = ImageDraw.Draw(im)
d.rectangle((0, 0, W, 62), fill=(14, 20, 24))
d.text((28, 8), '茶水间  Pantry', font=font(44), fill=(255, 190, 80))
d.text((W - 230, 12), '12:30', font=font(40), fill=(220, 225, 225))
d.line((0, 63, W, 63), fill=(120, 80, 20), width=3)
d.text((36, 84), '免费茶饮', font=font(84), fill=(255, 190, 80))
d.text((36, 192), 'Complimentary tea', font=font(40, False), fill=(215, 220, 215))
d.rounded_rectangle((720, 96, 980, 168), 14, fill=(20, 110, 60)); d.text((752, 100), '自取', font=font(56), fill=(230, 255, 235))
d.text((720, 190), 'Self-serve', font=font(40, False), fill=(190, 225, 200))
d.line((36, 262, W - 36, 262), fill=(60, 70, 72), width=2)
d.text((36, 276), '请排队取用 保持整洁 Please queue, keep it tidy', font=font(34, False), fill=(190, 195, 190))
im.save(OUT / 'end_info_screen.png')

# control panel 256x512 : light plate, black legends
W, H = 256, 512
im = Image.new('RGB', (W, H), (205, 204, 196)); d = ImageDraw.Draw(im)
d.rectangle((4, 4, W - 5, H - 5), outline=(90, 90, 88), width=3)
d.text((W // 2, 30), '设备控制', font=font(34), fill=(30, 30, 30), anchor='mm')
d.text((W // 2, 64), 'CONTROL', font=font(22, False), fill=(60, 60, 60), anchor='mm')
rows = [('照明', 'LIGHT', 150), ('空调', 'A/C', 255), ('热水', 'HOT', 360)]
for zh, en, y in rows:
    d.text((22, y - 14), zh, font=font(34), fill=(25, 25, 25), anchor='lm')
    d.text((22, y + 20), en, font=font(22, False), fill=(70, 70, 70), anchor='lm')
d.text((W // 2, 468), '故障 请告知乘务员', font=font(22, False), fill=(120, 30, 30), anchor='mm')
im.save(OUT / 'end_control_panel.png')
print('ok')
