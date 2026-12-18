import bpy,numpy as np
def load(f,k):
    bpy.ops.wm.open_mainfile(filepath=f); o=bpy.data.objects["Suiyue_Body"]; me=o.data; n=len(me.vertices); kb=me.shape_keys.key_blocks
    def arr(k_):
        x=np.zeros(n*3); kb[k_].data.foreach_get('co',x); return x.reshape(-1,3)
    pr=np.zeros(n,np.int32); me.attributes['prole'].data.foreach_get('value',pr); isn=np.zeros(n,np.int32); me.attributes['isnew'].data.foreach_get('value',isn)
    return arr(k)-arr('Basis'),arr('Basis'),pr,isn,me
D1,B1,pr,isn,me=load("p1md.blend","Mouth_A"); D2,B2,_,_,me2=load("r8A.blend","Mouth_A")
d=np.linalg.norm(D2-D1,axis=1)*1000; bd=np.linalg.norm(B2-B1,axis=1)*1000
print("DIF basis moved verts",int((bd>1e-6).sum()),"A disp differs verts",int((d>1e-3).sum()))
for r in range(5):
    m=(pr==r)&(d>1e-3); print("DIF role",r,"n",int(m.sum()),"isnew",int((m&(isn==1)).sum()),"max mm",d[m].max().round(2) if m.any() else 0)
m=(d>1e-3)&(pr==0)&(isn==0); import numpy as np
print("DIF old role0 diff positions sample",np.round(B1[m][:8]*1000,1).tolist())
