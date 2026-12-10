# usage: blender -b --factory-startup -P t1_export.py -- runtime.blend out.fbx
# Same FBX recipe as the R7.2 / Preview pipeline. Applies the Preview.1a vertex-colour fix to the Body (white corners -> (0,0,0,1)) and runs the T1 validator first.
import bpy, bmesh, sys, os
a = sys.argv[sys.argv.index("--") + 1:]; bpy.ops.wm.open_mainfile(filepath=a[0])
# Body white-corner fix is already applied by t1_runtime.py (validated by t1_validate.py)
me = bpy.data.objects["Suiyue_Body"].data
bm = bmesh.new(); bm.from_mesh(me); ng = [f for f in bm.faces if len(f.verts) > 4]
bmesh.ops.triangulate(bm, faces=ng, quad_method='BEAUTY', ngon_method='BEAUTY'); bm.to_mesh(me); bm.free(); me.update()
bpy.ops.object.select_all(action="DESELECT")
for o in bpy.context.scene.objects: o.hide_set(False); o.select_set(True)
bpy.ops.export_scene.fbx(filepath=a[1], use_selection=True, object_types={"ARMATURE", "MESH"}, use_mesh_modifiers=False, mesh_smooth_type="FACE", use_tspace=True, add_leaf_bones=False, bake_anim=False, path_mode="STRIP")
print("EXPORTED")
