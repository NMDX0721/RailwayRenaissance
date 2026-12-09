import bpy,sys,numpy as np
def keys(first,fn):
    if first: bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=fn,use_anim=False)
    else: bpy.ops.wm.open_mainfile(filepath=fn)
    o=bpy.data.objects["Suiyue_Body"]; me=o.data; n=len(me.vertices); kb=me.shape_keys.key_blocks; M=np.array(o.matrix_world.to_3x3()); t=np.array(o.matrix_world.translation)
    def arr(k):
        x=np.zeros(n*3); kb[k].data.foreach_get('co',x); return (x.reshape(-1,3)@M.T)+t
    return n,arr('Basis'),arr('Mouth_A'),arr('Blink')
n1,B1,A1,K1=keys(False,"D:/Unity Project/RailwayRenaissance/Library/SuiyueWork/r8A3.blend")
n2,B2,A2,K2=keys(True,"D:/Unity Project/RailwayRenaissance/Library/SuiyueWork/r8A3.fbx")
print("FXCMP verts",n1,n2,"basis max diff mm",np.abs(B1-B2).max()*1000,"A displacement max diff mm",np.abs((A1-B1)-(A2-B2)).max()*1000,"Blink disp diff mm",np.abs((K1-B1)-(K2-B2)).max()*1000)
