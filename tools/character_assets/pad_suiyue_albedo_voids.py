"""Fill the pure-black unused gaps of Suiyue_Meshy_Body_Albedo.png with the nearest painted colour (texture padding).
Why: the body UV atlas has fragmented islands separated by black voids; thin sliver triangles interpolate UVs across a void and
render as black arcs / ticks / stubs (e.g. the 'second lash line' above the eyes, the bar at the outer corner).
Usage: python pad_suiyue_albedo_voids.py <in.png> <out.png> [void_max=2]"""
import sys
import numpy as np
from PIL import Image
from scipy import ndimage as ndi
Image.MAX_IMAGE_PIXELS = None
src, out = sys.argv[1], sys.argv[2]
vmax = int(sys.argv[3]) if len(sys.argv) > 3 else 2
im = np.array(Image.open(src).convert("RGB"))
void = im.max(2) <= vmax
# ignore 1-2 px specks inside painted areas: only fill voids that are bigger than a few texels
lab, n = ndi.label(void)
sz = ndi.sum(void, lab, range(1, n + 1))
big = np.isin(lab, np.nonzero(sz > 6)[0] + 1)
idx = ndi.distance_transform_edt(big, return_distances=False, return_indices=True)
filled = im[idx[0], idx[1]]
res = np.where(big[..., None], filled, im)
print("voids filled", int(big.sum()))
Image.fromarray(res).save(out)
