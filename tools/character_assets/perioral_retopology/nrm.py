import bpy,sys
bpy.ops.wm.open_mainfile(filepath=sys.argv[sys.argv.index("--")+1])
me=bpy.data.objects["Suiyue_Body"].data
print("NRM custom",me.has_custom_normals,"smooth faces",sum(1 for p in me.polygons if p.use_smooth),len(me.polygons))
import bmesh
bm=bmesh.new(); bm.from_mesh(me); il=bm.verts.layers.int['isnew']
nf=[f for f in bm.faces if any(v[il] for v in f.verts)]
print("NRM new faces smooth",sum(1 for f in nf if f.smooth),len(nf))
