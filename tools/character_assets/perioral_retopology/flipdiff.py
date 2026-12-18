import bpy
def load(first,fn=None):
    if first:
        bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=fn,use_anim=False)
    else: bpy.ops.wm.open_mainfile(filepath=fn)
    o=bpy.data.objects["Suiyue_Body"]; M=o.matrix_world; d={}
    for f in o.data.polygons:
        c=M@f.center
        if c.z<1.52: continue
        key=tuple(sorted((round((M@o.data.vertices[i].co).x,5),round((M@o.data.vertices[i].co).y,5),round((M@o.data.vertices[i].co).z,5)) for i in f.vertices))
        d[key]=(M.to_3x3()@f.normal, tuple(round(x,4) for x in c))
    return d
A=load(True,"D:/Unity Project/RailwayRenaissance/Library/SuiyueWork/r72.fbx")
B=load(False,"D:/Unity Project/RailwayRenaissance/Library/SuiyueWork/p1l.blend")
fl=[(B[k][1],B[k][0].dot(A[k][0])) for k in B if k in A and B[k][0].dot(A[k][0])<0]
print("FLIPDIFF flipped",len(fl),fl[:8]); print("FLIPDIFF only in new",len([k for k in B if k not in A]),"only in old",len([k for k in A if k not in B]))
