# R8-C1.1 figures (system python + Pillow). usage: python c11_figs_plot.py segdir outdir datadir
import sys, os, glob, json, numpy as np
from PIL import Image, ImageDraw, ImageFont
seg, out, dat = sys.argv[1:4]
os.makedirs(out, exist_ok=True)
Z0 = 1.4843
try:
    F = ImageFont.truetype('arial.ttf', 22)
except OSError:
    F = ImageFont.load_default()
COL = {'skin': (150, 110, 90), 'teeth_u': (0, 0, 0), 'teeth_l': (110, 110, 110), 'gum_u': (235, 120, 40), 'gum_l': (175, 140, 0),
       'lining_ORIG': (170, 25, 40), 'lining_C35': (20, 110, 220), 'lining_B': (10, 150, 80)}
NAME = {'skin': 'A3 skin / lip', 'teeth_u': 'upper teeth', 'teeth_l': 'lower teeth', 'gum_u': 'upper gum', 'gum_l': 'lower gum', 'lining_ORIG': 'old oral bag', 'lining_C35': 'candidate C', 'lining_B': 'candidate B'}
PX = 60.0
# ---------------- ring sections (sagittal planes): y horizontal (front left), z vertical, window around the lower lip
for f in sorted(glob.glob(os.path.join(seg, 'ringsec_*.npz'))):
    d = np.load(f)
    nm = os.path.basename(f)[:-4]
    W, H = 1400, 900
    im = Image.new('RGB', (W, H), (255, 255, 255))
    dr = ImageDraw.Draw(im)
    cy, cz = -66.0, -9.0                                     # window centre (mm; y, z-Z0)
    to = lambda p: (W / 2 + (p[1] * 1000 - cy) * PX * -1, H / 2 - (p[2] * 1000 - Z0 * 1000 - cz) * PX)
    used = []
    for k in COL:
        if k in d.files and len(d[k]):
            used.append(k)
            for a, b in d[k]:
                dr.line([to(a), to(b)], fill=COL[k], width=4 if 'lining' not in k else 3)
    for k, c in (('ring_ORIG', (255, 0, 255)), ('ring_C35', (0, 200, 200))):
        for p in d[k]:
            x, y = to(p)
            dr.ellipse([x - 7, y - 7, x + 7, y + 7], outline=c, width=3)
    dr.text((16, 10), nm + '  (surface ∩ plane, no caps)   magenta/cyan rings = lip free-edge ring vertices within 1.2 mm of the plane', fill=(0, 0, 0), font=F)
    dr.text((16, 40), 'left = front (-Y), up = +Z, window 23 x 15 mm around the lower lip', fill=(80, 80, 80), font=F)
    for i, k in enumerate(used):
        dr.line([(16, 90 + i * 30), (60, 90 + i * 30)], fill=COL[k], width=6)
        dr.text((70, 78 + i * 30), NAME[k], fill=(0, 0, 0), font=F)
    dr.line([(W - 220, H - 40), (W - 220 + 5 * PX, H - 40)], fill=(0, 0, 0), width=5)
    dr.text((W - 220, H - 78), '5 mm', fill=(0, 0, 0), font=F)
    im.save(os.path.join(out, nm + '.png'))
# ---------------- 3D anomaly distribution (three orthographic projections)
rp = json.load(open(os.path.join(dat, 'ring_anomaly_points.json')))
a3 = json.load(open(os.path.join(dat, 'a3_conflict_points.json')))
ev = json.load(open(os.path.join(dat, 'candidates_eval.json')))
def scatter(title, groups, fn):
    W, H = 1800, 700
    im = Image.new('RGB', (W, H), (255, 255, 255))
    dr = ImageDraw.Draw(im)
    S = 12.0
    views = [('front (x right = character left, z up)', 0, 2, 300, 560), ('side (y, z up; face to the left)', 1, 2, 900, 560), ('top (x, y; face down)', 0, 1, 1500, 560)]
    for t, a, b, ox, oy in views:
        dr.text((ox - 250, 20), t, fill=(0, 0, 0), font=F)
        dr.line([(ox - 270, oy), (ox + 270, oy)], fill=(225, 225, 225))
        dr.line([(ox, oy - 520), (ox, oy + 20)], fill=(225, 225, 225))
        for lab, pts, col, r in groups:
            for p in pts:
                u = p[a] - (0 if a == 0 else -62)
                v = p[b] - (0 if b == 1 and False else 0)
                zz = (p[2] - Z0 * 1000) if b == 2 else None
                if b == 2:
                    vy = oy - 380 - (zz + 8) * S
                else:
                    vy = oy - 380 + (p[1] + 62) * S
                ux = ox + (u * S * (-1 if a == 1 else 1))
                dr.ellipse([ux - r, vy - r, ux + r, vy + r], fill=col)
    for i, (lab, pts, col, r) in enumerate(groups):
        dr.ellipse([20, 70 + i * 30, 36, 86 + i * 30], fill=col)
        dr.text((46, 66 + i * 30), f'{lab} ({len(pts)})', fill=(0, 0, 0), font=F)
    im.save(os.path.join(out, fn))
