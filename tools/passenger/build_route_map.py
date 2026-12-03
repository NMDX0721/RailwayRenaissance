"""Wall route/information display for the saloon ends (0.40 x 0.28 m panel). Output: Assets/Textures/Passenger/RouteMap_Screen.png"""
from PIL import Image, ImageDraw, ImageFont
from pathlib import Path
W, H = 800, 560
im = Image.new('RGB', (W, H), (8, 14, 22)); d = ImageDraw.Draw(im)
F = lambda s: ImageFont.truetype('C:/Windows/Fonts/msyhbd.ttc', s)
L = lambda s: ImageFont.truetype('C:/Windows/Fonts/msyh.ttc', s)
d.rectangle([0, 0, W, 70], fill=(18, 60, 110)); d.text((28, 12), '本列车开往 茶山', font=F(40), fill=(255, 255, 255))
d.text((W - 250, 22), 'To Chashan', font=L(28), fill=(190, 215, 240))
# line diagram
y = 250; xs = [130, 400, 670]; names = [('雾峰', 'Wufeng'), ('分水岭', 'Fenshuiling'), ('茶山', 'Chashan')]
d.line([xs[0], y, xs[2], y], fill=(60, 90, 120), width=12)
d.line([xs[0], y, xs[1], y], fill=(60, 200, 120), width=12)       # travelled section
for i, x in enumerate(xs):
    cur = i == 1
    r = 26 if cur else 18
    d.ellipse([x - r, y - r, x + r, y + r], fill=(255, 255, 255) if not cur else (255, 190, 40), outline=(20, 30, 40), width=5)
    cn, en = names[i]
    f = F(40) if cur else L(34)
    d.text((x, y + 70), cn, font=f, fill=(255, 255, 255) if cur else (190, 205, 220), anchor='mm')
    d.text((x, y + 112), en, font=L(24), fill=(150, 175, 200), anchor='mm')
d.text((xs[1], y - 70), '下一站 Next', font=L(28), fill=(255, 190, 40), anchor='mm')
d.line([40, 450, W - 40, 450], fill=(40, 60, 80), width=2)
d.text((40, 470), '请勿倚靠车门  Do not lean on the doors', font=L(26), fill=(170, 190, 210))
out = Path(__file__).resolve().parents[2] / 'Assets/Textures/Passenger'; out.mkdir(parents=True, exist_ok=True)
im.save(out / 'RouteMap_Screen.png'); print('ok')
