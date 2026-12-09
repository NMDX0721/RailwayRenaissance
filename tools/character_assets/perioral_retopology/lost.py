import bpy
def load(first,fn):
    if first: bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=fn,use_anim=False)
    else: bpy.ops.wm.open_mainfile(filepath=fn)
    o=bpy.data.objects["Suiyue_Body"]; M=o.matrix_world; d={}
    for f in o.data.polygons:
        k=tuple(sorted(tuple(round(c,5) for c in (M@o.data.vertices[i].co)) for i in f.vertices))
        d.setdefault(k,[]).append((f.index,f.material_index,tuple(round(x,4) for x in (M@f.center))))
    return d
A=load(True,"D:/Unity Project/RailwayRenaissance/Library/SuiyueWork/r72.fbx"); B=load(False,"D:/Unity Project/RailwayRenaissance/Library/SuiyueWork/p1m.blend")
n=0
for k,v in A.items():
    if len(B.get(k,[]))<len(v):
        n+=len(v)-len(B.get(k,[]))
        if v[0][2][2]>1.52: print("LOST",v,"remaining",len(B.get(k,[])))
print("LOST total",n)
