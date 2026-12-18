import bpy,sys,numpy as np
bpy.ops.wm.open_mainfile(filepath=sys.argv[sys.argv.index("--")+1])
o=bpy.data.objects["Suiyue_Body"]; me=o.data; sk=me.shape_keys.key_blocks; Mw=np.array(o.matrix_world)
n=len(me.vertices); role=np.zeros(n,np.int32); me.attributes['prole'].data.foreach_get('value',role)
b=np.zeros(n*3); sk['Basis'].data.foreach_get('co',b); b=b.reshape(-1,3)
k=np.zeros(n*3); sk['Mouth_A'].data.foreach_get('co',k); d=(k.reshape(-1,3)-b)@Mw[:3,:3].T
W=b@Mw[:3,:3].T+Mw[:3,3]
for r in (1,4,2):
    sel=[i for i in range(n) if role[i]==r and abs(W[i,0])<.0013]
    print("ROLE",r,sorted([(round((W[i,2]-1.4887)*1e3,1),round(W[i,1]*1e3,1),round(d[i,2]*1e3,1)) for i in sel]))
