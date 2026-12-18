"""Eye aperture versus Blink weight, from the flat-colour front renders (no hair). Run from the project root. Writes tools/SuiyueHairV2/e12c/aperture.csv."""
import numpy as np
from PIL import Image
S = "Library/E12C/shots/"; OUT = "tools/SuiyueHairV2/e12c/"
MM = 2 * 500 * np.tan(np.radians(4)) / 900
load = lambda n: np.asarray(Image.open(S + n + ".png").convert("RGB")).astype(int)
def masks(a):
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    return (g > 120) & (r < 90) & (b < 120), (r > 180) & (g > 90) & (g < 190) & (b < 70)      # eyeball (green), lash (orange)
eye0, band0 = masks(load("pF_000"))
cols = np.where(eye0.any(0))[0]; mid = (cols.min() + cols.max()) // 2
col = slice(mid - 8, mid + 9)                                                               # centre columns of the open eye
rows = []
prev = None
for i in range(201):
    eye, band = masks(load(f"pF_{i:03d}"))
    height = np.median(eye[:, col].sum(0)) * MM
    maxh = eye.sum(0).max() * MM
    area = eye.sum() * MM * MM
    ys = [np.where(band[:, x])[0] for x in range(col.start, col.stop)]
    edge = np.median([y.max() for y in ys if len(y)]) * MM                                  # lower edge of the lash at the centre
    normal = load(f"eyeF_{i:03d}")
    changed = 0 if prev is None else int((np.abs(normal - prev).max(-1) > 12).sum())
    prev = normal
    rows.append((i * 0.5, height, maxh, area, edge, changed))
e0 = rows[0][4]
with open(OUT + "aperture.csv", "w") as f:
    f.write("blink_weight,centre_height_mm,max_column_height_mm,eyeball_area_mm2,lash_lower_edge_drop_mm,changed_pixels_since_previous_step\n")
    for r in rows: f.write(f"{r[0]:.1f},{r[1]:.3f},{r[2]:.3f},{r[3]:.2f},{r[4]-e0:.3f},{r[5]}\n")
h0, a0 = rows[0][1], rows[0][3]
for w in (0, 10, 25, 40, 50, 60, 70, 75, 80, 85, 88, 90, 92, 94, 95, 96, 98, 100):
    r = rows[int(w * 2)]
    print(f"w {w:3d}: height {r[1]:5.2f} mm ({100*(1-r[1]/h0):5.1f}% closed)  area {r[3]:6.1f} ({100*(1-r[3]/a0):5.1f}%)  lash edge drop {r[4]-e0:5.2f} mm")
