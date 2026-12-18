# Plot the section segment files (system python + Pillow). usage: python c1_plot.py segdir pngdir
import sys, os, glob, json, numpy as np
from PIL import Image, ImageDraw, ImageFont
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.modules.setdefault('c1_common', type(sys)('c1_common'))
COLORS = {'skin': (150, 110, 90), 'cav': (170, 25, 40), 'tongue': (225, 90, 150), 'teeth_u': (0, 0, 0), 'teeth_l': (110, 110, 110),
          'gum_u': (235, 120, 40), 'gum_l': (175, 140, 0), 'p_vest': (20, 110, 220), 'p_palate': (10, 140, 80), 'p_soft': (110, 190, 40),
          'p_tongue': (120, 50, 220), 'p_floor': (0, 160, 175), 'p_oroph': (70, 70, 190)}
NAMES = {'skin': 'skin + perioral lining', 'cav': 'original oral bag', 'tongue': 'original tongue', 'teeth_u': 'upper teeth', 'teeth_l': 'lower teeth',
         'gum_u': 'upper gum', 'gum_l': 'lower gum', 'p_vest': 'PROXY vestibule/cheek', 'p_palate': 'PROXY hard palate', 'p_soft': 'PROXY soft palate',
         'p_tongue': 'PROXY tongue', 'p_floor': 'PROXY mouth floor', 'p_oroph': 'PROXY oropharynx port'}
Z0 = 1.4843
src, dst = sys.argv[1], sys.argv[2]
os.makedirs(dst, exist_ok=True)
planes = json.load(open(os.path.join(src, 'planes.json')))
try:
    FONT = ImageFont.truetype('arial.ttf', 26)
except OSError:
    FONT = ImageFont.load_default()
W, H, PX = 1400, 1050, 17.0        # px per mm
for f in sorted(glob.glob(os.path.join(src, '*.npz'))):
    nm = os.path.basename(f)[:-4]
    plane = next(p for p in planes if '_' + p + '_' in '_' + nm + '_')
    ax = 'xyz'.index(planes[plane]['axis'])
    # view axes (horizontal, vertical) in mm
    if ax == 0:
        conv = lambda p: (p[1] * 1000 + 57, (p[2] - Z0) * 1000)
        lab = 'sagittal: left = front (-Y), up = +Z'
    elif ax == 1:
        conv = lambda p: (p[0] * 1000, (p[2] - Z0) * 1000)
        lab = 'coronal, seen from the front: left = character right (-X)'
    else:
        conv = lambda p: (p[0] * 1000, -(p[1] * 1000 + 58))
        lab = 'transverse, from above: bottom = back (+Y)... top = front'
        conv = lambda p: (p[0] * 1000, -(p[1] * 1000 + 58))
    im = Image.new('RGB', (W, H), (255, 255, 255))
    d = ImageDraw.Draw(im)
    to = lambda p: (W / 2 + conv(p)[0] * PX, H / 2 - conv(p)[1] * PX)
    data = np.load(f)
    used = []
    for k in COLORS:
        if k not in data.files or len(data[k]) == 0:
            continue
        used.append(k)
        width = 4 if k.startswith('p_') or k.startswith('teeth') else 3
        for a, b in data[k]:
            d.line([to(a), to(b)], fill=COLORS[k], width=width)
    d.text((16, 10), f'{nm}   plane {planes[plane]["axis"]} = {planes[plane]["value_mm"]} mm   (surface ∩ plane only, no caps)', fill=(0, 0, 0), font=FONT)
    d.text((16, 44), lab.replace('bottom = back (+Y)... top = front', 'top = back (+Y), bottom = front' if False else 'bottom = back (+Y)'), fill=(80, 80, 80), font=FONT)
    for i, k in enumerate(used):
        d.line([(16, 100 + i * 32), (60, 100 + i * 32)], fill=COLORS[k], width=6)
        d.text((70, 86 + i * 32), NAMES[k], fill=(0, 0, 0), font=FONT)
    d.line([(W - 220, H - 40), (W - 220 + 10 * PX, H - 40)], fill=(0, 0, 0), width=5)
    d.text((W - 220, H - 78), '10 mm', fill=(0, 0, 0), font=FONT)
    im.save(os.path.join(dst, nm + '.png'))
print('plotted', len(glob.glob(os.path.join(src, '*.npz'))))
