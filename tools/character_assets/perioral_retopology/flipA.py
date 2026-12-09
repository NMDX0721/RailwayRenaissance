import bpy,numpy as np,sys
bpy.ops.wm.open_mainfile(filepath=sys.argv[sys.argv.index("--")+1]); key=sys.argv[sys.argv.index("--")+2]
o=bpy.data.objects["Suiyue_Body"]; me=o.data; n=len(me.vertices); kb=me.shape_keys.key_blocks
def arr(k):
    x=np.zeros(n*3); kb[k].data.foreach_get('co',x); return x.reshape(-1,3)
B=arr('Basis'); A=arr(key); isn=np.zeros(n,np.int32); me.attributes['isnew'].data.foreach_get('value',isn); pr=np.zeros(n,np.int32); me.attributes['prole'].data.foreach_get('value',pr)
ZC=1.4887; M=np.array(o.matrix_world.to_3x3()); t=np.array(o.matrix_world.translation)
def nrm(P,vs):
    p=P[list(vs)]; return np.cross(p[1]-p[0],p[2]-p[0]) if len(vs)==3 else np.cross(p[2]-p[0],p[3]-p[1])
from collections import Counter
c=Counter(); ex=[]
for p in me.polygons:
    vs=p.vertices
    if not any(isn[v] for v in vs): continue
    a=nrm(B,vs); b=nrm(A,vs)
    if np.dot(a,b)<0:
        cen=(B[list(vs)].mean(0)@M.T+t); roles=tuple(sorted(set(int(pr[v]) for v in vs)))
        c[(roles,"up" if cen[2]>ZC else "lo")]+=1
        if len(ex)<6: ex.append((roles,tuple(np.round(((cen-[0,0,ZC])*1000),1))))
print("FLIPA",key,sum(c.values()),dict(c)); print("FLIPA ex",ex)
