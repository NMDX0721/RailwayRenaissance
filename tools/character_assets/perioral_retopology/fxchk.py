import bpy,sys
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=sys.argv[sys.argv.index("--")+1],use_anim=False)
for o in bpy.data.objects:
    if o.type=="MESH": print("FX",o.name,len(o.data.vertices),[k.name for k in o.data.shape_keys.key_blocks] if o.data.shape_keys else None)
