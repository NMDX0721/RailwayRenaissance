"""Lower Suiyue's front hairline (smaller forehead): front-centre hair vertices slide down, same delta on every shape key.

Run: blender -b --factory-startup -P lower_suiyue_hairline.py -- <in.fbx> <out.fbx> [drop_m=0.009]
World +Z up, face looks toward -Y.
"""
import sys
import bpy
import numpy as np
argv = sys.argv[sys.argv.index("--") + 1:]
src, out = argv[:2]
DROP = float(argv[2]) if len(argv) > 2 else .009
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src, use_anim=False)
objs = list(bpy.context.scene.objects)
hair = bpy.data.objects["Suiyue_Hair"]; me = hair.data; M = hair.matrix_world
kb = me.shape_keys.key_blocks
P = np.array([(M @ d.co)[:] for d in kb[0].data])

def sm(t):
    t = np.clip(t, 0, 1); return t * t * (3 - 2 * t)
x, y, z = P[:, 0], P[:, 1], P[:, 2]
w_z = sm((z - 1.575) / .035) * (1 - sm((z - 1.70) / .07))         # full drop in the forehead band, fading below the brows and toward the crown
w_x = 1 - sm((np.abs(x) - .035) / .035)                            # centre fringe only; side bangs stay
w_y = sm((-y - .045) / .04)                                        # front of the head only
w = w_z * w_x * w_y
dz = -DROP * w
dy = -.0015 * w                                                     # a hair forward so the lowered shell clears the brow ridge
print("HAIRLINE moved", int((w > .01).sum()), "max drop mm", float(-dz.min() * 1000))
Minv = M.inverted().to_3x3()
from mathutils import Vector
for key in kb:
    for i in np.nonzero(w > 1e-4)[0]:
        key.data[i].co = key.data[i].co + Minv @ Vector((0.0, float(dy[i]), float(dz[i])))
for i in np.nonzero(w > 1e-4)[0]:                                   # mesh vertices follow the Basis key (the exporter writes them)
    me.vertices[i].co = me.vertices[i].co + Minv @ Vector((0.0, float(dy[i]), float(dz[i])))
me.update()
bpy.ops.object.select_all(action="DESELECT")
for o in objs: o.select_set(True)
bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={"ARMATURE", "MESH"},
    use_mesh_modifiers=False, mesh_smooth_type="FACE", use_tspace=True,
    add_leaf_bones=False, bake_anim=False, path_mode="STRIP")
