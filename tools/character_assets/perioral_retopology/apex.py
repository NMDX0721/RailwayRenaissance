import bpy,numpy as np
bpy.ops.wm.open_mainfile(filepath="D:/Unity Project/RailwayRenaissance/Library/SuiyueWork/r8B2f.blend")
o=bpy.data.objects["Suiyue_Body"]; me=o.data; n=len(me.vertices); kb=me.shape_keys.key_blocks; M=np.array(o.matrix_world.to_3x3()); t=np.array(o.matrix_world.translation)
x=np.zeros(n*3); kb['Basis'].data.foreach_get('co',x); W=(x.reshape(-1,3)@M.T+t); W[:,2]-=1.4887; W*=1000
pr=np.zeros(n,np.int32); me.attributes['prole'].data.foreach_get('value',pr)
for r in (1,2,3,4):
    m=(pr==r)&(W[:,0]<0); print("APEX role",r,"n",m.sum(),"x range",W[m,0].min().round(1),W[m,0].max().round(1),"z range",W[m,2].min().round(1),W[m,2].max().round(1))
m=(pr==1)&(W[:,0]<-17); 
for i in np.where(m)[0][np.argsort(W[m,0])][:12]: print("APEX lining",i,W[i].round(2))
m=(pr==4)&(W[:,0]<-18)
for i in np.where(m)[0][np.argsort(W[m,0])][:12]: print("APEX rim",i,W[i].round(2))
