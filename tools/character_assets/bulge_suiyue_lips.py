"""Give Suiyue's lips real volume: push the outer lip surface forward (-Y) with a smooth bump, same delta on every shape key.
Upper lip ~2.2 mm, lower lip ~3.5 mm forward, tapering to nothing at the corners, plus a 1.2 mm mentolabial groove below the lower lip.
Run: blender -b --factory-startup -P bulge_suiyue_lips.py -- <in.fbx> <out.fbx> [lower_mm=1.8] [upper_mm=1.0]"""
import sys
import bpy
import numpy as np
from mathutils import Vector
args = sys.argv[sys.argv.index("--") + 1:]
src, out = args[:2]
LOW = float(args[2]) / 1000 if len(args) > 2 else .0035; UP = float(args[3]) / 1000 if len(args) > 3 else .0022
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src, use_anim=False)
objs = list(bpy.context.scene.objects)
body = bpy.data.objects["Suiyue_Body"]; me = body.data; M = body.matrix_world; kb = me.shape_keys.key_blocks
P = np.array([(M @ d.co)[:] for d in kb[0].data]); x, y, z = P[:, 0], P[:, 1], P[:, 2]
ZM = 1.4887
def sm(t): t = np.clip(t, 0, 1); return t * t * (3 - 2 * t)
wx = 1 - sm((np.abs(x) - .008) / .013)                                  # full in the middle, gone by the corners
low = np.where((z < ZM), np.sin(np.pi * np.clip((ZM - z) / .0068, 0, 1)) ** 1.5, 0) * LOW
upp = np.where((z >= ZM), np.sin(np.pi * np.clip((z - ZM) / .0036, 0, 1)) ** 1.5, 0) * UP
N = np.array([(M.to_3x3() @ v.normal)[:] for v in me.vertices]); front = sm((-y - .062) / .012) * sm((-N[:, 1] - .45) / .35)   # only skin that faces front (not the lip undersides / inner surfaces)
groove = np.where((z > 1.4735) & (z < 1.4800), np.sin(np.pi * np.clip((z - 1.4735) / .0065, 0, 1)) ** 1.5, 0) * .0012
dy = (-(low + upp) + groove) * wx * front
print("BULGE verts", int((abs(dy) > 1e-5).sum()), "max mm", float(abs(dy).max() * 1000))
Minv = M.inverted().to_3x3()
idx = np.nonzero(abs(dy) > 1e-6)[0]
for key in kb:
    for i in idx: key.data[i].co = key.data[i].co + Minv @ Vector((0.0, float(dy[i]), 0.0))
for i in idx: me.vertices[i].co = me.vertices[i].co + Minv @ Vector((0.0, float(dy[i]), 0.0))
me.update()
bpy.ops.object.select_all(action="DESELECT")
for o in objs: o.select_set(True)
bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={"ARMATURE", "MESH"}, use_mesh_modifiers=False,
    mesh_smooth_type="FACE", use_tspace=True, add_leaf_bones=False, bake_anim=False, path_mode="STRIP")
