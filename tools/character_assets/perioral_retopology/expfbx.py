import bpy,sys
a=sys.argv[sys.argv.index("--")+1:]
bpy.ops.wm.open_mainfile(filepath=a[0])
for o in bpy.data.objects:
    if o.type=="MESH" and o.name!="Suiyue_Body": o.hide_set(True); o.select_set(False)
bpy.ops.export_scene.fbx(filepath=a[1],use_selection=False,object_types={'MESH'},add_leaf_bones=False,bake_anim=False)
print("EXPORTED")
