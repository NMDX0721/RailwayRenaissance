import bpy,sys
bpy.ops.wm.open_mainfile(filepath=sys.argv[sys.argv.index("--")+1])
me=bpy.data.objects["Suiyue_Body"].data
print("KEYS",[k.name for k in me.shape_keys.key_blocks])
