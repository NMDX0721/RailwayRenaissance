"""E0.4-B2: cross-section data of the LEFT eye at several x stations (rest vs old Blink 100%) -> npz for plotting; plus UV/texture facts of the 360 'roller blind' sheet."""
import sys,json,numpy as np,bpy
D0="D:/Unity Project/RailwayRenaissance/Library/HairV2/E04C"
bpy.ops.wm.open_mainfile(filepath="D:/Unity Project/RailwayRenaissance/Library/HairV2/E02B/Suiyue_E02B.blend")
ob=bpy.data.objects["Suiyue_Body"]; me=ob.data; n=len(me.vertices); KB=me.shape_keys.key_blocks
Mw=np.array(ob.matrix_world)[:3,:3]; T=np.array(ob.matrix_world)[:3,3]
def arr(k):
    a=np.empty(n*3,np.float32); KB[k].data.foreach_get("co",a); return a.reshape(n,3).copy()
B=arr("Basis"); W=B@Mw.T+T; DB=(arr("Blink")-B)@Mw.T*1000
ed=np.empty(len(me.edges)*2,np.int32); me.edges.foreach_get("vertices",ed); ed=ed.reshape(-1,2)
me.calc_loop_triangles(); tri=np.empty(len(me.loop_triangles)*3,np.int32); me.loop_triangles.foreach_get("vertices",tri); tri=tri.reshape(-1,3)
tp=np.empty(len(me.loop_triangles),np.int32); me.loop_triangles.foreach_get("polygon_index",tp)
pm=np.load(D0+"/slot_pm.npz")["pm"]; tm=pm[tp]
par=np.arange(n)
def find(x):
    while par[x]!=x: par[x]=par[par[x]]; x=par[x]
    return x
for a,b in ed.tolist():
    ra,rb=find(a),find(b)
    if ra!=rb: par[ra]=rb
isl=np.array([find(i) for i in range(n)]); _,isl=np.unique(isl,return_inverse=True)
s1=np.zeros(n,bool); s1[tri[tm==1].ravel()]=True
R=(W[:,0]>0.003)&(W[:,0]<0.085)&(W[:,1]<-0.03)&(W[:,2]>1.505)&(W[:,2]<1.625)
idx=np.where(R)[0]
# UV per vertex (first loop)
uv=np.zeros((n,2),np.float32); lv=np.empty(len(me.loops),np.int32); me.loops.foreach_get("vertex_index",lv)
u=np.empty(len(me.loops)*2,np.float32); me.uv_layers[0].data.foreach_get("uv",u); u=u.reshape(-1,2); uv[lv]=u
np.savez_compressed(D0+"/section_data.npz",idx=idx,W=W[idx],D=DB[idx],isl=isl[idx],s1=s1[idx],uv=uv[idx])
sheet=np.where(isl==np.bincount(isl)[isl].argmax()*0+[i for i in set(isl[idx].tolist()) if (isl==i).sum()==360 and W[isl==i,0].mean()>0][0])[0] if True else None
print("sheet verts",len(sheet),"uv bbox",uv[sheet].min(0),uv[sheet].max(0))
# grid structure: group by rest position -> columns
key=np.round(W[sheet]*1e5).astype(np.int64); _,col=np.unique(key,axis=0,return_inverse=True); col=col.ravel()
cnt=np.bincount(col); print("columns",len(cnt),"members per column hist",np.bincount(cnt))
# rows: order members inside a column by old delta y
print("column x range mm",np.round(np.sort(W[sheet][:,0])[[0,-1]]*1000,1))
# texture sampling under the sheet UVs vs eye-margin area
