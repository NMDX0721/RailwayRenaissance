# usage: python t1_finalize_tex.py texdir  -> multiplies the baked AO into the albedo atlases (unbaked cells -> 1.0), writes *_Albedo_AO.png as the shipped albedo
import sys, numpy as np
from PIL import Image
d = sys.argv[1]
for nm, k, used in (("Suiyue_Teeth_T1", 0.55, True), ("Suiyue_Gum_T1", 0.45, False)):
    alb = np.array(Image.open(f"{d}/{nm}_Albedo.png").convert("RGB")).astype(float) / 255
    ao = np.array(Image.open(f"{d}/{nm}_AO.png").convert("L")).astype(float) / 255
    if used:  # only the first 28 of 32 cells carry teeth; cells 28..31 (top row, right half) are unused
        yy = np.arange(2048)[:, None]; xx = np.arange(2048)[None, :]
        unused = (yy < 512) & (xx >= 4 * 256)
        ao = np.where(unused, 1.0, ao)
    # small dilation of the AO into unbaked texels (black exactly 0 inside islands' bleed): treat exact 0 pixels with all-neighbour 0 as unbaked
    out = alb * (1 - k + k * ao[..., None])
    Image.fromarray((np.clip(out, 0, 1) * 255).astype(np.uint8)).save(f"{d}/{nm}_Albedo_AO.png")
    print(nm, "albedo*AO written; AO mean", ao.mean())
