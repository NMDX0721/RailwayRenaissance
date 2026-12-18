import json,numpy as np,bpy
from collections import defaultdict,Counter
bpy.ops.wm.open_mainfile(filepath="D:/Unity Project/RailwayRenaissance/Library/HairV2/E02B/Suiyue_E02B.blend")
ob=bpy.data.objects["Suiyue_Body"]; me=ob.data; n=len(me.vertices); KB=me.shape_keys.key_blocks
Mw=np.array(ob.matrix_world)[:3,:3]; T=np.array(ob.matrix_world)[:3,3]
def arr(k):
    a=np.empty(n*3,np.float32); k.data.foreach_get("co",a); return a.reshape(n,3).copy()
B=arr(KB["Basis"]); W=B@Mw.T+T; D=(arr(KB["Blink"])-B)@Mw.T*1000; MB=np.linalg.norm(D,axis=1)
cx=np.clip(np.abs(W[:,0]),0.015,0.075); cy=np.clip(W[:,1],-0.085,-0.035); cz=np.clip(W[:,2],1.545,1.64)
dbox=np.sqrt((np.abs(W[:,0])-cx)**2+(W[:,1]-cy)**2+(W[:,2]-cz)**2)*1000
me.calc_loop_triangles(); tri=np.empty(len(me.loop_triangles)*3,np.int32); me.loop_triangles.foreach_get("vertices",tri); tri=tri.reshape(-1,3)
tp=np.empty(len(me.loop_triangles),np.int32); me.loop_triangles.foreach_get("polygon_index",tp); pm=np.empty(len(me.polygons),np.int32); me.polygons.foreach_get("material_index",pm); tm=pm[tp]
key=np.round(W*1e5).astype(np.int64); _,gid=np.unique(key,axis=0,return_inverse=True); gid=gid.ravel()
ed=np.empty(len(me.edges)*2,np.int32); me.edges.foreach_get("vertices",ed); ed=ed.reshape(-1,2)
par=np.arange(n)
def f(x):
    while par[x]!=x: par[x]=par[par[x]]; x=par[x]
    return x
for a,b in ed.tolist():
    ra,rb=f(a),f(b)
    if ra!=rb: par[ra]=rb
isl=np.array([f(i) for i in range(n)])
out={}
# boundary edges (welded) of slot-0 triangles near eye = lid openings
cnt=Counter()
for t in tri[tm==0]:
    g=gid[t]
    for a,b in ((0,1),(1,2),(2,0)):
        if g[a]!=g[b]: cnt[(min(g[a],g[b]),max(g[a],g[b]))]+=1
gp={}
for v in range(n): gp[gid[v]]=v
bnd=[e for e,c in cnt.items() if c==1]
bv=set(); [bv.update(e) for e in bnd]
rows={}
for side,sg in (("L",1),("R",-1)):
    # eye-opening boundary: boundary welded verts with dbox<=3 and in the box core (opening), ring around the eye
    vs=np.array([gp[g] for g in bv]); vs=vs[(W[vs,0]*sg>0)&(dbox[vs]<=2.5)]
    cz0=np.median(W[vs,2]); up=vs[W[vs,2]>=cz0]; lo=vs[W[vs,2]<cz0]
    xs=np.linspace(W[vs,0].min(),W[vs,0].max(),17); bins=[]
    for a,b in zip(xs[:-1],xs[1:]):
        u=up[(W[up,0]>=a)&(W[up,0]<b)]; l=lo[(W[lo,0]>=a)&(W[lo,0]<b)]
        if len(u) and len(l):
            zu1=(W[u,2]*1000+D[u,2]).mean(); zl1=(W[l,2]*1000+D[l,2]).mean(); zu0=W[u,2].mean()*1000; zl0=W[l,2].mean()*1000
            bins.append(dict(x=round(float((a+b)/2)*1000,1),rest=round(float(zu0-zl0),1),at100=round(float(zu1-zl1),1),up_dz=round(float(D[u,2].mean()),1),lo_dz=round(float(D[l,2].mean()),1)))
    out[side+"_margin"]=dict(boundary_verts=len(vs),upper=len(up),lower=len(lo),bins=bins,min_gap=min(b["at100"] for b in bins),max_gap=max(b["at100"] for b in bins),crossing_bins=sum(1 for b in bins if b["at100"]<0))
    # mismatch groups location (same position, different deltas)
    grp=defaultdict(list)
    for v in np.where((W[:,0]*sg>0)&(dbox<=40))[0]: grp[gid[v]].append(v)
    bad=[]
    for g,vs_ in grp.items():
        if len(vs_)<2: continue
        d=D[vs_]; mis=float(np.linalg.norm(d[:,None]-d[None],axis=2).max())
        if mis>1: bad.append((mis,vs_))
    zs=np.array([W[v[0],2] for _,v in bad]); xs_=np.array([W[v[0],0] for _,v in bad]); sameisl=sum(1 for _,v in bad if len(set(isl[v].tolist()))==1)
    out[side+"_cracks"]=dict(groups_gt1mm=len(bad),same_island=sameisl,cross_island=len(bad)-sameisl,z_mm_range=[round(float(zs.min()*1000),0),round(float(zs.max()*1000),0)],x_mm_range=[round(float(xs_.min()*1000),0),round(float(xs_.max()*1000),0)],
       dbox_p50_max=[round(float(np.median([dbox[v[0]] for _,v in bad])),1),round(float(max(dbox[v[0]] for _,v in bad)),1)],mis_p50_max=[round(float(np.median([m for m,_ in bad])),1),round(float(max(m for m,_ in bad)),1)],
       within_3mm_of_opening=int(sum(1 for _,v in bad if dbox[v[0]]<=3)),is_boundary_vertex=int(sum(1 for _,v in bad if gid[v[0]] in bv)))
print("R",json.dumps(out)); json.dump(out,open("E04A/e04a_margin_cracks.json","w"),indent=1)
