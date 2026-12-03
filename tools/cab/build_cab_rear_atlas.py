"""Printed faces for the rear half of the driver cab (tools/cab/build_cab_rear.py reads cab_rear_atlas.json).
One atlas PNG (Assets/Textures/Cab/CabRear_Atlas.png) holds every engraved/printed face: switch-panel label tags, comm unit,
ATC display, monitor screens, door number, fire sign, desk label tags, voltmeter dial, digital strip.
Run with system python:  python tools/cab/build_cab_rear_atlas.py
"""
import json
import math
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'Assets/Textures/Cab/CabRear_Atlas.png'
JS = ROOT / 'tools/cab/cab_rear_atlas.json'
D = 2000                 # px per metre
AW, AH = 4096, 2560
JP = 'C:/Windows/Fonts/simhei.ttf'
JPM = 'C:/Windows/Fonts/simhei.ttf'
MONO = 'C:/Windows/Fonts/consolab.ttf'


def F(path, px):
    return ImageFont.truetype(path, int(px))


def px(m):
    return int(round(m * D))


FACES = {}   # name -> (w_m, h_m, painter)


def face(name, w, h):
    def deco(fn):
        FACES[name] = (w, h, fn)
        return fn
    return deco


def centered(d, text, cx, cy, font, fill):
    b = d.textbbox((0, 0), text, font=font)
    d.text((cx - (b[0] + b[2]) / 2, cy - (b[1] + b[3]) / 2), text, font=font, fill=fill)


def tag(d, cx, cy, w, h, text, fnt=None, bg=(238, 238, 232), fg=(20, 20, 20)):
    d.rectangle((cx - w / 2, cy - h / 2, cx + w / 2, cy + h / 2), fill=bg, outline=(40, 40, 40), width=2)
    centered(d, text, cx, cy, fnt or F(JP, h * .56), fg)


ROWS = [["室内灯", "标识灯", "电源", "前照灯", "仪表灯"],
        ["制动", "紧急", "暖风", "空调", "关门"],
        ["联络", "排障", "鸣笛", "备用", "试验"]]
COLS = [.080 + .115 * i for i in range(5)]
TAG_Y = [.055, .180, .305]
TOG_Y = [.130, .255, .380]
LAMP_Y = .462
LAMPS = [("运行", (40, 170, 70)), ("紧急", (200, 40, 36)), ("关门", (40, 170, 70)), ("故障", (230, 160, 30)), ("电源", (40, 170, 70))]


@face('switch', .62, .56)
def _(d, w, h):
    d.rectangle((0, 0, w, h), fill=(196, 199, 201))
    d.rectangle((3, 3, w - 4, h - 4), outline=(150, 153, 156), width=3)
    for r in range(3):
        for c in range(5):
            tag(d, px(COLS[c]), px(TAG_Y[r]), px(.098), px(.040), ROWS[r][c])
            # printed engraving: 开 above, 关 below the lever
            f = F(JPM, px(.017))
            centered(d, "开", px(COLS[c] - .045), px(TOG_Y[r] - .020), f, (30, 30, 30))
            centered(d, "关", px(COLS[c] - .045), px(TOG_Y[r] + .020), f, (30, 30, 30))
    for i, (t, col) in enumerate(LAMPS):
        tag(d, px(COLS[i]), px(LAMP_Y + .050), px(.098), px(.030), t, F(JP, px(.017)))
    d.rectangle((px(.05), px(.530), px(.57), px(.540)), fill=(160, 163, 166))
    # engraved group lines and side captions (照明 / 行车 / 通信), screw heads, indicator rings
    for y in (.108 - .060, .108 + .067, .108 + .192, .108 + .317):
        d.line((px(.020), px(y + .003), px(.600), px(y + .003)), fill=(168, 171, 174), width=2)
    for i, cap in enumerate(["照明", "行车", "通信"]):
        centered(d, cap, px(.600), px(TOG_Y[i] + .000), F(JPM, px(.013)), (70, 72, 76))
    for sx in (.022, .598):
        for sy in (.022, .538):
            d.ellipse((px(sx) - 6, px(sy) - 6, px(sx) + 6, px(sy) + 6), fill=(150, 153, 156), outline=(110, 112, 114), width=2)
            d.line((px(sx) - 4, px(sy), px(sx) + 4, px(sy)), fill=(90, 92, 96), width=2)
    for i in range(5):
        cx, cy = px(COLS[i]), px(LAMP_Y)
        d.ellipse((cx - 30, cy - 30, cx + 30, cy + 30), outline=(120, 123, 126), width=4)


@face('comm', .30, .20)
def _(d, w, h):
    d.rectangle((0, 0, w, h), fill=(222, 212, 184))
    d.rectangle((3, 3, w - 4, h - 4), outline=(160, 150, 124), width=3)
    tag(d, w / 2, px(.030), px(.20), px(.036), "乘务员联络装置")
    for i, t in enumerate(["驾驶室", "客室"]):
        tag(d, px(.075 + .15 * i), px(.168), px(.11), px(.030), t, F(JP, px(.018)))
    for i, (t, col) in enumerate([("呼叫", (200, 40, 36)), ("通话", (40, 170, 70)), ("故障", (230, 160, 30))]):
        cx = px(.075 + .075 * i)
        tag(d, cx, px(.100), px(.062), px(.024), t, F(JP, px(.014)))


