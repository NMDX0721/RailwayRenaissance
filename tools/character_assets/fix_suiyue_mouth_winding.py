"""Flip the mouth-interior triangles (cavity / teeth sheets) that face away from the camera.

Cull Back hid them, which showed as jagged see-through shards inside open vowels.
Run: blender -b --factory-startup -P fix_suiyue_mouth_winding.py -- <in.fbx> <out.fbx>
Inside pieces are the last 1092 vertices of Suiyue_Body (cavity 630, teeth 165, tongue 297); the face looks toward -Y.
"""
import sys
import bmesh
import bpy

src, out = sys.argv[sys.argv.index("--") + 1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src, use_anim=False)
objects = list(bpy.context.scene.objects)
body = bpy.data.objects["Suiyue_Body"]
me = body.data
M = body.matrix_world
n = len(me.vertices)
first = n - 1092
basis = me.shape_keys.key_blocks[0].data
bm = bmesh.new()
bm.from_mesh(me)
bm.verts.ensure_lookup_table()
bad = []
for f in bm.faces:
    if min(v.index for v in f.verts) < first:
        continue
    a, b, c = [M @ basis[v.index].co for v in f.verts[:3]]
    if (b - a).cross(c - a).y > 0:
        bad.append(f)
print("FLIP", len(bad))
bmesh.ops.reverse_faces(bm, faces=bad)
bm.to_mesh(me)
bm.free()
me.update()
bpy.ops.object.select_all(action="DESELECT")
for o in objects:
    o.select_set(True)
bpy.ops.export_scene.fbx(
    filepath=out, use_selection=True, object_types={"ARMATURE", "MESH"},
    use_mesh_modifiers=False, mesh_smooth_type="FACE", use_tspace=True,
    add_leaf_bones=False, bake_anim=False, path_mode="STRIP",
)
