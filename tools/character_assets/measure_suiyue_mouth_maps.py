"""Rasterise Suiyue's world-space x,y,z of the lip area into body-albedo UV space (for painting lips by 3D position).
Run: blender -b --factory-startup -P measure_suiyue_mouth_maps.py -- <in.fbx> <out.npy>   -> out.npy = (4096,4096,3) float32 (NaN where not covered)"""
import sys
import bpy
import numpy as np
src, out = sys.argv[sys.argv.index("--") + 1:]
TEX = 4096
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src, use_anim=False)
body = bpy.data.objects["Suiyue_Body"]; me = body.data; M = body.matrix_world
P = np.array([(M @ v.co)[:] for v in me.vertices])
near = (np.abs(P[:, 0]) < .060) & (P[:, 2] > 1.44) & (P[:, 2] < 1.53) & (P[:, 1] < -.03)
res = np.full((TEX, TEX, 3), np.nan, np.float32)
uvl = me.uv_layers.active.data
me.calc_loop_triangles()
n = 0
for t in me.loop_triangles:
    if me.polygons[t.polygon_index].material_index != 0: continue
    v = t.vertices
    if not all(near[i] for i in v): continue
    p = np.array([uvl[l].uv[:] for l in t.loops]) * TEX
    x0, y0 = np.floor(p.min(0)).astype(int) - 1; x1, y1 = np.ceil(p.max(0)).astype(int) + 1
    gx, gy = np.meshgrid(np.arange(x0, x1 + 1) + .5, np.arange(y0, y1 + 1) + .5)
    a, b, c = p
    den = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
    if abs(den) < 1e-12: continue
    w0 = ((b[1] - c[1]) * (gx - c[0]) + (c[0] - b[0]) * (gy - c[1])) / den
    w1 = ((c[1] - a[1]) * (gx - c[0]) + (a[0] - c[0]) * (gy - c[1])) / den
    w2 = 1 - w0 - w1
    ins = (w0 >= -.02) & (w1 >= -.02) & (w2 >= -.02)
    ys, xs = np.nonzero(ins)
    px_, py_ = xs + x0, ys + y0
    sel = (px_ >= 0) & (px_ < TEX) & (py_ >= 0) & (py_ < TEX)
    px_, py_, ys, xs = px_[sel], py_[sel], ys[sel], xs[sel]
    pos = (w0[ys, xs, None] * P[v[0]] + w1[ys, xs, None] * P[v[1]] + w2[ys, xs, None] * P[v[2]])
    res[TEX - 1 - py_, px_] = pos
    n += 1
np.save(out, res)
print("MOUTHMAP triangles", n, "texels", int(np.isfinite(res[..., 0]).sum()))
