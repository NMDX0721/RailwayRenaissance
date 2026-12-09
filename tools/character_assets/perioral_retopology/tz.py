import bpy,bmesh,numpy as np,sys
bpy.ops.wm.open_mainfile(filepath="D:/Unity Project/RailwayRenaissance/Library/SuiyueWork/r8A.blend")
o=bpy.data.objects["Suiyue_Body"]; me=o.data; n=len(me.vertices); M=np.array(o.matrix_world.to_3x3()); t=np.array(o.matrix_world.translation); kb=me.shape_keys.key_blocks
def arr(k):
    x=np.zeros(n*3); kb[k].data.foreach_get('co',x); return (x.reshape(-1,3)@M.T)+t
B=arr('Basis'); A=arr('Mouth_A')
bm=bmesh.new(); bm.from_mesh(me); uvl=bm.loops.layers.uv.active; cls=np.zeros(n,int)
for v in bm.verts:
    for l in v.link_loops:
        px,py=l[uvl].uv.x*4096,(1-l[uvl].uv.y)*4096
        if 1284<=px<1304 and 160<=py<=224: cls[v.index]=2
        elif 1264<=px<1284 and 160<=py<=224: cls[v.index]=1
        if cls[v.index]: break
role=np.zeros(n,np.int32); me.attributes['prole'].data.foreach_get('value',role)
ZC=1.4887
for nm,m in (("teeth",cls==2),("cav",cls==1)):
    zr=(B[m,2]-ZC)*1000; print("TZ",nm,"basis z rel min/max",zr.min().round(1),zr.max().round(1))
up=(cls==2)&((B[:,2]-ZC)*1000>-0.5)&(np.abs(B[:,0])<.01)
dn=(cls==2)&((B[:,2]-ZC)*1000<=-0.5)&(np.abs(B[:,0])<.01)
print("TZ upper teeth bottom z rel",((B[up,2]-ZC)*1000).min().round(2),"y front",(B[up,1].min()*1000).round(1),"| lower teeth top z rel",((B[dn,2]-ZC)*1000).max().round(2))
for r in (1,4):
    m=(role==r)&(np.abs(B[:,0])<.001); print("TZ role",r,"z rel",((B[m,2]-ZC)*1000).round(2)[:12],"y",(B[m,1]*1000).round(1)[:12])
print("TZ ---- x~0 verts: role, B(y,z) -> A(y,z) mm rel ZC")
m=np.where((np.abs(B[:,0])<.0006)&(B[:,1]<-.070)&(np.abs(B[:,2]-ZC)<.02))[0]
for i in sorted(m,key=lambda i:-B[i,2])[:40]:
    print("TZ",i,"role",role[i],"cls",cls[i],"B",(B[i,1]*1000).round(1),((B[i,2]-ZC)*1000).round(1),"->",(A[i,1]*1000).round(1),((A[i,2]-ZC)*1000).round(1))
