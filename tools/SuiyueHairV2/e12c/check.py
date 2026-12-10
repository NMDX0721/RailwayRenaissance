"""85-100 %: visible eyeball pieces and continuity of the lash (closing line), flat-colour renders without hair, 600 px. Run from the project root."""
import numpy as np
from PIL import Image
S = "Library/E12C/shots/"
def parts(m, minpx=1):
    seen = np.zeros_like(m); out = []; h, w = m.shape
    for y, x in np.argwhere(m):
        if seen[y, x]: continue
        st = [(y, x)]; seen[y, x] = True; n = 0
        while st:
            a, b = st.pop(); n += 1
            for p in (a - 1, a, a + 1):
                for q in (b - 1, b, b + 1):
                    if 0 <= p < h and 0 <= q < w and m[p, q] and not seen[p, q]: seen[p, q] = True; st.append((p, q))
        if n >= minpx: out.append(n)
    return sorted(out, reverse=True)
for v in ("F", "L45", "R45", "Side", "CI", "CO"):
    for w in (85, 88, 90, 92, 94, 95, 96, 98, 100):
        a = np.asarray(Image.open(f"{S}pchk_{v}_{w}.png").convert("RGB")).astype(int); r, g, b = a[..., 0], a[..., 1], a[..., 2]
        eye = (g > 120) & (r < 90) & (b < 120); band = (r > 180) & (g > 90) & (g < 190) & (b < 70)
        e = parts(eye); l = parts(band, 6)
        print(f"{v:4s} {w:3d}%: eyeball {sum(e):6d} px in {len(e):2d} piece(s) {e[:4]} | lash pieces {len(l)} {l[:3]}")
