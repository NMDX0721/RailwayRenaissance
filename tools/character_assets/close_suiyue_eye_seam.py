"""Collapse eyeball corner vertices toward the closed-lid seam in the Blink shape keys.

Run: blender -b --factory-startup -P close_suiyue_eye_seam.py -- <in.fbx> <out.fbx>
Without this the eyeball polygons (material slot 1) poke through the closed seam at the inner and
outer corners and show as pale slivers.
"""
import sys
import bpy
import numpy as np

src, out = sys.argv[sys.argv.index("--") + 1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src, use_anim=False)
ob = bpy.data.objects["Suiyue_Body"]
me = ob.data
polys1 = [p for p in me.polygons if p.material_index == 1]
v1 = {v for p in polys1 for v in p.vertices}
v0 = {v for p in me.polygons if p.material_index == 0 for v in p.vertices}
eyeonly = sorted(v1 - v0)
shared = sorted(v1 & v0)
basis = np.array([v.co[:] for v in me.vertices])


def smooth(x, a, b):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


sides = {}
for s in (-1, 1):
    idx = [i for i in eyeonly if np.sign(basis[i][0]) == s]
    xs = basis[idx, 0]
    sides[s] = {"idx": idx, "cx": (xs.min() + xs.max()) / 2, "hw": (xs.max() - xs.min()) / 2}
    print("side", s, len(idx), sides[s]["cx"], sides[s]["hw"])

for name in ("Blink", "Blink_L", "Blink_R"):
    kb = me.shape_keys.key_blocks[name]
    co = np.array([d.co[:] for d in kb.data])
    for s, info in sides.items():
        sh = [i for i in shared if np.sign(basis[i][0]) == s]
        moved = np.abs(co[sh] - basis[sh]).max() if sh else 0
        if moved < 1e-4:
            continue
        # mesh space: Y is up, Z is toward the camera. The closed seam height follows the lids that moved.
        mv = [i for i in sh if np.abs(co[i] - basis[i]).max() >= 1e-4]
        bins = np.round(co[mv, 0] / 0.002).astype(int)
        seam_x = np.array([co[mv, 0][bins == b].mean() for b in np.unique(bins)])
        seam_y = np.array([co[mv, 1][bins == b].mean() for b in np.unique(bins)])
        zseam = seam_y.mean()
        side_v = [i for i in sorted(v1) if np.sign(basis[i][0]) == s]
        side_v = [i for i in sorted(v1) if np.sign(basis[i][0]) == s]
        # every slot-1 vertex goes onto the seam line, including the lid-cut vertices that move only part way
        # leave the vertices shared with the static lash ribbon alone; they never move in the original key
        moved_all = {i for i in side_v if np.abs(co[i] - basis[i]).max() >= 1e-4}
        idx = np.array([i for i in side_v if (i not in v0) or (i in moved_all)])
        co[idx, 1] = np.interp(basis[idx, 0], seam_x, seam_y)
        only = np.array([i for i in side_v if i not in v0])
        co[only, 2] = basis[only, 2] - 0.004      # eyeball body sinks well behind the closed lids
        print(name, "side", s, "collapsed", len(idx), "zseam", zseam)
    for i, d in enumerate(kb.data):
        d.co = co[i]

bpy.ops.object.select_all(action="DESELECT")
for o in bpy.context.scene.objects:
    o.select_set(True)
bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={"ARMATURE", "MESH"}, use_mesh_modifiers=False,
                         mesh_smooth_type="FACE", use_tspace=True, add_leaf_bones=False, bake_anim=False, path_mode="STRIP")
