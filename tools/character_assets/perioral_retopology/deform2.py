# role-aware displacement transfer: lining+rim rows follow the cavity ring (high conductance), outer rows decay to the skin ring
import bpy,sys,numpy as np
a=sys.argv[sys.argv.index("--")+1:]; src=a[0]; dst=a[1]; keys=a[2].split(","); CHI=float(a[3]) if len(a)>3 else 30.0
bpy.ops.wm.open_mainfile(filepath=src)
o=bpy.data.objects["Suiyue_Body"]; me=o.data; sk=me.shape_keys.key_blocks
n=len(me.vertices); isn=np.zeros(n,np.int32); me.attributes['isnew'].data.foreach_get('value',isn); new=isn==1
role=np.zeros(n,np.int32); me.attributes['prole'].data.foreach_get('value',role)
E=np.zeros(len(me.edges)*2,np.int32); me.edges.foreach_get('vertices',E); E=E.reshape(-1,2)
nbr=[[] for _ in range(n)]
for a_,b_ in E:
    w=CHI if (role[a_]==1 or role[b_]==1) else 1.0
    nbr[a_].append((b_,w)); nbr[b_].append((a_,w))
idx=np.where(new)[0]
basis=np.zeros(n*3); sk['Basis'].data.foreach_get('co',basis); basis=basis.reshape(-1,3)
for kn in keys:
    k=sk[kn]; co=np.zeros(n*3); k.data.foreach_get('co',co); co=co.reshape(-1,3); d=co-basis; d[new]=0
    for it in range(1500):
        for i in idx:
            nb=nbr[i]; ws=sum(w for _,w in nb)
            d[i]=sum(d[j]*w for j,w in nb)/ws
    out=basis+d
    for i in idx: k.data[i].co=out[i]
    print("DEF2",kn,"done")
bpy.ops.wm.save_as_mainfile(filepath=dst)
