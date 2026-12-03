"""Printed plates for the seat backs, modelled on real high-speed-rail seat backs (fictional brands):
seat_info.png   - white information plate: seat map, two QR-style codes (decorative, not scannable), bilingual text
seat_brand_0..3 - red/blue brand strips along the tray bottom
seat_sticker_0..3 - upper-back stickers (logo + slogan + small code)
Run: python tools/passenger/make_seat_plates.py
"""
import random
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
OUT = Path(__file__).resolve().parents[2] / 'Assets/Art/Materials/Detail/ads'
BOLD, REG = 'C:/Windows/Fonts/msyhbd.ttc', 'C:/Windows/Fonts/msyh.ttc'


def F(p, s):
    return ImageFont.truetype(p, s)


def qr(d, x, y, s, seed, fg=(20, 20, 20), bg=(255, 255, 255)):
    n = 21
    c = s / n
    r = random.Random(seed)
    d.rectangle([x, y, x + s, y + s], fill=bg)
    cells = [[r.random() < .5 for _ in range(n)] for _ in range(n)]

    def finder(ox, oy):
        for i in range(7):
            for j in range(7):
                on = i in (0, 6) or j in (0, 6) or (2 <= i <= 4 and 2 <= j <= 4)
                cells[oy + j][ox + i] = on
        for i in range(-1, 8):                      # quiet ring
            for j in range(-1, 8):
                if (i in (-1, 7) or j in (-1, 7)) and 0 <= ox + i < n and 0 <= oy + j < n:
                    cells[oy + j][ox + i] = False
    finder(0, 0), finder(n - 7, 0), finder(0, n - 7)
    for j in range(n):
        for i in range(n):
            if cells[j][i]:
                d.rectangle([x + i * c, y + j * c, x + (i + 1) * c, y + (j + 1) * c], fill=fg)


def info():
    W, H = 1024, 230
    im = Image.new('RGB', (W, H), (246, 245, 240))
    d = ImageDraw.Draw(im)
    d.rectangle([0, 0, W - 1, H - 1], outline=(150, 150, 145), width=3)
    d.text((22, 12), '车厢设施 · 座席信息', font=F(BOLD, 34), fill=(40, 40, 40))
    d.text((22, 56), 'Car facilities / Seat information', font=F(REG, 21), fill=(90, 90, 90))
    # carriage plan: two rows of seats along a corridor, door marks, toilet, luggage
    px, py, pw, ph = 22, 100, 560, 100
    d.rounded_rectangle([px, py, px + pw, py + ph], radius=22, outline=(60, 80, 120), width=4, fill=(255, 255, 255))
    for i in range(14):
        x = px + 34 + i * 34
        for y in (py + 14, py + 64):
            d.rectangle([x, y, x + 22, y + 22], fill=(110, 150, 170))
    d.rectangle([px + 14, py + 40, px + pw - 14, py + 58], fill=(235, 235, 225))
    d.rectangle([px - 4, py + 30, px + 4, py + 70], fill=(220, 70, 60))
    d.rectangle([px + pw - 4, py + 30, px + pw + 4, py + 70], fill=(220, 70, 60))
    d.text((px + 30, py + 34), '▶  出口 EXIT', font=F(BOLD, 18), fill=(40, 120, 80))
    d.text((px + 330, py + 34), '厕所 WC · 行李 LUGGAGE', font=F(REG, 16), fill=(70, 70, 70))
    # codes
    for k, (lab, lab2) in enumerate((('车内 Wi-Fi', 'Free Wi-Fi'), ('站台小店', 'Shop & Meals'))):
        x0 = 620 + k * 200
        qr(d, x0, 18, 150, 11 + k)
        d.text((x0, 172), lab, font=F(BOLD, 22), fill=(40, 40, 40))
        d.text((x0, 200), lab2, font=F(REG, 16), fill=(90, 90, 90))
    im.save(OUT / 'seat_info.png')


def brand(i, bg, fg, name, sub):
    W, H = 1024, 130
    im = Image.new('RGB', (W, H), bg)
    d = ImageDraw.Draw(im)
    d.ellipse([22, 18, 112, 108], fill=fg)
    d.text((40, 24), name[0], font=F(BOLD, 60), fill=bg)
    d.text((140, 14), name, font=F(BOLD, 62), fill=fg)
    d.text((140 + 62 * len(name) + 24, 40), sub, font=F(REG, 34), fill=fg)
    qr(d, W - 120, 12, 104, 30 + i, fg=(20, 20, 20), bg=(255, 255, 255))
    im.save(OUT / ('seat_brand_%d.png' % i))


