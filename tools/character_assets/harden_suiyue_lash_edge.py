"""Make the lash underside a hard edge inside the iris disc on the eye Base layer.
Mixed grey pixels within 4 px of the lash would let the iris show at partial alpha (a thin grey arc).
They become lash black or bluish-white sclera base (threshold lum .58).
usage: python harden_suiyue_lash_edge.py <Base.png> <out.png>
"""
import sys
import numpy as np
from PIL import Image
from scipy import ndimage as ndi
src, out = sys.argv[1:3]
img = np.array(Image.open(src).convert("RGB")).astype(float) / 255
H, W, _ = img.shape
lum = img @ np.array((.299, .587, .114))
dark = lum < .30
yy, xx = np.mgrid[:H, :W]
res = img.copy()
for (cx, cy), rad in (((274, 168.5), 140), ((768, 156.5), 135)):
    disc = (xx - cx) ** 2 + (yy - cy) ** 2 < (rad * 1.08) ** 2
    near = ndi.binary_dilation(dark, iterations=4) & ~dark
    mix = disc & near & (lum >= .30) & (lum < .86)
    black = mix & (lum < .58)
    white = mix & (lum >= .58)
    res[black] = (.04, .04, .04)
    res[white] = (.89, .90, .94)
Image.fromarray(np.clip(res * 255 + .5, 0, 255).astype(np.uint8)).save(out)
