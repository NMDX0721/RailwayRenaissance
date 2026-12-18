"""E0.4-B1 semantic classification of coincident vertex groups near the eyes (read-only on E0.2-B baseline).
Writes Library/HairV2/E04B/classes.npz and tools/SuiyueHairV2/e04b1/classification.json"""
import sys,os,json,hashlib,numpy as np,bpy
from collections import defaultdict,Counter
FBXP="D:/Unity Project/RailwayRenaissance/Assets/Models/Characters/Suiyue/Suiyue_Meshy_Base.fbx"
assert hashlib.sha256(open(FBXP,"rb").read()).hexdigest()=="a2a0fcefb6a5e9051ee27291081dcb82bbbd0a7148cfccfce3be7ac0293554b1"
OUT="D:/Unity Project/RailwayRenaissance/tools/SuiyueHairV2/e04b1"; os.makedirs(OUT,exist_ok=True)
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
isl=np.array([find(i) for i in range(n)]); _,isl=np.unique(isl,return_inverse=True); isz=np.bincount(isl)
s0=np.zeros(n,bool); s1=np.zeros(n,bool); s0[tri[tm==0].ravel()]=True; s1[tri[tm==1].ravel()]=True
ec=Counter()
for p in me.polygons:
    vs=list(p.vertices)
    for i in range(len(vs)): a,b=vs[i],vs[(i+1)%len(vs)]; ec[(min(a,b),max(a,b))]+=1
bnd=np.zeros(n,np.int32)
for (a,b),c in ec.items():
    if c==1: bnd[a]+=1; bnd[b]+=1
# vertex normals (area weighted, rest, world), slot-0 faces only
P=W; nr=np.cross(P[tri[:,1]]-P[tri[:,0]],P[tri[:,2]]-P[tri[:,0]]); vn=np.zeros((n,3))
for k in range(3): np.add.at(vn,tri[:,k],nr)
vnn=vn/(np.linalg.norm(vn,axis=1)[:,None]+1e-20)
nbrs=[[] for _ in range(n)]
for a,b in ed.tolist(): nbrs[a].append(b); nbrs[b].append(a)
key=np.round(W*1e5).astype(np.int64); _,gid=np.unique(key,axis=0,return_inverse=True); gid=gid.ravel()
grp=defaultdict(list)
for v in np.where(dbox<=40)[0]: grp[gid[v]].append(v)
rows=[]; cls=np.zeros(n,np.int8); gclass={}
fm=np.bincount(isl,weights=(np.linalg.norm(DB,axis=1)>1).astype(float))/np.maximum(isz,1)   # fraction of an island driven by Blink
LAB={0:"none",1:"A",2:"B",3:"C"}
for g,vs in grp.items():
    if len(vs)<2: continue
    d=DB[vs]; spread=float(np.linalg.norm(d[:,None]-d[None],axis=2).max())
    vset=set(vs)
    conn=any(u in vset for v in vs for u in nbrs[v])        # zero-length edges between members = degenerate cluster
    has_s1=bool(s1[vs].any()); has_s0=bool(s0[vs].any())
    # normals agreement (min pairwise dot)
    nn=vnn[vs]; md=float((nn@nn.T).min())
    isls=set(isl[vs].tolist())
    # neighbour-expected delta per member (neighbours not in the group)
    res=[]
    for v in vs:
        us=[u for u in nbrs[v] if u not in vset]
        if us: e=float(np.linalg.norm(DB[v]-DB[us].mean(0))); gmax=float(np.linalg.norm(DB[us]-DB[v],axis=1).max())
        else: e=-1.0; gmax=-1.0
        res.append((e,gmax,len(us)))
    if spread<=0.1: c=0; why="consistent"
    elif has_s1 and has_s0: c=3; why="eye disc (slot1) with skin (slot0)"
    elif len(isls)==1 and isz[isl[vs[0]]]>=50 and fm[isl[vs[0]]]>=0.9: c=3; why='island fully driven by Blink and folded at rest (tucked lid pleat that unrolls)'
    elif conn: c=3; why="members edge-connected (degenerate fold cluster, pleat at rest)"
    elif md<0.3: c=3; why=f"normals not aligned (min dot {md:.2f}): overlapping/back-to-back/perpendicular surfaces"
    elif len(isls)==1: c=1; why="same island, normals aligned: UV/normal seam duplicate"
    else: c=2; why="different islands, normals aligned: seam between skin pieces"
    cls[vs]=c; gclass[int(g)]=c
    rows.append(dict(g=int(g),side="L" if W[vs[0],0]>0 else "R",cls=LAB[c],why=why,n=len(vs),islands=len(isls),spread_mm=round(spread,2),min_normal_dot=round(md,2),
       pos_mm=[round(float(x)*1000,1) for x in W[vs[0]]],members=[dict(v=int(v),isl=int(isl[v]),isl_sz=int(isz[isl[v]]),bnd=int(bnd[v]),s1=bool(s1[v]),D=[round(float(x),2) for x in DB[v]],e_nbr_mm=round(r[0],2),n_nbr=r[2]) for v,r in zip(vs,res)]))
cnt=Counter((r["side"],r["cls"]) for r in rows if r["cls"]!="none")
print("CLASS COUNTS (coincident groups, dbox<=40, spread>0.1mm)",dict(cnt))
for c in ("A","B","C"):
    for sd in ("L","R"):
        rr=[r for r in rows if r["cls"]==c and r["side"]==sd]
        if rr: print(c,sd,len(rr),"spread>1:",sum(r["spread_mm"]>1 for r in rr),"max",max(r["spread_mm"] for r in rr),"| members",sum(r["n"] for r in rr))
# pattern in A/B: how many members static (|D|<0.1) vs moving
pat=Counter()
for r in rows:
    if r["cls"] in("A","B"):
        st=sum(1 for m in r["members"] if np.linalg.norm(m["D"])<0.1); mv=r["n"]-st
        pat[(r["cls"],f"static{st}_moving{mv}")]+=1
print("A/B patterns",dict(pat))
# outlier analysis: is the member that disagrees with the majority also the one disagreeing with its neighbours?
for c in ("A","B"):
    k=0;ex=[]
    for r in rows:
        if r["cls"]!=c or r["spread_mm"]<1: continue
        es=[m["e_nbr_mm"] for m in r["members"]]
        ex.append((r["g"],r["spread_mm"],[round(e,1) for e in es]))
    print(c,"e_nbr per member (g,spread,[e...]) first 25:",ex[:25])
json.dump(rows,open(f"{OUT}/classification.json","w"),indent=0)
np.savez_compressed("D:/Unity Project/RailwayRenaissance/Library/HairV2/E04B/classes.npz",cls=cls)