for lv in (0, 100):
    g = []
    for key, lab, col, r in ((f'{lv}|A3_skinxteeth_l', 'A3 skin x lower teeth (A3 pre-existing)', (220, 40, 40), 4), (f'{lv}|A3_skinxgum_l', 'A3 skin x lower gum (A3 pre-existing)', (240, 140, 0), 4),
                              (f'{lv}|old_bagxteeth_l', 'old bag x lower teeth', (60, 60, 200), 3), (f'{lv}|old_bagxgum_l', 'old bag x lower gum', (0, 160, 160), 3)):
        if key in rp:
            g.append((lab, rp[key], col, r))
    for n, col in (('C35', (30, 150, 30)),):
        pts = [p[1] for p in ev['anomaly_points'].get(f'{n}|{lv}', []) if p[3] == 'unforced']
        g.append((f'candidate {n}: unforced crown penetration (new proxy)', pts, col, 5))
    scatter(f'ring anomalies A{lv}', g, f'ring_anomaly_distribution_A{lv:03d}.png')
# A3 skin-volume embedding points
g = []
for lv, col in ((0, (220, 40, 40)), (100, (40, 40, 220))):
    for k in ('embedded_teeth_l', 'embedded_gum_l'):
        if f'{lv}|{k}' in a3:
            g.append((f'A{lv} {k} (crown vertices inside lip volume)', a3[f'{lv}|{k}'], col if 'teeth' in k else tuple(int(c * 0.6 + 100) for c in col), 3))
scatter('A3 conflict', g, 'a3_crown_embedded_in_lip_volume.png')
# ---------------- comparison charts (flips and edge ratio vs Mouth_A level)
sw = ev['sweep']
W, H = 1500, 650
im = Image.new('RGB', (W, H), (255, 255, 255))
dr = ImageDraw.Draw(im)
colors = {'ORIG': (120, 120, 120), 'R03A': (170, 25, 40), 'A': (230, 140, 0), 'B': (10, 150, 80), 'C35': (20, 110, 220)}
for ci, (key, title, ymax, ox) in enumerate((('flipped_vs_A0', 'flipped triangles vs A0', 50, 80), ('edge_ratio_max', 'max edge stretch vs A0', 6.0, 800))):
    dr.text((ox, 20), title, fill=(0, 0, 0), font=F)
    x0, y0, w, h = ox, 70, 600, 480
    dr.rectangle([x0, y0, x0 + w, y0 + h], outline=(180, 180, 180))
    for n, row in sw.items():
        pts = [(x0 + lv / 100 * w, y0 + h - min(row['cheap_every_level'][str(lv)][key], ymax) / ymax * h) for lv in range(101)]
        dr.line(pts, fill=colors[n], width=3)
    for i, tick in enumerate((0, 0.25, 0.5, 0.75, 1.0)):
        dr.text((x0 + tick * w - 12, y0 + h + 8), str(int(tick * 100)), fill=(0, 0, 0), font=F)
        dr.text((x0 - 55, y0 + h - tick * h - 10), f'{tick * ymax:g}', fill=(0, 0, 0), font=F)
    dr.text((x0 + w / 2 - 60, y0 + h + 36), 'Mouth_A level', fill=(0, 0, 0), font=F)
for i, (n, c) in enumerate(colors.items()):
    dr.line([(80 + i * 200, 610), (120 + i * 200, 610)], fill=c, width=6)
    dr.text((130 + i * 200, 598), n, fill=(0, 0, 0), font=F)
im.save(os.path.join(out, 'candidate_flips_edge_vs_mouthA.png'))
# ---------------- ID renders
PAL = {0: (255, 255, 255), 1: (170, 130, 110), 2: (255, 0, 255), 3: (170, 25, 40), 4: (225, 90, 150), 5: (235, 120, 40), 6: (175, 140, 0), 7: (0, 255, 255)}
for f in sorted(glob.glob(os.path.join(seg, 'id_*.npz'))):
    a = np.load(f)['id']
    rgb = np.zeros(a.shape + (3,), np.uint8)
    for k, c in PAL.items():
        rgb[a == k] = c
    rgb[a >= 11] = (240, 240, 235)
    for t in np.unique(a[a >= 11]):
        m = a == t
        rgb[m] = (230 - 3 * (t % 10), 230 - 3 * (t % 10), 220 - 3 * (t % 10))
    Image.fromarray(rgb).save(os.path.join(out, os.path.basename(f)[:-4] + '.png'))
print('figs done', len(os.listdir(out)))
