import sys,bpy
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=sys.argv[sys.argv.index("--")+1],use_anim=False)
b=bpy.data.objects["Suiyue_Body"]; print("REIMP verts",len(b.data.vertices),"tris",sum(len(p.vertices)-2 for p in b.data.polygons),"keys",len(b.data.shape_keys.key_blocks),"mats",len(b.data.materials),"vgroups",len(b.vertex_groups))
