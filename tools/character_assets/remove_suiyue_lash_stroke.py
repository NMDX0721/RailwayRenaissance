"""Paint out the thin stray lash stroke that runs parallel to the outer lash wing on the body albedo.

usage: python remove_suiyue_lash_stroke.py <albedo_in.png> <albedo_out.png>
"""
import sys
import numpy as np
from PIL import Image
from scipy import ndimage as ndi

src, out = sys.argv[1:3]
im = np.array(Image.open(src).convert("RGB")).astype(float)
lum = im @ np.array((.299, .587, .114))
box = np.zeros(lum.shape, bool)
box[318:384, 890:962] = True
box[438:494, 1852:1904] = True       # mirrored stroke on the other eye
stroke = box & (lum < 165)
stroke = ndi.binary_dilation(stroke, iterations=2) & box
good = ~stroke & (lum > 150) & (im[..., 0] > im[..., 2])
idx = ndi.distance_transform_edt(~good, return_distances=False, return_indices=True)
fill = im[idx[0], idx[1]]
fill = np.stack([ndi.gaussian_filter(fill[..., c], 2.0) for c in range(3)], -1)
soft = ndi.gaussian_filter(stroke.astype(float), 1.0)[..., None]
im = im * (1 - soft) + fill * soft
Image.fromarray(np.clip(im + .5, 0, 255).astype(np.uint8)).save(out)
