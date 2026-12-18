"""Smooth the ragged sclera outline on the eye Base layer and repaint the fringe pixels with clean skin.

usage: python clean_suiyue_sclera_edge.py <Suiyue_Eye_Base.png> <out_Base.png>
"""
import sys
import numpy as np
from PIL import Image
from scipy import ndimage as ndi

src, out = sys.argv[1:3]
BAND = float(sys.argv[3]) if len(sys.argv) > 3 else 9   # px of fringe repainted with skin
img = np.array(Image.open(src).convert("RGB")).astype(float) / 255
H, W, _ = img.shape
lum = img @ np.array((.299, .587, .114))
dark = lum < .30
sclera = (lum > .62) & ((img[..., 2] - img[..., 0]) > .004) & ~dark
res = img.copy()
for x0, x1, y1 in ((0, 512, 360), (512, 1024, 336)):
    m = np.zeros((H, W), bool); m[:y1, x0:x1] = sclera[:y1, x0:x1]
    lab, n = ndi.label(m)
    if n == 0: continue
    sizes = ndi.sum(m, lab, range(1, n + 1)); m = lab == (1 + int(np.argmax(sizes)))
    m = ndi.binary_closing(m, ndi.generate_binary_structure(2, 1), iterations=4)
    m = ndi.binary_fill_holes(m)
    m = ndi.binary_opening(m, ndi.generate_binary_structure(2, 1), iterations=3)
    f = ndi.gaussian_filter(m.astype(float), 3.0)
    smooth_m = f > .5
    alpha = np.clip((ndi.gaussian_filter(m.astype(float), 3.0) - .5) / .12 + .5, 0, 1)
    region = np.zeros((H, W), bool); region[:y1, x0:x1] = True
    # sclera colours: nearest clean sclera pixel, softened
    core = sclera & ndi.binary_erosion(smooth_m, iterations=6)
    idx = ndi.distance_transform_edt(~core, return_distances=False, return_indices=True)
    scl = img[idx[0], idx[1]]
    scl = np.stack([ndi.gaussian_filter(scl[..., c], 2.0) for c in range(3)], -1)
    # skin colours: nearest clean skin pixel outside a safety band, softened
    d_out = ndi.distance_transform_edt(~smooth_m)
    skin_ok = region & ~smooth_m & (d_out > BAND + 3) & ~dark & (lum > .45) & ((img[..., 0] - img[..., 2]) > .04)
    idx2 = ndi.distance_transform_edt(~skin_ok, return_distances=False, return_indices=True)
    skn = img[idx2[0], idx2[1]]
    skn = np.stack([ndi.gaussian_filter(skn[..., c], 2.5) for c in range(3)], -1)
    band = region & (d_out <= BAND) & ~smooth_m & ~dark                  # fringe outside the new outline
    # keep the lash (dark) pixels untouched; repaint the sclera interior and the fringe
    inner = region & smooth_m & ~dark
    res = np.where(band[..., None], skn * (1 - alpha[..., None]) + scl * alpha[..., None], res)
    res = np.where(inner[..., None], scl * alpha[..., None] + skn * (1 - alpha[..., None]), res)
Image.fromarray(np.clip(res * 255 + .5, 0, 255).astype(np.uint8)).save(out)
