import bpy,numpy as np,sys,json
a=sys.argv[sys.argv.index("--")+1:]; bpy.ops.wm.open_mainfile(filepath=a[0]); out=a[1]
o=bpy.data.objects["Suiyue_Body"]; me=o.data; n=len(me.vertices); kb=me.shape_keys.key_blocks; M=np.array(o.matrix_world.to_3x3()); t=np.array(o.matrix_world.translation)
def arr(k):
    x=np.zeros(n*3); kb[k].data.foreach_get('co',x); return x.reshape(-1,3)
B=arr('Basis'); A=arr('Mouth_A'); isn=np.zeros(n,np.int32); me.attributes['isnew'].data.foreach_get('value',isn)
ed=np.zeros(len(me.edges)*2,np.int32); me.edges.foreach_get('vertices',ed); ed=ed.reshape(-1,2)
lb=np.linalg.norm(B[ed[:,0]]-B[ed[:,1]],axis=1); la=np.linalg.norm(A[ed[:,0]]-A[ed[:,1]],axis=1); ok=lb>2e-4; r=np.where(ok,la/np.maximum(lb,1e-9),1)
vs=np.ones(n)
for e in range(len(ed)):
    for v in ed[e]: vs[v]=max(vs[v],r[e])
W=(A@M.T+t); P=np.c_[W[:,0]*1000,(W[:,2]-1.4887)*1000,W[:,1]*1000,vs,isn]
m=(P[:,2]<-62)&(np.abs(P[:,0])<34)&(P[:,1]>-22)&(P[:,1]<16)
np.save(out,P[m]); print("SV",m.sum(),vs[m].max())
