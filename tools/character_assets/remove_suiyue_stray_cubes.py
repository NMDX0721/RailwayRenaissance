"""Remove the stray 2 m Cube / Cube.001 mesh objects that ended up in Suiyue_Meshy_Base.fbx.

Run: blender -b --factory-startup -P remove_suiyue_stray_cubes.py -- <in.fbx> <out.fbx>
"""
import sys
import bpy
src, out = sys.argv[sys.argv.index("--") + 1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src, use_anim=False)
for o in list(bpy.data.objects):
    if o.type == "MESH" and o.name.startswith("Cube") and len(o.data.vertices) == 8:
        print("REMOVE", o.name)
        bpy.data.objects.remove(o, do_unlink=True)
bpy.ops.object.select_all(action="DESELECT")
for o in bpy.context.scene.objects: o.select_set(True)
bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={"ARMATURE", "MESH"},
    use_mesh_modifiers=False, mesh_smooth_type="FACE", use_tspace=True,
    add_leaf_bones=False, bake_anim=False, path_mode="STRIP")
