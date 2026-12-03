"""Washroom door-header sign texture (dark plate, steel keyline, men/women pictograms, 洗手间 + Toilet). Output: Assets/Textures/Passenger/Toilet_Sign.png"""
from PIL import Image, ImageDraw, ImageFont
from pathlib import Path
ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'Assets/Textures/Passenger/Toilet_Sign.png'
W, H = 1600, 520          # 400 x 130 mm plate
img = Image.new('RGB', (W, H), (10, 15, 28))
d = ImageDraw.Draw(img)
d.rounded_rectangle((14, 14, W - 15, H - 15), radius=30, outline=(150, 156, 166), width=6)
F = 'C:/Windows/Fonts/'
def font(names, size):
    for n in names:
        try:
            return ImageFont.truetype(F + n, size)
        except Exception:
            pass
    return ImageFont.load_default()
cn = font(['msyhbd.ttc', 'msyh.ttc', 'simhei.ttf'], 190)
en = font(['segoeuib.ttf', 'arialbd.ttf', 'arial.ttf'], 92)
white = (240, 242, 238)
# pictograms: man (blue-white) and woman, simple geometric
def person(cx, woman):
    col = (232, 236, 240)
    d.ellipse((cx - 30, 80, cx + 30, 140), fill=col)
    if woman:
        d.polygon([(cx - 22, 152), (cx + 22, 152), (cx + 52, 300), (cx - 52, 300)], fill=col)
        d.rectangle((cx - 20, 300, cx - 6, 400), fill=col); d.rectangle((cx + 6, 300, cx + 20, 400), fill=col)
    else:
        d.rounded_rectangle((cx - 38, 152, cx + 38, 300), radius=14, fill=col)
        d.rectangle((cx - 36, 300, cx - 6, 408), fill=col); d.rectangle((cx + 6, 300, cx + 36, 408), fill=col)
person(150, True); person(290, False)
d.line((370, 90, 370, 430), fill=(120, 126, 136), width=4)
d.text((420, 92), '洗手间', font=cn, fill=white)
d.text((428, 318), 'Toilet', font=en, fill=(200, 206, 212))
# occupancy indicator on the right: red lit pill with 有人
d.line((1000, 90, 1000, 430), fill=(120, 126, 136), width=4)
d.rounded_rectangle((1060, 120, 1530, 400), radius=48, fill=(170, 24, 20), outline=(235, 90, 70), width=6)
d.ellipse((1095, 215, 1155, 275), fill=(255, 150, 120))
d.text((1185, 178), '有人', font=font(['msyhbd.ttc','msyh.ttc'], 130), fill=(255, 236, 226))
d.text((1185, 330), 'Occupied', font=ImageFont.truetype(F + 'segoeuib.ttf', 46), fill=(255, 210, 196))
OUT.parent.mkdir(parents=True, exist_ok=True)
img.save(OUT)
print('SIGN_OK')
