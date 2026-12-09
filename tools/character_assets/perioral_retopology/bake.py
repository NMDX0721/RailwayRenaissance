import bpy,sys,numpy as np
a=sys.argv[sys.argv.index("--")+1:]; bpy.ops.wm.open_mainfile(filepath=a[0]); key,val,dst=a[1],float(a[2]),a[3]
o=bpy.data.objects["Suiyue_Body"]; me=o.data; n=len(me.vertices); kb=me.shape_keys.key_blocks
def arr(k):
    x=np.zeros(n*3); kb[k].data.foreach_get('co',x); return x.reshape(-1,3)
P=arr('Basis')+val*(arr(key)-arr('Basis'))
o.shape_key_clear()
me.vertices.foreach_set('co',P.ravel()); me.update(); bpy.ops.wm.save_as_mainfile(filepath=dst); print("BAKED")
