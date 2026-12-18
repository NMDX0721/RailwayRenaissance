import bpy,numpy as np,sys
a=sys.argv[sys.argv.index("--")+1:]; src,w=a[0],float(a[1])
bpy.ops.wm.open_mainfile(filepath=src); o=bpy.data.objects["Suiyue_Body"]; me=o.data; n=len(me.vertices); kb=me.shape_keys.key_blocks
def arr(k):
    x=np.zeros(n*3); kb[k].data.foreach_get('co',x); return x.reshape(-1,3)
B=arr('Basis'); A=B+w*(arr('Mouth_A')-B); isn=np.zeros(n,np.int32); me.attributes['isnew'].data.foreach_get('value',isn)
def nrm(P,vs):
    p=P[list(vs)]; return np.cross(p[1]-p[0],p[2]-p[0]) if len(vs)==3 else np.cross(p[2]-p[0],p[3]-p[1])
f=0; fo=0
for p in me.polygons:
    vs=p.vertices
    if np.dot(nrm(B,vs),nrm(A,vs))<0:
        fo+=1; f+= any(isn[v] for v in vs); M=np.array(o.matrix_world.to_3x3()); t_=np.array(o.matrix_world.translation); c=(B[list(vs)].mean(0)@M.T+t_-[0,0,1.4887])*1000; print('FLIPW at',c.round(1),'new' if any(isn[v] for v in vs) else 'old','mat',p.material_index)
print("FLIPW",w,"all",fo,"new",f)
