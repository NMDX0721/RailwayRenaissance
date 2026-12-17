"""Generate the 4 x 4 Chinese print atlas for H01. Requires Pillow and locally installed Chinese fonts.
Usage: python tools/world_assets/build_wufeng_li_print.py OUT_DIR
The .png files are written to OUT_DIR, never installed automatically.
"""
import argparse
from PIL import Image, ImageDraw, ImageFont, ImageFilter, ImageCms
from pathlib import Path
from random import Random
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('out_dir', type=Path)
out_dir = parser.parse_args().out_dir
out_dir.mkdir(parents=True, exist_ok=True)
r=Random(2076)
fontdir=Path(r'C:\Windows\Fonts')


def f(size, file='simkai.ttf'): return ImageFont.truetype(str(fontdir/file), size)


def label(d, xy, text, size, col, anchor='mm', face='simkai.ttf', stroke=0):
    d.text(xy, text, font=f(size, face), fill=col, anchor=anchor, stroke_width=stroke, stroke_fill=col)


def aged(im, amount=12, marks=110, hue=(120, 72, 40)):
    p=Image.new('L', im.size)
    p.putdata([r.randint(0, 35) for _ in range(im.width*im.height)])
    p=p.filter(ImageFilter.GaussianBlur(.58))
    fx=Image.new('RGB', im.size, hue)
    im=Image.composite(fx, im, p.point(lambda x:int(x*amount/12)))
    o=Image.new('RGBA', im.size)
    d=ImageDraw.Draw(o)
    w, h=im.size
    for i in range(marks):
        x, y=r.randrange(w), r.randrange(h)
        z=r.randrange(1, max(2, min(w, h)//28))
        dx=z*r.choice([1, 1, 3])
        d.ellipse((x, y, x+dx, y+z), fill=(*hue, r.randint(5, 53)))
    for i in range(25):
        x, y=r.randrange(w), r.randrange(h)
        d.line((x, y, x+r.randint(3, 40), y+r.randrange(-2, 3)), fill=(235, 205, 148, r.randint(10, 75)))
    return Image.alpha_composite(im.convert('RGBA'), o).convert('RGB')


def sign(txt, vert=False):
    w, h=(256, 1024) if vert else (1024, 256)
    im=Image.new('RGB', (w, h), (165, 55, 42))
    d=ImageDraw.Draw(im)
    d.rectangle((10, 10, w-11, h-11), outline=(107, 44, 34), width=5)
    d.rectangle((19, 19, w-20, h-20), outline=(199, 119, 82), width=3)
    for i, c in enumerate(txt):
        label(d, (w/2+(0 if vert else (i-1.5)*223), h/2+((i-1.5)*223 if vert else r.randint(-5, 5))), c, 193, (43, 31, 25), face='STKAITI.TTF', stroke=2)
    for x, y in [(29, 29), (w-29, 29), (29, h-29), (w-29, h-29)]:
        d.ellipse((x-5, y-5, x+5, y+5), fill=(72, 46, 35))
    return aged(im, 16, 220)


def grid(d, x, y, w, h, cols, rows, line):
    for i in range(cols+1): d.line((x+i*w/cols, y, x+i*w/cols, y+h), fill=line, width=1)
    for i in range(rows+1): d.line((x, y+i*h/rows, x+w, y+i*h/rows), fill=line, width=1)


def trike(d, x, y, s, col):
    q=lambda a, b:(x+a*s, y+b*s)
    def rect(a, b, c, e, fill): d.rectangle((*q(a, b), *q(c, e)), fill=fill)
    def wheel(a, b, z):
        d.ellipse((*q(a-z, b-z), *q(a+z, b+z)), fill=(43, 37, 29), outline=(82, 55, 38), width=max(1, int(s*2)))
        d.ellipse((*q(a-z*.56, b-z*.56), *q(a+z*.56, b+z*.56)), fill=(195, 157, 110))
    wheel(18, 51, 13)
    wheel(102, 51, 12)
    for a, b in (((18, 51), (35, 22)), ((36, 20), (50, 45)), ((18, 51), (102, 51)), ((27, 20), (39, 20))): d.line((*q(*a), *q(*b)), fill=(82, 56, 37), width=max(2, int(s*3)))
    rect(43, 34, 53, 43, (55, 42, 34))
    rect(54, 25, 121, 46, col)
    rect(53, 18, 57, 46, (104, 61, 42))
    for i in (31, 38): d.line((*q(57, i), *q(120, i)), fill=(223, 138, 82), width=max(1, int(s)))


def loco(d, x, y, s):
    c=(76, 67, 51)
    q=lambda a, b:(x+a*s, y+b*s)
    d.rectangle((*q(13, 31), *q(129, 47)), fill=c)
    d.rectangle((*q(85, 18), *q(120, 40)), fill=c)
    d.rectangle((*q(79, 16), *q(125, 20)), fill=c)
    d.rounded_rectangle((*q(20, 22), *q(88, 39)), radius=max(1, int(7*s)), fill=c)
    d.rectangle((*q(27, 13), *q(36, 23)), fill=c)
    d.rectangle((*q(23, 12), *q(40, 16)), fill=c)
    d.rectangle((*q(99, 22), *q(111, 30)), fill=(199, 163, 101))
    for x0 in (30, 56, 82, 110): d.ellipse((*q(x0-8, 41), *q(x0+8, 57)), fill=c, outline=(180, 149, 94), width=max(1, int(s)))
    d.line((*q(3, 59), *q(146, 59)), fill=c, width=max(1, int(2*s)))


def newspaper(title):
    im=Image.new('RGB', (512, 570), (188, 151, 102))
    d=ImageDraw.Draw(im)
    ink=(74, 59, 42)
    label(d, (256, 48), title, 57, ink, face='simsun.ttc', stroke=1)
    d.line((18, 89, 493, 89), fill=ink, width=3)
    label(d, (256, 106), '地方通讯　　生产与生活　　第二版', 16, ink, face='simfang.ttf')
    chars='山间铁路恢复检修茶园乡村道路维修村民合作春季通车收茶农具天气城区'
    for j in range(4):
        xx=19+j*122
        for k in range(26):
            if j==1 and 4<k<12: continue
            label(d, (xx, 130+16*k), ''.join(r.choice(chars) for _ in range(8)), 15, (83+r.randrange(19), 65, 47), anchor='lt', face='simfang.ttf')
    d.rectangle((142, 204, 246, 318), fill=(119, 98, 69))
    d.polygon([(144, 289), (182, 235), (206, 261), (225, 218), (245, 267), (245, 317), (144, 317)], fill=(161, 134, 91))
    return aged(im, 18, 230)


def calendar():
    im=Image.new('RGB', (420, 550), (188, 141, 75))
    d=ImageDraw.Draw(im)
    d.rectangle((16, 16, 403, 338), fill=(172, 88, 45), outline=(119, 67, 37), width=4)
    d.ellipse((59, 110, 138, 187), fill=(229, 174, 109))
    d.polygon([(17, 244), (135, 151), (202, 213), (254, 155), (399, 243), (399, 315), (18, 315)], fill=(112, 112, 76))
    d.polygon([(18, 285), (125, 261), (223, 276), (397, 261), (397, 333), (18, 333)], fill=(191, 136, 76))
    trike(d, 96, 185, 1.65, (141, 56, 38))
    label(d, (210, 52), '农用三轮', 36, (235, 196, 134), face='simkai.ttf')
    grid(d, 25, 377, 368, 144, 7, 5, (106, 73, 53))
    for i in range(30): label(d, (51+(i%7)*52.5, 392+(i//7)*28.8), str(i+1), 15, (91, 57, 44), face='simsun.ttc')
    return aged(im, 15, 160)


def schedule():
    im=Image.new('RGB', (750, 500), (190, 151, 91))
    d=ImageDraw.Draw(im)
    ink=(78, 62, 46)
    d.rectangle((10, 10, 739, 489), outline=ink, width=3)
    loco(d, 377, 23, 2.15)
    label(d, (192, 91), '列车时刻表', 52, ink, face='simsun.ttc', stroke=1)
    grid(d, 29, 168, 693, 294, 9, 11, ink)
    for y in range(10):
        for x in range(9):
            label(d, (67+x*77, 181+y*26.7), ('雾峰' if x==1 else f'{(6+y+x)//1:02d}:{(8+y*7+x*3)%60:02d}'), 13, ink, face='simfang.ttf')
    return aged(im, 16, 285)


def photo():
    im=Image.new('RGB', (650, 500), (142, 115, 79))
    d=ImageDraw.Draw(im)
    d.rectangle((14, 14, 635, 485), outline=(180, 148, 101), width=14)
    d.polygon([(29, 277), (104, 208), (164, 245), (266, 179), (357, 247), (422, 222), (623, 285), (623, 450), (29, 450)], fill=(115, 95, 66))
    loco(d, 26, 276, 2.8)
    for x in (415, 486, 538):
        d.ellipse((x-15, 209, x+15, 241), fill=(75, 65, 51))
        d.polygon([(x-21, 242), (x+20, 242), (x+27, 321), (x+12, 383), (x-13, 383), (x-21, 333)], fill=(77, 68, 52))
    return aged(im.filter(ImageFilter.GaussianBlur(2.4)), 21, 280)


def slate():
    im=Image.new('RGB', (700, 500), (59, 63, 54))
    d=ImageDraw.Draw(im)
    d.rectangle((9, 9, 690, 490), outline=(108, 74, 49), width=16)
    for i, l in enumerate(['三轮　后轮轴', '补胎　旧内胎', '链条　车闸', '留件：螺帽、垫片']): label(d, (67, 86+i*74), l, 38, (174, 168, 146), anchor='lt')
    for j in range(60):
        x, y=r.randrange(35, 650), r.randrange(43, 460)
        d.line((x, y, x+r.randrange(4, 55), y+r.randrange(-7, 6)), fill=r.choice([(89, 91, 79), (108, 108, 94), (123, 123, 108)]))
    return aged(im, 12, 230, (80, 70, 55))


def plate(col, ink, text):
    im=Image.new('RGB', (720, 224), col)
    d=ImageDraw.Draw(im)
    d.rounded_rectangle((12, 12, 707, 211), radius=25, outline=ink, width=5)
    label(d, (360, 111), text, 103, ink, face='msyhbd.ttc')
    for x in (44, 673): d.ellipse((x-6, 23, x+6, 35), fill=(91, 62, 43))
    return aged(im, 20, 170)


def radio():
    im=Image.new('RGB', (720, 400), (72, 48, 38))
    d=ImageDraw.Draw(im)
    d.rounded_rectangle((8, 9, 711, 390), radius=22, fill=(51, 42, 35), outline=(161, 116, 73), width=12)
    d.rectangle((47, 50, 666, 139), fill=(97, 76, 51), outline=(181, 132, 78), width=4)
    for x in range(64, 654, 14): d.line((x, 114 if x%3 else 101, x, 127), fill=(210, 174, 114), width=2)
    for i, t in enumerate(['54', '70', '90', '110', '130', '160']): label(d, (80+104*i, 83), t, 23, (210, 174, 114), face='simsun.ttc')
    d.line((387, 64, 387, 127), fill=(224, 112, 52), width=4)
    for y in range(173, 359, 13): d.line((45, y, 526, y), fill=(132, 92, 61), width=4)
    for y in (221, 316): d.ellipse((569, y-34, 637, y+34), fill=(156, 127, 89), outline=(190, 151, 105), width=5)
    return aged(im, 14, 150)


def cloth():
    im=Image.new('RGB', (512, 512), (190, 169, 127))
    d=ImageDraw.Draw(im)
    for y in range(-40, 552, 72):
        for x in range(-46, 555, 84):
            X=x+(32 if y%144 else 0)+r.randint(-9, 9)
            Y=y+r.randint(-7, 7)
            d.arc((X-34, Y-27, X+25, Y+35), 65, 280, fill=(103, 111, 75), width=4)
            for dx, dy in [(15, -6), (-16, 12), (5, 19)]: d.ellipse((X+dx-8, Y+dy-4, X+dx+8, Y+dy+4), fill=(107, 116, 75))
            for dx, dy in [(-8, -2), (7, -2), (1, -9), (0, 7)]: d.ellipse((X+dx-8, Y+dy-6, X+dx+8, Y+dy+6), fill=(151, 83, 71))
            d.ellipse((X-4, Y-3, X+4, Y+4), fill=(188, 135, 77))
    return aged(im, 10, 210)
cells=[sign('老李修车'), sign('修车补胎', True), sign('农机三轮', True), newspaper('雾峰通讯'), newspaper('山乡纪事'), calendar(), schedule(), photo(), slate(), plate((62, 94, 112), (192, 179, 142), '鄂 E · 076'), plate((164, 121, 53), (66, 54, 42), '雾峰 · 03'), radio(), cloth(), newspaper('茶山晚报'), slate(), Image.new('RGB', (512, 512), (145, 116, 82))]
atlas=Image.new('RGB', (2048, 2048))
for i, im in enumerate(cells): atlas.paste(im.resize((512, 512), Image.Resampling.LANCZOS), ((i%4)*512, (i//4)*512))
out=out_dir/'Li_Print.png'
atlas.save(out, icc_profile=ImageCms.ImageCmsProfile(ImageCms.createProfile('sRGB')).tobytes())
atlas.resize((768, 768), Image.Resampling.LANCZOS).save(out.with_name('Li_Print_QA.png'))
print(out, atlas.size, out.stat().st_size)
