"""Per-texel 3D distance (m) from Suiyue's eye-slot boundary, rasterised in body-albedo UV space (for thinning the painted eyeliner).

Run: blender -b --factory-startup -P measure_suiyue_eyeliner_dist.py -- <in.fbx> <out_dist.npy>
Texels outside the eye region hold 9.0.
"""
import sys
import bpy
import numpy as np
from mathutils.kdtree import KDTree

src, out = sys.argv[sys.argv.index("--") + 1:]
TEX = 4096
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src, use_anim=False)
body = bpy.data.objects["Suiyue_Body"]; me = body.data; M = body.matrix_world
P = np.array([(M @ v.co)[:] for v in me.vertices])
slot = set()
for p in me.polygons:
    if p.material_index == 1: slot.update(p.vertices)
tree = KDTree(len(slot)); sl = sorted(slot)
for k, i in enumerate(sl): tree.insert(P[i], k)
tree.balance()
dist = np.full(len(P), 9.0)
near = (np.abs(P[:, 0]) > .010) & (np.abs(P[:, 0]) < .080) & (P[:, 2] > 1.50) & (P[:, 2] < 1.60) & (P[:, 1] < -.02)
for i in np.nonzero(near)[0]:
    dist[i] = tree.find(P[i])[2]
out_map = np.full((TEX, TEX), 9.0, np.float32)
uvl = me.uv_layers.active.data
me.calc_loop_triangles()
n = 0
for t in me.loop_triangles:
    if me.polygons[t.polygon_index].material_index != 0: continue
    v = t.vertices
    if not all(near[i] for i in v): continue
    d = np.array([dist[i] for i in v])
    p = np.array([uvl[l].uv[:] for l in t.loops]) * TEX
    x0, y0 = np.floor(p.min(0)).astype(int) - 1; x1, y1 = np.ceil(p.max(0)).astype(int) + 1
    gx, gy = np.meshgrid(np.arange(x0, x1 + 1) + .5, np.arange(y0, y1 + 1) + .5)
    a, b, c = p
    den = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
    if abs(den) < 1e-12: continue
    w0 = ((b[1] - c[1]) * (gx - c[0]) + (c[0] - b[0]) * (gy - c[1])) / den
    w1 = ((c[1] - a[1]) * (gx - c[0]) + (a[0] - c[0]) * (gy - c[1])) / den
    w2 = 1 - w0 - w1
    ins = (w0 >= -.05) & (w1 >= -.05) & (w2 >= -.05)
    ys, xs = np.nonzero(ins)
    px_, py_ = xs + x0, ys + y0
    sel = (px_ >= 0) & (px_ < TEX) & (py_ >= 0) & (py_ < TEX)
    px_, py_, ys, xs = px_[sel], py_[sel], ys[sel], xs[sel]
    val = w0[ys, xs] * d[0] + w1[ys, xs] * d[1] + w2[ys, xs] * d[2]
    row = TEX - 1 - py_
    out_map[row, px_] = np.minimum(out_map[row, px_], val.astype(np.float32))
    n += 1
np.save(out, out_map)
print("DIST triangles", n, "texels", int((out_map < 8).sum()))
