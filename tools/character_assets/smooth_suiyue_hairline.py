"""Re-shape the hairline-lowering falloff of Suiyue_Hair so it blends in without a dent where the dropped fringe meets the
untouched hair (the first version, lower_suiyue_hairline.py, used a narrow falloff).
It first removes the old displacement (fixed-point on the Basis positions, DROP 20 mm / 1.5 mm forward), then applies the same
drop with wider, smoother weights; the same delta goes on every shape key.
Run: blender -b --factory-startup -P smooth_suiyue_hairline.py -- <in.fbx> <out.fbx>"""
import sys
import bpy
import numpy as np
from mathutils import Vector
src, out = sys.argv[sys.argv.index("--") + 1:][:2]
DROP, FWD = .020, .0015
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src, use_anim=False)
objs = list(bpy.context.scene.objects)
hair = bpy.data.objects["Suiyue_Hair"]; me = hair.data; M = hair.matrix_world; kb = me.shape_keys.key_blocks
P = np.array([(M @ d.co)[:] for d in kb[0].data])
def sm(t): t = np.clip(t, 0, 1); return t * t * (3 - 2 * t)
def w_old(P):
    x, y, z = P[:, 0], P[:, 1], P[:, 2]
    return sm((z - 1.575) / .035) * (1 - sm((z - 1.70) / .07)) * (1 - sm((np.abs(x) - .035) / .035)) * sm((-y - .045) / .04)
def w_new(P):
    x, y, z = P[:, 0], P[:, 1], P[:, 2]
    return sm((z - 1.565) / .055) * (1 - sm((z - 1.70) / .09)) * (1 - sm((np.abs(x) - .020) / .075)) * sm((-y - .040) / .06)
P0 = P.copy()
for _ in range(10):                                   # original (pre-drop) positions
    w = w_old(P0); P0 = P + np.stack([0 * w, FWD * w, DROP * w], 1)
wo, wn = w_old(P0), w_new(P0)
dz = -DROP * (wn - wo); dy = -FWD * (wn - wo)
print("SMOOTH moved", int((abs(wn - wo) > 1e-4).sum()), "max |dz| mm", float(abs(dz).max() * 1000))
Minv = M.inverted().to_3x3()
idx = np.nonzero(abs(wn - wo) > 1e-5)[0]
for key in kb:
    for i in idx: key.data[i].co = key.data[i].co + Minv @ Vector((0.0, float(dy[i]), float(dz[i])))
for i in idx: me.vertices[i].co = me.vertices[i].co + Minv @ Vector((0.0, float(dy[i]), float(dz[i])))
me.update()
bpy.ops.object.select_all(action="DESELECT")
for o in objs: o.select_set(True)
bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={"ARMATURE", "MESH"},
    use_mesh_modifiers=False, mesh_smooth_type="FACE", use_tspace=True, add_leaf_bones=False, bake_anim=False, path_mode="STRIP")