def sticker(i, bg, fg, accent, title, sub, mark):
    W, H = 1200, 500
    im = Image.new('RGB', (W, H), bg)
    d = ImageDraw.Draw(im)
    if mark == 'bar':
        for k in range(6):
            d.rectangle([40 + k * 56, 330 - k * 38, 80 + k * 56, 440], fill=accent)
    elif mark == 'wave':
        for k in range(4):
            d.arc([30, 120 + k * 60, 360, 420 + k * 60], 200, 340, fill=accent, width=14)
    elif mark == 'ring':
        for r in (170, 120, 70):
            d.ellipse([200 - r, 250 - r, 200 + r, 250 + r], outline=accent, width=18)
    else:
        d.polygon([(40, 440), (200, 80), (360, 440)], fill=accent)
        d.polygon([(130, 440), (250, 180), (370, 440)], fill=fg)
    d.text((440, 70), title, font=F(BOLD, 150), fill=fg)
    d.text((440, 270), sub, font=F(BOLD, 62), fill=accent)
    d.text((440, 370), '沿线站台均有销售 · 复兴车站', font=F(REG, 40), fill=fg)
    qr(d, W - 170, H - 170, 150, 50 + i, fg=(20, 20, 20), bg=(255, 255, 255))
    d.rectangle([0, 0, W - 1, H - 1], outline=(255, 255, 255), width=10)
    im.save(OUT / ('seat_sticker_%d.png' % i))


info()
brand(0, (196, 40, 44), (255, 255, 255), '站台小店', '热汤 · 便当')
brand(1, (28, 70, 140), (255, 255, 255), '百越联运', '一票到底')
brand(2, (196, 40, 44), (255, 244, 220), '复兴储蓄', '零钱存车费')
brand(3, (30, 110, 100), (255, 255, 255), '雾峰雪茶', '一杯回暖')
sticker(0, (250, 214, 70), (40, 30, 20), (200, 50, 40), '雾峰雪茶', '一杯回暖', 'wave')
sticker(1, (70, 150, 210), (255, 255, 255), (255, 214, 90), '百越温泉', '沿线一站 · 凭票八折', 'ring')
sticker(2, (232, 76, 64), (255, 250, 235), (255, 214, 120), '复兴周游券', '七日不限次', 'bar')
sticker(3, (40, 44, 100), (255, 240, 200), (255, 190, 110), '站台电台', 'FM 93.5', 'tri')
def headcloth(i, band, accent, title, sub):
    W, H = 1024, 394
    im = Image.new('RGB', (W, H), (244, 243, 238))
    d = ImageDraw.Draw(im)
    for y in range(0, H, 6):                                   # woven cloth lines
        d.line([(0, y), (W, y)], fill=(236, 235, 229))
    d.rectangle([0, 0, W, 54], fill=band)
    d.rectangle([0, H - 54, W, H], fill=band)
    d.text((24, 4), '复兴号 · RENAISSANCE RAIL', font=F(BOLD, 38), fill=(255, 255, 255))
    d.text((24, H - 50), '请爱护座套 · 洗涤消毒 每程更换', font=F(REG, 32), fill=(255, 255, 255))
    d.ellipse([60, 100, 270, 310], fill=accent)
    d.text((100, 130), title[0], font=F(BOLD, 140), fill=(255, 255, 255))
    d.text((310, 100), title, font=F(BOLD, 110), fill=band)
    d.text((310, 238), sub, font=F(BOLD, 52), fill=accent)
    qr(d, W - 190, 100, 150, 70 + i)
    im.save(OUT / ('headcloth_%d.png' % i))


def mag(name, W, H, bg, fg, accent, title, sub, mark):
    im = Image.new('RGB', (W, H), bg)
    d = ImageDraw.Draw(im)
    d.rectangle([0, 0, W, H * .16], fill=accent)
    d.text((W * .06, H * .02), sub, font=F(BOLD, int(W * .09)), fill=bg)
    if mark == 'ring':
        for r in (.34, .24, .14):
            d.ellipse([W * .5 - W * r, H * .5 - W * r, W * .5 + W * r, H * .5 + W * r], outline=accent, width=int(W * .035))
    else:
        d.polygon([(W * .1, H * .78), (W * .45, H * .3), (W * .8, H * .78)], fill=accent)
        d.polygon([(W * .4, H * .78), (W * .68, H * .45), (W * .95, H * .78)], fill=fg)
    d.text((W * .06, H * .8), title, font=F(BOLD, int(W * .15)), fill=fg)
    im.save(OUT / (name + '.png'))


headcloth(0, (28, 70, 140), (200, 60, 50), '百越联运', '一票到底 全线通票')
headcloth(1, (30, 110, 100), (230, 150, 40), '雾峰雪茶', '一杯回暖')
headcloth(2, (150, 40, 44), (40, 90, 150), '复兴储蓄', '零钱存车费')
mag('mag_a_0', 400, 480, (30, 60, 100), (255, 240, 210), (230, 150, 40), '沿线游', '复兴 · 旅途', 'ring')
mag('mag_a_1', 400, 480, (240, 232, 214), (40, 40, 60), (190, 50, 44), '车站美食', '复兴 · 站台', 'tri')
mag('mag_a_2', 400, 480, (40, 110, 110), (255, 255, 255), (250, 214, 90), '温泉特辑', '复兴 · 旅途', 'ring')
mag('mag_b_0', 280, 440, (250, 214, 90), (40, 30, 20), (190, 50, 44), '时刻表', '旅客须知', 'tri')
mag('mag_b_1', 280, 440, (232, 76, 64), (255, 250, 235), (40, 44, 100), '周游券', '特价优惠', 'ring')
mag('mag_b_2', 280, 440, (70, 150, 210), (255, 255, 255), (255, 214, 90), '联运', '换乘指南', 'tri')
print('plates ok')
