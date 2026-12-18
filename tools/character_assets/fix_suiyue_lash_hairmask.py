"""Clear the hair mask (vertex colour G) on the skin around the eyes.

The painted lash band was flagged as hair, so the shader added an anisotropic hair glint on it:
a thin grey arc running parallel to the lash (looked like a doubled lash line).
Run: blender -b --factory-startup -P fix_suiyue_lash_hairmask.py -- <in.fbx> <out.fbx>
"""
import sys
import bpy
import numpy as np

src, out = sys.argv[sys.argv.index("--") + 1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src, use_anim=False)
objects = list(bpy.context.scene.objects)
body = bpy.data.objects["Suiyue_Body"]
me = body.data
M = body.matrix_world
ca = me.color_attributes.active_color or me.color_attributes[0]
n = len(me.loops)
col = np.empty(n * 4, dtype=np.float32)
ca.data.foreach_get("color", col)
col = col.reshape(-1, 4)
vi = np.array([l.vertex_index for l in me.loops])
pos = np.array([(M @ v.co)[:] for v in me.vertices])[vi]
zone = (np.abs(np.abs(pos[:, 0]) - .048) < .036) & (pos[:, 2] > 1.515) & (pos[:, 2] < 1.581) & (pos[:, 1] < -.02)
hit = zone & (col[:, 1] > .02)
print("HAIRMASK cleared loops", int(hit.sum()))
col[hit, 1] = 0.0
ca.data.foreach_set("color", col.ravel())
me.update()
bpy.ops.object.select_all(action="DESELECT")
for o in objects:
    o.select_set(True)
bpy.ops.export_scene.fbx(
    filepath=out, use_selection=True, object_types={"ARMATURE", "MESH"},
    use_mesh_modifiers=False, mesh_smooth_type="FACE", use_tspace=True,
    add_leaf_bones=False, bake_anim=False, path_mode="STRIP",
)
