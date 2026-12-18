import bpy,sys,numpy as np
bpy.ops.wm.open_mainfile(filepath=sys.argv[sys.argv.index("--")+1])
o=bpy.data.objects["Suiyue_Body"]; me=o.data; sk=me.shape_keys.key_blocks; M=np.array(o.matrix_world.to_3x3()); t=np.array(o.matrix_world.translation)
n=len(me.vertices); isn=np.zeros(n,np.int32); me.attributes['isnew'].data.foreach_get('value',isn); new=isn==1
def arr(k):
    x=np.zeros(n*3); sk[k].data.foreach_get('co',x); return x.reshape(-1,3)
B=arr('Basis'); A=arr('Mouth_A')
for p in me.polygons:
    vs=list(p.vertices)
    if not any(new[v] for v in vs): continue
    b=B[vs]; v=A[vs]
    c1=np.cross(v[1]-v[0],v[2]-v[0]); c0=np.cross(b[1]-b[0],b[2]-b[0])
    if c1@c0<0:
        # full polygon (Newell) normals
        def nw(P): return sum(np.cross(P[i],P[(i+1)%len(P)]) for i in range(len(P)))
        print("KMLOC face",p.index,"nv",len(vs),"first-triple flip; Newell dot",float(nw(v)@nw(b)),"area_b mm2",float(np.linalg.norm(nw(b))/2*1e6),"pos mm",((b.mean(0)@M.T+t-[0,0,1.4887])*1000).round(1),"roles")
