# R8-L1 figures (system python + Pillow). usage: python c41_plot.py segdir outdir
import sys, os, glob, numpy as np
from PIL import Image, ImageDraw, ImageFont
seg, out = sys.argv[1:3]
os.makedirs(out, exist_ok=True)
Z0 = 1.4843
try:
    F = ImageFont.truetype('arial.ttf', 22)
except OSError:
    F = ImageFont.load_default()
COL = {'teeth_u': (0, 0, 0), 'teeth_l': (110, 110, 110), 'gum_u': (235, 120, 40), 'gum_l': (175, 140, 0), 'skin_A3': (170, 130, 110), 'skin_L1': (200, 0, 0), 'cav_old_bag_A3': (160, 160, 255), 'strip': (20, 110, 220)}
NAME = {'teeth_u': 'upper teeth', 'teeth_l': 'lower teeth', 'gum_u': 'upper gum', 'gum_l': 'lower gum', 'skin_A3': 'A3 skin (frozen)', 'skin_L1': 'L1 repaired skin', 'cav_old_bag_A3': 'old oral bag', 'strip': 'lining test strip'}
PX = 50.0
for f in sorted(glob.glob(os.path.join(seg, 'sec_*.npz'))):
    d = np.load(f)
    nm = os.path.basename(f)[:-4]
    W, H = 1400, 900
    im = Image.new('RGB', (W, H), (255, 255, 255))
    dr = ImageDraw.Draw(im)
    pts = np.vstack([d['ring_A3'], d['ring_L1']]) if len(d['ring_A3']) else np.array([[0, -0.07, Z0]])
    cy, cz = pts[:, 1].mean() * 1000, (pts[:, 2].mean() - Z0) * 1000
    to = lambda p: (W / 2 - (p[1] * 1000 - cy) * PX, H / 2 - (p[2] * 1000 - Z0 * 1000 - cz) * PX)
    used = []
    for k in ('cav_old_bag_A3', 'teeth_u', 'teeth_l', 'gum_u', 'gum_l', 'skin_A3', 'skin_L1', 'strip'):
        if len(d[k]):
            used.append(k)
            for a, b in d[k]:
                dr.line([to(a), to(b)], fill=COL[k], width=6 if k == 'skin_A3' else 3)
    for k, c in (('ring_A3', (255, 0, 255)), ('ring_L1', (0, 160, 0))):
        for p in d[k]:
            x, y = to(p)
            dr.ellipse([x - 7, y - 7, x + 7, y + 7], outline=c, width=3)
    dr.text((16, 10), nm + '  (surface ∩ plane, no caps)  magenta ring = A3 lip ring, green ring = L1 ring', fill=(0, 0, 0), font=F)
    dr.text((16, 40), 'left = front (-Y), up = +Z; 18 mm x 12 mm window', fill=(80, 80, 80), font=F)
    for i, k in enumerate(used):
        dr.line([(16, 90 + i * 30), (60, 90 + i * 30)], fill=COL[k], width=6)
        dr.text((70, 78 + i * 30), NAME[k], fill=(0, 0, 0), font=F)
    dr.line([(W - 220, H - 40), (W - 220 + 5 * PX, H - 40)], fill=(0, 0, 0), width=5)
    dr.text((W - 220, H - 78), '5 mm', fill=(0, 0, 0), font=F)
    im.save(os.path.join(out, nm + '.png'))
# ---------------- clearance comparison (front projection, x right (character left), z up)
def col(c):
    c = c / 0.001
    if c < 0: return (210, 30, 30)
    if c < 0.2: return (240, 150, 0)
    if c < 0.5: return (240, 220, 0)
    return (60, 170, 80)
a3, l1 = np.load(os.path.join(seg, 'clear_A3.npz')), np.load(os.path.join(seg, 'clear_L1.npz'))
W, H = 1700, 1000
im = Image.new('RGB', (W, H), (255, 255, 255))
dr = ImageDraw.Draw(im)
S = 34.0
for r, lv in enumerate((0, 100)):
    for cidx, (nm, dd) in enumerate((('A3 frozen', a3), ('L1 repaired', l1))):
        ox, oy = 440 + cidx * 840, 300 + r * 470
        dr.text((ox - 400, oy - 270), f'{nm}  A{lv}  clearance to crowns', fill=(0, 0, 0), font=F)
        for x, z, c in zip(dd['x'], dd['z'], dd[f'clear_A{lv}']):
            px, py = ox + x * 1000 * S * 0.5, oy - (z - Z0) * 1000 * S * 0.5 + 40
            dr.ellipse([px - 4, py - 4, px + 4, py + 4], fill=col(c))
for i, (lab, c) in enumerate((('inside crown (<0)', (210, 30, 30)), ('0-0.2 mm', (240, 150, 0)), ('0.2-0.5 mm', (240, 220, 0)), ('>0.5 mm', (60, 170, 80)))):
    dr.ellipse([20, 20 + i * 30, 36, 36 + i * 30], fill=c)
    dr.text((46, 16 + i * 30), lab, fill=(0, 0, 0), font=F)
im.save(os.path.join(out, 'lip_clearance_before_after.png'))
print('plotted', len(os.listdir(out)))
