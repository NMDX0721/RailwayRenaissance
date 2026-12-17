"""Gently Laplacian-smooth the outer lip surface of Suiyue_Body (removes the jagged crease along the lower lip that showed up as a
pale squiggle). Basis positions are smoothed; the same delta is added to every shape key.
Run: blender -b --factory-startup -P smooth_suiyue_lip_surface.py -- <in.fbx> <out.fbx> [iterations=6] [lambda=0.5]"""
import sys
import bpy
import numpy as np
from mathutils import Vector
args = sys.argv[sys.argv.index("--") + 1:]
src, out = args[:2]; IT = int(args[2]) if len(args) > 2 else 6; LAM = float(args[3]) if len(args) > 3 else .5
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src, use_anim=False)
objs = list(bpy.context.scene.objects)
body = bpy.data.objects["Suiyue_Body"]; me = body.data; M = body.matrix_world; kb = me.shape_keys.key_blocks
n = len(me.vertices)
P = np.array([(M @ d.co)[:] for d in kb[0].data])
# outer-surface verts around the lips (skin facing front: y < -0.060; skip interior parts that sit deeper)
x, y, z = P[:, 0], P[:, 1], P[:, 2]
def sm(t): t = np.clip(t, 0, 1); return t * t * (3 - 2 * t)
w = (1 - sm((np.abs(x) - .018) / .010)) * sm((z - 1.474) / .004) * (1 - sm((z - 1.492) / .004)) * (y < -0.062)
e = np.empty(len(me.edges) * 2, np.int32); me.edges.foreach_get("vertices", e); e = e.reshape(-1, 2)
Q = P.copy()
for _ in range(IT):
    acc = np.zeros_like(Q); cnt = np.zeros(n)
    np.add.at(acc, e[:, 0], Q[e[:, 1]]); np.add.at(cnt, e[:, 0], 1)
    np.add.at(acc, e[:, 1], Q[e[:, 0]]); np.add.at(cnt, e[:, 1], 1)
    avg = acc / np.maximum(cnt, 1)[:, None]
    Q = Q + (avg - Q) * (LAM * w)[:, None]
d = Q - P
print("LIPSMOOTH verts", int((w > .01).sum()), "max move mm", float(np.linalg.norm(d, axis=1).max() * 1000))
Minv = M.inverted().to_3x3()
idx = np.nonzero(np.linalg.norm(d, axis=1) > 1e-7)[0]
for key in kb:
    for i in idx: key.data[i].co = key.data[i].co + Minv @ Vector(d[i].tolist())
for i in idx: me.vertices[i].co = me.vertices[i].co + Minv @ Vector(d[i].tolist())
me.update()
bpy.ops.object.select_all(action="DESELECT")
for o in objs: o.select_set(True)
bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={"ARMATURE", "MESH"}, use_mesh_modifiers=False,
    mesh_smooth_type="FACE", use_tspace=True, add_leaf_bones=False, bake_anim=False, path_mode="STRIP")
