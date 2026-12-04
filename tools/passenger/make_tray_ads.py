"""Illustrated in-world adverts (fictional brands) for the seat-back tray plates; 8 distinct designs. Run: python tools/passenger/make_tray_ads.py"""
import random
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
OUT = Path(__file__).resolve().parents[2] / 'Assets/Art/Materials/Detail/ads'
OUT.mkdir(parents=True, exist_ok=True)
BOLD, REG = 'C:/Windows/Fonts/msyhbd.ttc', 'C:/Windows/Fonts/msyh.ttc'
W, H = 512, 300


def F(p, s):
    return ImageFont.truetype(p, s)


def grad(top, bot):
    im = Image.new('RGB', (W, H))
    d = ImageDraw.Draw(im)
    for y in range(H):
        t = y / H
        d.line([(0, y), (W, y)], fill=tuple(int(top[i] * (1 - t) + bot[i] * t) for i in range(3)))
    return im


def mountains(d, base, col, snow, peaks):
    for cx, h, w in peaks:
        d.polygon([(cx - w, base), (cx, base - h), (cx + w, base)], fill=col)
        d.polygon([(cx - w * .26, base - h * .74), (cx, base - h), (cx + w * .26, base - h * .74), (cx, base - h * .62)], fill=snow)


def stars(d, seed, n=40):
    r = random.Random(seed)
    for _ in range(n):
        x, y = r.randint(10, W - 10), r.randint(10, H // 2)
        d.ellipse([x, y, x + 2, y + 2], fill=(255, 250, 230))


def train(d, x, y, s, body, stripe, win):
    d.rounded_rectangle([x, y, x + 230 * s, y + 46 * s], radius=int(18 * s), fill=body)
    d.rectangle([x, y + 30 * s, x + 230 * s, y + 36 * s], fill=stripe)
    for i in range(7):
        d.rounded_rectangle([x + (22 + i * 28) * s, y + 10 * s, x + (42 + i * 28) * s, y + 24 * s], radius=3, fill=win)
    d.ellipse([x + 8 * s, y + 38 * s, x + 20 * s, y + 50 * s], fill=(30, 30, 30))
    d.ellipse([x + 200 * s, y + 38 * s, x + 212 * s, y + 50 * s], fill=(30, 30, 30))


def title(d, xy, t, size, fill, bold=True):
    d.text(xy, t, font=F(BOLD if bold else REG, size), fill=fill)


def ad0():
    im = grad((24, 96, 96), (10, 52, 62))
    d = ImageDraw.Draw(im)
    mountains(d, 300, (30, 70, 90), (235, 245, 250), [(330, 150, 150), (440, 110, 110), (230, 90, 100)])
    d.rounded_rectangle([60, 130, 190, 230], radius=26, fill=(245, 242, 230))
    d.arc([170, 150, 230, 210], -90, 90, fill=(245, 242, 230), width=12)
    d.ellipse([66, 126, 184, 150], fill=(150, 90, 40))
    for i, x in enumerate((95, 125, 155)):
        d.arc([x - 12, 70 + i * 6, x + 12, 118], 200, 340, fill=(235, 245, 245), width=5)
    title(d, (30, 22), '五峰雪茶', 54, (255, 250, 235))
    title(d, (260, 215), '一杯回暖', 34, (250, 235, 190))
    title(d, (262, 258), 'WUFENG SNOW TEA', 18, (200, 230, 225), False)
    return im


def ad1():
    im = Image.new('RGB', (W, H), (232, 240, 248))
    d = ImageDraw.Draw(im)
    d.rectangle([0, 0, W, 96], fill=(26, 62, 128))
    title(d, (24, 14), '百越联运', 56, (255, 255, 255))
    title(d, (330, 40), '一票到底', 34, (255, 214, 120))
    d.line([40, 190, 470, 190], fill=(26, 62, 128), width=8)
    for x in (50, 160, 270, 380, 465):
        d.ellipse([x - 14, 176, x + 14, 204], fill=(255, 255, 255), outline=(26, 62, 128), width=6)
    train(d, 150, 118, .9, (230, 60, 50), (255, 255, 255), (60, 100, 150))
    title(d, (30, 228), '换乘更近 · 全线通票', 28, (26, 62, 128))
    title(d, (30, 266), 'BAIYUE THROUGH TICKET', 16, (90, 110, 150), False)
    return im


def ad2():
    im = grad((12, 18, 54), (60, 24, 44))
    d = ImageDraw.Draw(im)
    stars(d, 3)
    d.ellipse([380, 36, 440, 96], fill=(250, 240, 200))
    d.ellipse([398, 30, 458, 90], fill=(14, 20, 58))
    mountains(d, 235, (16, 24, 52), (90, 100, 140), [(110, 90, 130), (300, 70, 110)])
    d.rectangle([0, 235, W, H], fill=(10, 12, 28))
    train(d, 130, 190, 1.0, (50, 72, 130), (240, 200, 90), (255, 220, 130))
    title(d, (24, 24), '复兴号', 50, (255, 235, 190))
    title(d, (24, 86), '夜行专列', 36, (255, 190, 140))
    title(d, (200, 262), '今夜，让铁路带你回家', 22, (240, 220, 200), False)
    return im


def ad3():
    im = Image.new('RGB', (W, H), (250, 238, 210))
    d = ImageDraw.Draw(im)
    d.rounded_rectangle([30, 60, 290, 230], radius=22, fill=(120, 60, 30))
    d.rounded_rectangle([40, 70, 280, 220], radius=16, fill=(250, 240, 220))
    d.line([160, 70, 160, 220], fill=(120, 60, 30), width=5)
    d.line([40, 145, 160, 145], fill=(120, 60, 30), width=5)
    d.ellipse([60, 84, 140, 130], fill=(250, 250, 250))
    d.ellipse([88, 92, 112, 116], fill=(200, 50, 40))
    d.rectangle([56, 156, 144, 206], fill=(60, 120, 50))
    d.ellipse([180, 90, 260, 130], fill=(230, 150, 40))
    d.ellipse([180, 160, 250, 205], fill=(200, 90, 50))
    d.line([300, 50, 350, 235], fill=(160, 100, 50), width=7)
    d.line([320, 48, 372, 232], fill=(160, 100, 50), width=7)
    title(d, (370, 40), '站台', 52, (150, 60, 30))
    title(d, (370, 105), '小店', 52, (150, 60, 30))
    title(d, (330, 180), '便当·热汤', 26, (170, 90, 40))
    title(d, (330, 222), '每日现做', 26, (170, 90, 40))
    title(d, (30, 258), 'PLATFORM KITCHEN · 第三站台', 18, (160, 110, 60), False)
    return im


def ad4():
    im = grad((90, 180, 170), (230, 220, 190))
    d = ImageDraw.Draw(im)
    mountains(d, 190, (60, 120, 120), (240, 250, 250), [(90, 110, 120), (400, 90, 120)])
    d.rectangle([0, 190, W, H], fill=(60, 150, 170))
    for k in range(4):
        for x in range(-20, W, 60):
            d.arc([x + k * 15, 200 + k * 22, x + 60 + k * 15, 230 + k * 22], 180, 360, fill=(220, 245, 250), width=4)
    for x in (230, 270, 310):
        d.arc([x - 14, 120, x + 14, 190], 200, 340, fill=(250, 250, 250), width=6)
    title(d, (24, 20), '百越温泉', 52, (255, 255, 255))
    title(d, (300, 30), '沿线一站', 26, (30, 80, 90))
    title(d, (24, 262), 'BAIYUE HOT SPRING · 凭票八折', 18, (40, 70, 80), False)
    return im


def ad5():
    im = Image.new('RGB', (W, H), (240, 236, 226))
    d = ImageDraw.Draw(im)
    d.rounded_rectangle([30, 40, 482, 260], radius=24, fill=(196, 48, 44))
    for y in range(56, 250, 18):
        d.ellipse([318, y, 326, y + 8], fill=(240, 236, 226))
    d.ellipse([24, 130, 44, 170], fill=(240, 236, 226))
    d.ellipse([468, 130, 488, 170], fill=(240, 236, 226))
    title(d, (60, 56), '复兴周游券', 44, (255, 245, 225))
    title(d, (60, 122), '七日不限次', 30, (255, 220, 160))
    title(d, (60, 170), 'RENAISSANCE RAIL PASS', 16, (255, 220, 200), False)
    train(d, 80, 196, .5, (255, 235, 200), (196, 48, 44), (196, 48, 44))
    title(d, (338, 80), '¥', 90, (255, 245, 225))
    title(d, (344, 190), '站台售票处', 20, (255, 230, 200), False)
    return im


def ad6():
    im = grad((240, 214, 120), (230, 170, 60))
    d = ImageDraw.Draw(im)
    for x, n in ((60, 3), (110, 5), (160, 7), (210, 4)):
        for k in range(n):
            d.ellipse([x, 230 - k * 14, x + 48, 248 - k * 14], fill=(250, 220, 90), outline=(150, 100, 20), width=3)
    d.ellipse([300, 40, 470, 210], fill=(250, 226, 110), outline=(150, 100, 20), width=6)
    title(d, (352, 78), '复', 84, (150, 100, 20))
    title(d, (24, 24), '复兴储蓄', 48, (110, 60, 10))
    title(d, (24, 90), '零钱存车费', 26, (130, 80, 20))
    title(d, (300, 232), 'RENAISSANCE SAVINGS', 17, (120, 70, 20), False)
    return im


def ad7():
    im = grad((60, 40, 110), (30, 20, 70))
    d = ImageDraw.Draw(im)
    d.rounded_rectangle([40, 70, 300, 210], radius=14, fill=(235, 230, 215))
    d.rounded_rectangle([60, 90, 280, 150], radius=8, fill=(60, 40, 110))
    for cx in (115, 225):
        d.ellipse([cx - 24, 98, cx + 24, 146], fill=(235, 230, 215))
        d.ellipse([cx - 9, 113, cx + 9, 131], fill=(60, 40, 110))
    d.polygon([(90, 210), (110, 175), (230, 175), (250, 210)], fill=(200, 195, 180))
    for r in (40, 70, 100):
        d.arc([360 - r, 100 - r, 360 + r, 100 + r], -50, 50, fill=(255, 200, 120), width=5)
    title(d, (320, 150), '站台电台', 40, (255, 225, 170))
    title(d, (50, 226), '夜行路上的歌 · FM 93.5', 22, (230, 220, 255), False)
    title(d, (24, 22), '磁带 · 电台', 28, (200, 190, 255))
    return im


for i, fn in enumerate((ad0, ad1, ad2, ad3, ad4, ad5, ad6, ad7)):
    fn().save(OUT / ('tray_ad_%d.png' % i))
print('ads ok')
