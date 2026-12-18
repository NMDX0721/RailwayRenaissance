# Mask colouring and anomaly location plots (system python + Pillow). usage: python c1_figures.py
import json, glob, os, numpy as np
from PIL import Image, ImageDraw
ROOT = 'docs/for-ai/r8_c1'
os.makedirs(ROOT + '/masks', exist_ok=True)
os.makedirs(ROOT + '/anomalies', exist_ok=True)
PAL = {0: (255, 255, 255), 1: (205, 180, 165), 2: (255, 0, 255), 3: (120, 20, 30), 4: (235, 110, 160), 5: (245, 140, 60), 6: (180, 145, 20), 7: (0, 255, 255)}
for f in sorted(glob.glob('Library/SuiyueWork/c1/vis/*.npz')):
    ids = np.load(f)['id']
    img = np.zeros(ids.shape + (3,), np.uint8)
    for k in np.unique(ids):
        if k >= 11:                                   # one colour per tooth: hue by position, upper blue-green / lower grey-violet
            q, n = divmod(int(k), 10)
            c = (30 + n * 28, 90 + n * 20, 220 - n * 18) if q <= 2 else (90 + n * 20, 90, 150 + n * 12)
        else:
            c = PAL[int(k)]
        img[ids == k] = c
    Image.fromarray(img).save(f'{ROOT}/masks/{os.path.basename(f)[:-4]}.png')
Z0 = 1484.3
for st in ('Baseline', 'Vestibule', 'Full'):
    ev = json.load(open(f'{ROOT}/data/evidence_{st}.json'))
    for lv, pts in ev.items():
        im = Image.new('RGB', (1400, 620), 'white')
        d = ImageDraw.Draw(im)
        d.text((10, 8), f'{st} A{lv}: residual illegal penetration points (junction-forced ones excluded), {len(pts)} points shown', fill=(0, 0, 0))
        d.text((10, 590), 'left: front view (x, z)   right: side view (y, z); grid 10 mm; origin cross at midline / occlusal plane', fill=(0, 0, 0))
        for ox, ax, off in ((350, 0, 0), (1050, 1, 57)):
            for g in range(-30, 31, 10):
                d.line([(ox + g * 10, 40), (ox + g * 10, 580)], fill=(225, 225, 225))
            for g in range(-20, 31, 10):
                d.line([(ox - 320, 310 - g * 10), (ox + 320, 310 - g * 10)], fill=(225, 225, 225))
            d.line([(ox - 8, 310), (ox + 8, 310)], fill=(0, 0, 0))
            d.line([(ox, 302), (ox, 318)], fill=(0, 0, 0))
            for part, against, p in pts:
                u = p[ax] + off
                x, y = ox + u * 10, 310 - (p[2] - Z0) * 10
                c = (30, 90, 220) if 'teeth' in against else (230, 120, 30) if 'gum' in against else (220, 0, 0)
                d.ellipse([x - 2, y - 2, x + 2, y + 2], fill=c)
        d.text((1150, 8), 'blue: vs teeth  orange: vs gum', fill=(0, 0, 0))
        im.save(f'{ROOT}/anomalies/{st}_A{int(lv):03d}.png')
print('masks', len(glob.glob(ROOT + '/masks/*.png')), 'anomaly plots', len(glob.glob(ROOT + '/anomalies/*.png')))
for f in glob.glob(ROOT + '/internal/*.png') + glob.glob(ROOT + '/unity/*.png'):      # lossless recompression, pixels unchanged
    Image.open(f).convert('RGB').save(f, optimize=True)
print('recompressed')