@face('drive', .18, .12)
def _(d, w, h):
    d.rectangle((0, 0, w, h), fill=(58, 60, 62))
    d.rectangle((3, 3, w - 4, h - 4), outline=(100, 102, 104), width=3)
    for i, t in enumerate(["运行", "ATC", "扉"]):
        tag(d, px(.03 + .06 * i), px(.092), px(.048), px(.020), t, F(JP, px(.012)), bg=(220, 220, 214))
    tag(d, w / 2, px(.016), px(.12), px(.020), "司机台 小盘", F(JP, px(.012)), bg=(220, 220, 214))


@face('atc', .24, .14)
def _(d, w, h):
    d.rectangle((0, 0, w, h), fill=(4, 10, 14))
    cx, cy, R = px(.075), px(.085), px(.058)
    d.arc((cx - R, cy - R, cx + R, cy + R), 150, 390, fill=(90, 220, 235), width=5)
    for k in range(13):
        a = math.radians(150 + k * 20)
        l = R * (.82 if k % 2 == 0 else .9)
        d.line((cx + R * math.cos(a), cy + R * math.sin(a), cx + l * math.cos(a), cy + l * math.sin(a)), fill=(90, 220, 235), width=3)
    a = math.radians(150 + 7.4 * 20)
    d.line((cx, cy, cx + R * .86 * math.cos(a), cy + R * .86 * math.sin(a)), fill=(255, 190, 40), width=7)
    d.ellipse((cx - 8, cy - 8, cx + 8, cy + 8), fill=(255, 190, 40))
    d.arc((cx - R * .7, cy - R * .7, cx + R * .7, cy + R * .7), 150, 150 + 7.4 * 20, fill=(60, 200, 90), width=8)
    centered(d, "068", cx, cy + px(.030), F(MONO, px(.030)), (240, 240, 240))
    centered(d, "km/h", cx, cy + px(.049), F(MONO, px(.011)), (150, 190, 200))
    x0 = px(.148)
    d.text((x0, px(.012)), "ATC", font=F(JP, px(.020)), fill=(90, 220, 235))
    d.text((x0 + px(.040), px(.012)), "运行中", font=F(JP, px(.020)), fill=(60, 200, 90))
    d.rectangle((x0, px(.040), px(.230), px(.066)), outline=(90, 220, 235), width=2)
    d.text((x0 + 6, px(.042)), "目标", font=F(JP, px(.014)), fill=(150, 190, 200))
    d.text((x0 + px(.040), px(.039)), "045", font=F(MONO, px(.024)), fill=(255, 190, 40))
    d.rectangle((x0, px(.074), px(.230), px(.100)), outline=(90, 220, 235), width=2)
    d.text((x0 + 6, px(.076)), "距离", font=F(JP, px(.014)), fill=(150, 190, 200))
    d.text((x0 + px(.034), px(.073)), "0450", font=F(MONO, px(.024)), fill=(240, 240, 240))
    for i in range(8):
        d.rectangle((x0 + i * px(.0105), px(.112), x0 + i * px(.0105) + px(.008), px(.128)), fill=(60, 200, 90) if i < 5 else (30, 60, 50))


@face('rearview', .20, .13)
def _(d, w, h):
    d.rectangle((0, 0, w, h), fill=(40, 48, 56))
    # a corridor in perspective: the saloon seen through the rear camera
    d.polygon([(0, 0), (w, 0), (w * .62, h * .36), (w * .38, h * .36)], fill=(120, 128, 134))
    d.polygon([(0, h), (w, h), (w * .62, h * .62), (w * .38, h * .62)], fill=(70, 50, 48))
    d.polygon([(0, 0), (w * .38, h * .36), (w * .38, h * .62), (0, h)], fill=(70, 120, 130))
    d.polygon([(w, 0), (w * .62, h * .36), (w * .62, h * .62), (w, h)], fill=(70, 120, 130))
    d.rectangle((w * .38, h * .36, w * .62, h * .62), fill=(210, 214, 220))
    d.text((px(.006), px(.004)), "后方", font=F(JP, px(.014)), fill=(240, 240, 120))


