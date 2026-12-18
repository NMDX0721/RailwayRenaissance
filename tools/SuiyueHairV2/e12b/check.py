"""E1.2-B checks (run from the project root after SuiyueEyeLabE12B.Run):
 1. calibration: dark pupil blob on the open eye with the full offset held: travel and area (must move, must not change size)
 2. every blink sample: pixels that differ from A must lie on the visible eyeball (flat-colour partition render); anything else is an artefact."""
import numpy as np
from PIL import Image, ImageFilter
S = "Library/E12B/shots/"
img = lambda n: np.asarray(Image.open(S + n + ".png").convert("RGB")).astype(float)
def pupil(n):
    a = img(n); h, w = a.shape[:2]; dark = (a.max(-1) < 22)
    yy, xx = np.mgrid[0:h, 0:w]
    # flood the dark component that contains the pupil centre (found next to the main white glint)
    seed = np.argwhere(dark & ((yy - h * 0.505) ** 2 + (xx - w * 0.385) ** 2 < (w * 0.03) ** 2))[0]
    seen = np.zeros_like(dark); st = [tuple(seed)]; seen[tuple(seed)] = True; pts = []
    while st:
        y, x = st.pop(); pts.append((y, x))
        for p, q in ((y + 1, x), (y - 1, x), (y, x + 1), (y, x - 1)):
            if 0 <= p < h and 0 <= q < w and dark[p, q] and not seen[p, q]: seen[p, q] = True; st.append((p, q))
    pts = np.array(pts); return pts.mean(0), len(pts), np.ptp(pts, axis=0) + 1
ref = pupil("cal_A")
mm_px = 2 * 500 * np.tan(np.radians(4)) / 900                      # F view: 0.5 m, fov 8, 900 px
for n in "ABC":
    c, area, size = pupil("cal_" + n); d = (c - ref[0]) * mm_px
    print(f"cal {n}: pupil moved right(outer) {d[1]:+.2f} mm, down {d[0]:+.2f} mm; size {size[1]}x{size[0]} px, area {area} px")
bad_total = 0
for v in ("F", "L45", "R45"):
    for w in (0, 50, 75, 85, 90, 95, 100):
        p = img(f"p_{v}_{w}"); r, g, b = p[..., 0], p[..., 1], p[..., 2]
        eye = (g > 120) & (r < 90) & (b < 120)
        grown = np.asarray(Image.fromarray((eye * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(5))) > 0
        for n in "BC":
            for pre in ("w", "o"):
                if pre == "o" and w in (0, 100): continue
                diff = np.abs(img(f"{pre}_{n}_{v}_{w}") - img(f"{pre}_A_{v}_{w}")).max(-1) > 8
                bad = int((diff & ~grown).sum()); bad_total += bad
                if pre == "w": print(f"{v:3s} {w:3d}% {n}: changed {int(diff.sum()):5d} px, outside the visible eyeball {bad}, eyeball visible {int(eye.sum())} px")
                elif bad: print(f"{v:3s} {w:3d}% {n} opening: outside {bad}")
print("total changed pixels outside the visible eyeball:", bad_total)
