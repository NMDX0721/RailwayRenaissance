import bpy,sys
bpy.ops.wm.open_mainfile(filepath=sys.argv[sys.argv.index("--")+1])
o=bpy.data.objects["Suiyue_Body"]; k=o.data.shape_keys
print("KEYS",len(o.data.vertices),[b.name for b in k.key_blocks] if k else None)
