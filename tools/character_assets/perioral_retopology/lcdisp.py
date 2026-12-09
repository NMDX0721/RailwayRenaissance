import bpy,sys,numpy as np
bpy.ops.wm.open_mainfile(filepath=sys.argv[sys.argv.index("--")+1])
o=bpy.data.objects["Suiyue_Body"]; me=o.data; sk=me.shape_keys.key_blocks; Mw=np.array(o.matrix_world)
n=len(me.vertices); isn=np.zeros(n,np.int32); me.attributes['isnew'].data.foreach_get('value',isn)
role=np.zeros(n,np.int32); me.attributes['prole'].data.foreach_get('value',role)
b=np.zeros(n*3); sk['Basis'].data.foreach_get('co',b); b=b.reshape(-1,3)
for kn in ("Mouth_A",):
    k=np.zeros(n*3); sk[kn].data.foreach_get('co',k); d=(k.reshape(-1,3)-b)@Mw[:3,:3].T
    E=np.zeros(len(me.edges)*2,np.int32); me.edges.foreach_get('vertices',E); E=E.reshape(-1,2)
    lc=set()
    for a_,b_ in E:
        if role[a_]==1 and isn[b_]==0: lc.add(b_)
        if role[b_]==1 and isn[a_]==0: lc.add(a_)
    W=b@Mw[:3,:3].T+Mw[:3,3]
    rows=sorted([(round(W[i,0]*1e3,1),round((W[i,2]-1.4887)*1e3,1),round(d[i,1]*1e3,1),round(d[i,2]*1e3,1)) for i in lc if abs(W[i,0])<.0125])
    print("LC count",len(lc)); [print("LCD",r) for r in rows]
    # also old skin boundary displacement near ring
