"""E0.4-B1 exploration (read-only): coincident-vertex groups near the eyes on E0.2-B, per member details."""
import sys,json,numpy as np,bpy
from collections import defaultdict,Counter
bpy.ops.wm.open_mainfile(filepath="D:/Unity Project/RailwayRenaissance/Library/HairV2/E02B/Suiyue_E02B.blend")
ob=bpy.data.objects["Suiyue_Body"]; me=ob.data; n=len(me.vertices); KB=me.shape_keys.key_blocks
Mw=np.array(ob.matrix_world)[:3,:3]; T=np.array(ob.matrix_world)[:3,3]
def arr(k):
    a=np.empty(n*3,np.float32); KB[k].data.foreach_get("co",a); return a.reshape(n,3).copy()
B=arr("Basis"); W=B@Mw.T+T; DB=(arr("Blink")-B)@Mw.T*1000; DL=(arr("Blink_L")-B)@Mw.T*1000; DR=(arr("Blink_R")-B)@Mw.T*1000
cx=np.clip(np.abs(W[:,0]),0.015,0.075); cy=np.clip(W[:,1],-0.085,-0.035); cz=np.clip(W[:,2],1.545,1.64)
dbox=np.sqrt((np.abs(W[:,0])-cx)**2+(W[:,1]-cy)**2+(W[:,2]-cz)**2)*1000
ed=np.empty(len(me.edges)*2,np.int32); me.edges.foreach_get("vertices",ed); ed=ed.reshape(-1,2)
me.calc_loop_triangles(); tri=np.empty(len(me.loop_triangles)*3,np.int32); me.loop_triangles.foreach_get("vertices",tri); tri=tri.reshape(-1,3)
tp=np.empty(len(me.loop_triangles),np.int32); me.loop_triangles.foreach_get("polygon_index",tp)
pm=np.empty(len(me.polygons),np.int32); me.polygons.foreach_get("material_index",pm); tm=pm[tp]
par=np.arange(n)
def find(x):
    while par[x]!=x: par[x]=par[par[x]]; x=par[x]
    return x
for a,b in ed.tolist():
    ra,rb=find(a),find(b)
    if ra!=rb: par[ra]=rb
isl=np.array([find(i) for i in range(n)]); _,isl=np.unique(isl,return_inverse=True)
s0=np.zeros(n,bool); s1=np.zeros(n,bool); s0[tri[tm==0].ravel()]=True; s1[tri[tm==1].ravel()]=True
# boundary edges
ec=Counter()
for p in me.polygons:
    vs=list(p.vertices)
    for i in range(len(vs)):
        a,b=vs[i],vs[(i+1)%len(vs)]; ec[(min(a,b),max(a,b))]+=1
bnd=np.zeros(n,np.int32)
for (a,b),c in ec.items():
    if c==1: bnd[a]+=1; bnd[b]+=1
key=np.round(W*1e5).astype(np.int64); _,gid=np.unique(key,axis=0,return_inverse=True); gid=gid.ravel()
grp=defaultdict(list)
for v in np.where(dbox<=40)[0]: grp[gid[v]].append(v)
isize=Counter(isl.tolist())
# island summary near eyes
print("ISLANDS near eye (dbox<=14):")
for i,c in Counter(isl[dbox<=14].tolist()).most_common():
    m=isl==i; print(" isl",i,"verts",isize[i],"near",c,"slot0",int((m&s0).sum()),"slot1",int((m&s1).sum()),"moving>1",int((m&(np.linalg.norm(DB,axis=1)>1)).sum()),"bbox",np.round(W[m].min(0)*1000).tolist(),np.round(W[m].max(0)*1000).tolist())
rows=[]
for g,vs in grp.items():
    if len(vs)<2: continue
    d=DB[vs]; mis=float(np.linalg.norm(d[:,None]-d[None],axis=2).max())
    rows.append((mis,g,vs))
rows.sort(key=lambda r:-r[0])
side=lambda v:"L" if W[v,0]>0 else "R"
print("groups total",len(rows),"mis>0.1",sum(r[0]>0.1 for r in rows),">1",sum(r[0]>1 for r in rows))
print("group size hist",Counter(len(r[2]) for r in rows))
for mis,g,vs in rows[:40]:
    if mis<0.5: break
    print(f"G{g} {side(vs[0])} mis={mis:.1f} pos={np.round(W[vs[0]]*1000,1).tolist()} dbox={dbox[vs[0]]:.1f}")
    for v in vs: print(f"    v{v} isl{isl[v]}({isize[isl[v]]}) s0={int(s0[v])} s1={int(s1[v])} bnd={bnd[v]} DB={np.round(DB[v],1).tolist()}")
