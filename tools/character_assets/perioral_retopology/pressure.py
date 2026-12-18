# usage: blender -b -P pressure.py -- in.blend Aval test(lift|stretch|tuck|none) out.blend   : Basis + Aval*(A-Basis) + synthetic corner expression displacement (mm)
import bpy,sys,numpy as np
a=sys.argv[sys.argv.index("--")+1:]; bpy.ops.wm.open_mainfile(filepath=a[0]); av=float(a[1]); test=a[2]; dst=a[3]
o=bpy.data.objects["Suiyue_Body"]; me=o.data; n=len(me.vertices); kb=me.shape_keys.key_blocks; M=np.array(o.matrix_world.to_3x3()); Mi=np.linalg.inv(M); t=np.array(o.matrix_world.translation)
def arr(k):
    x=np.zeros(n*3); kb[k].data.foreach_get('co',x); return x.reshape(-1,3)
B=arr('Basis'); P=B+av*(arr('Mouth_A')-B)
W=(B@M.T+t); xm=np.abs(W[:,0])*1000; sg=np.sign(W[:,0]); zr=(W[:,2]-1.4887)*1000; ymm=W[:,1]*1000
g=np.exp(-(((xm-20.0)/6.0)**2)-((zr/7.0)**2))*(ymm<-55)
D=np.zeros((n,3))
if test=="lift": D[:,2]=3.0*g
if test=="stretch": D[:,0]=sg*2.0*g
if test=="tuck": D[:,0]=-sg*2.0*g; D[:,1]=1.0*g
Dl=(D/1000.0)@Mi.T
o.shape_key_clear(); me.vertices.foreach_set('co',(P+Dl).ravel()); me.update(); bpy.ops.wm.save_as_mainfile(filepath=dst)
ed=np.zeros(len(me.edges)*2,np.int32); me.edges.foreach_get('vertices',ed); ed=ed.reshape(-1,2)
isn=np.zeros(n,np.int32); me.attributes['isnew'].data.foreach_get('value',isn)
Q=P+Dl; lb=np.linalg.norm(B[ed[:,0]]-B[ed[:,1]],axis=1); la=np.linalg.norm(Q[ed[:,0]]-Q[ed[:,1]],axis=1)
m=((isn[ed[:,0]]==1)|(isn[ed[:,1]]==1))&(lb>2e-4); r=la/np.maximum(lb,1e-9)
print("PRESS",test,"A",av,"stretch max",r[m].max().round(2))