def monitor(d, w, h, title):
    d.rectangle((0, 0, w, h), fill=(8, 14, 20))
    d.text((px(.006), px(.004)), title, font=F(JP, px(.013)), fill=(120, 220, 235))
    tw, th = (w - px(.018)) // 2, (h - px(.034)) // 2
    for i in range(4):
        x = px(.006) + (i % 2) * (tw + px(.006)); y = px(.024) + (i // 2) * (th + px(.004))
        d.rectangle((x, y, x + tw, y + th), fill=(30 + 10 * i, 50, 60 + 8 * i), outline=(90, 140, 150), width=2)
        d.text((x + 4, y + 2), "CAM%d" % (i + 1), font=F(MONO, px(.010)), fill=(220, 220, 220))


@face('monA', .18, .115)
def _(d, w, h):
    monitor(d, w, h, "客室监视")


@face('monB', .18, .115)
def _(d, w, h):
    monitor(d, w, h, "车侧监视")


@face('doortwo', .06, .06)
def _(d, w, h):
    d.rectangle((0, 0, w, h), fill=(236, 236, 230))
    d.rectangle((6, 6, w - 7, h - 7), outline=(30, 40, 80), width=5)
    centered(d, "2", w / 2, h / 2, F(JP, h * .72), (20, 30, 70))


@face('fire', .14, .15)
def _(d, w, h):
    d.rectangle((0, 0, w, h), fill=(236, 236, 230))
    d.rectangle((0, 0, w, px(.040)), fill=(196, 34, 30))
    centered(d, "灭火器", w / 2, px(.020), F(JP, px(.030)), (255, 255, 255))
    # pictogram: extinguisher with a flame
    cx = w / 2
    d.rounded_rectangle((cx - px(.020), px(.070), cx + px(.020), px(.125)), radius=px(.012), fill=(196, 34, 30))
    d.rectangle((cx - px(.008), px(.058), cx + px(.008), px(.072)), fill=(30, 30, 30))
    d.line((cx + px(.006), px(.062), cx + px(.040), px(.078)), fill=(30, 30, 30), width=6)
    d.polygon([(px(.095), px(.125)), (px(.108), px(.095)), (px(.118), px(.108)), (px(.124), px(.085)), (px(.132), px(.125))], fill=(230, 110, 20))
    d.text((px(.012), px(.132)), "FIRE EXTINGUISHER", font=F(MONO, px(.010)), fill=(30, 30, 30))


@face('cabtagA', .16, .035)
def _(d, w, h):
    tag(d, w / 2, h / 2, w - 6, h - 6, "司机台 机器箱  No.1", F(JP, px(.018)))


@face('cabtagB', .16, .035)
def _(d, w, h):
    tag(d, w / 2, h / 2, w - 6, h - 6, "床下设备  注意通风", F(JP, px(.018)))


@face('eltags', .264, .026)
def _(d, w, h):
    d.rectangle((0, 0, w, h), fill=(30, 74, 52))
    for i, t in enumerate(["ATC", "制动", "电源", "照明", "联络"]):
        cx = px(.026 + .052 * i)
        tag(d, cx, h / 2, px(.046), h - 6, t, F(JP, px(.015)))


@face('digital', .12, .032)
def _(d, w, h):
    d.rectangle((0, 0, w, h), fill=(8, 6, 6))
    d.text((px(.006), px(.003)), "0 4 5 0", font=F(MONO, px(.026)), fill=(255, 60, 40))
    d.text((px(.088), px(.012)), "km/h", font=F(MONO, px(.010)), fill=(150, 60, 50))


@face('volt', .08, .08)
def _(d, w, h):
    d.rectangle((0, 0, w, h), fill=(230, 226, 210))
    cx, cy, R = w / 2, h * .56, w * .40
    d.arc((cx - R, cy - R, cx + R, cy + R), 200, 340, fill=(20, 20, 20), width=4)
    for k in range(11):
        a = math.radians(200 + k * 14)
        l = R * (.80 if k % 5 == 0 else .90)
        d.line((cx + R * math.cos(a), cy + R * math.sin(a), cx + l * math.cos(a), cy + l * math.sin(a)), fill=(20, 20, 20), width=3)
    d.arc((cx - R, cy - R, cx + R, cy + R), 320, 340, fill=(200, 40, 36), width=7)
    a = math.radians(200 + 6.2 * 14)
    d.line((cx, cy, cx + R * .86 * math.cos(a), cy + R * .86 * math.sin(a)), fill=(20, 20, 20), width=4)
    centered(d, "电压计", cx, h * .80, F(JP, w * .13), (20, 20, 20))
    centered(d, "V", cx, h * .30, F(MONO, w * .14), (20, 20, 20))


@face('lever', .10, .04)
def _(d, w, h):
    tag(d, w / 2, h / 2, w - 6, h - 6, "ATC 开关", F(JP, px(.014)))


def main():
    atlas = Image.new('RGB', (AW, AH), (128, 128, 128))
    meta = {}
    x = y = rowh = 0
    pad = 6
    for name, (wm, hm, fn) in FACES.items():
        w, h = px(wm), px(hm)
        if x + w + pad > AW:
            x, y, rowh = 0, y + rowh + pad, 0
        img = Image.new('RGB', (w, h), (255, 255, 255))
        d = ImageDraw.Draw(img)
        fn(d, w, h)
        atlas.paste(img, (x, y))
        meta[name] = dict(u0=x / AW, u1=(x + w) / AW, v0=1 - (y + h) / AH, v1=1 - y / AH, w=wm, h=hm)
        x += w + pad
        rowh = max(rowh, h)
    assert y + rowh <= AH, 'atlas overflow'
    OUT.parent.mkdir(parents=True, exist_ok=True)
    atlas.save(OUT)
    JS.write_text(json.dumps(meta, indent=1), encoding='utf-8')
    print('atlas', OUT, 'rows used to y=', y + rowh, 'of', AH)


main()
