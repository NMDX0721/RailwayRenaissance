"""EarLab E0.4-A read-only eyelid structure diagnosis on the E0.2-B baseline (Blink key = what the runtime drives). No asset is modified."""
import sys,os,json,heapq; sys.path.insert(0,"D:/Unity Project/RailwayRenaissance/Library/HairV2")
import numpy as np,bpy
from collections import Counter,defaultdict
from mathutils import Vector
from common import setup_render,shoot
OUT="D:/Unity Project/RailwayRenaissance/Library/HairV2/E04A"
def grab(p):
    bpy.ops.wm.open_mainfile(filepath=p); ob=bpy.data.objects["Suiyue_Body"]; me=ob.data; n=len(me.vertices)
    def arr(k):
        a=np.empty(n*3,np.float32); k.data.foreach_get("co",a); return a.reshape(n,3).copy()
    return {k.name:arr(k) for k in me.shape_keys.key_blocks}
A02=grab("D:/Unity Project/RailwayRenaissance/Library/HairV2/E02B/Suiyue_E02B.blend"); A3B=grab("D:/Unity Project/RailwayRenaissance/Library/HairV2/E03B/Suiyue_E03B.blend")
bpy.ops.wm.open_mainfile(filepath="D:/Unity Project/RailwayRenaissance/Library/HairV2/E02B/Suiyue_E02B.blend")
ob=bpy.data.objects["Suiyue_Body"]; me=ob.data; n=len(me.vertices); KB=me.shape_keys.key_blocks
Mw=np.array(ob.matrix_world)[:3,:3]; T=np.array(ob.matrix_world)[:3,3]
B=A02["Basis"]; W=B@Mw.T+T; D=(A02["Blink"]-B)@Mw.T*1000; MB=np.linalg.norm(D,axis=1)   # mm
R={}
R["mesh"]=dict(verts=n,polys=len(me.polygons),slots=[m.name if m else None for m in me.materials])
cx=np.clip(np.abs(W[:,0]),0.015,0.075); cy=np.clip(W[:,1],-0.085,-0.035); cz=np.clip(W[:,2],1.545,1.64)
dbox=np.sqrt((np.abs(W[:,0])-cx)**2+(W[:,1]-cy)**2+(W[:,2]-cz)**2)*1000
ed=np.empty(len(me.edges)*2,np.int32); me.edges.foreach_get("vertices",ed); ed=ed.reshape(-1,2)
me.calc_loop_triangles(); tri=np.empty(len(me.loop_triangles)*3,np.int32); me.loop_triangles.foreach_get("vertices",tri); tri=tri.reshape(-1,3)
tpoly=np.empty(len(me.loop_triangles),np.int32); me.loop_triangles.foreach_get("polygon_index",tpoly)
pmat=np.empty(len(me.polygons),np.int32); me.polygons.foreach_get("material_index",pmat); tmat=pmat[tpoly]
# raw islands (union find on edges)
par=np.arange(n)
def find(x):
    while par[x]!=x: par[x]=par[par[x]]; x=par[x]
    return x
for a,b in ed.tolist():
    ra,rb=find(a),find(b)
    if ra!=rb: par[ra]=rb
isl=np.array([find(i) for i in range(n)]); _,isl=np.unique(isl,return_inverse=True)
vslot=np.full(n,-1); 
for k in (0,1): vslot[tri[tmat==k].ravel()]=np.where(vslot[tri[tmat==k].ravel()]==1,1,k) if k==0 else 1   # slot1 wins
# welded groups
key=np.round(W*1e5).astype(np.int64); _,gid=np.unique(key,axis=0,return_inverse=True); gid=gid.ravel(); G=gid.max()+1
for side,sg in (("L(x>0)",1),("R(x<0)",-1)):
    S={}
    sd=(W[:,0]*sg>0); reg=sd&(dbox<=14)
    # --- M1 islands touching the lid band
    isl_rows=[]
    for i in Counter(isl[reg&(MB>1)]).most_common(8):
        m=isl==i[0]; isl_rows.append(dict(island=int(i[0]),verts=int(m.sum()),moving_gt1=int((m&(MB>1)).sum()),slot1_verts=int((m&(vslot==1)).sum()),bbox_mm=[[round(float(c)*1000,0) for c in W[m].min(0)],[round(float(c)*1000,0) for c in W[m].max(0)]]))
    S["islands_with_moving_lid_verts"]=isl_rows
    # --- M2 welded-position cracks
    grp=defaultdict(list)
    for v in np.where(sd&(dbox<=40))[0]: grp[gid[v]].append(v)
    cross=[];same=[]
    for g,vs in grp.items():
        if len(vs)<2: continue
        d=D[vs]; mis=float(np.linalg.norm(d[:,None]-d[None],axis=2).max()); isls=set(isl[vs].tolist())
        (cross if len(isls)>1 else same).append((mis,g,vs[0]))
    cm=np.array([c[0] for c in cross]) if cross else np.zeros(1); sm=np.array([c[0] for c in same]) if same else np.zeros(1)
    S["welded_position_mismatch_mm"]=dict(cross_island_groups=len(cross),cross_gt0p1=int((cm>0.1).sum()),cross_gt1=int((cm>1).sum()),cross_gt3=int((cm>3).sum()),cross_max=round(float(cm.max()),2),
        same_island_groups=len(same),same_gt0p1=int((sm>0.1).sum()),same_gt1=int((sm>1).sum()),same_max=round(float(sm.max()),2))
    # --- M3 lid margin = verts shared by slot0 and slot1 faces
    s0=np.zeros(n,bool); s1=np.zeros(n,bool); s0[tri[tmat==0].ravel()]=True; s1[tri[tmat==1].ravel()]=True
    mg=np.where(s0&s1&sd&(dbox<=14))[0]
    if len(mg):
        cz0=np.median(W[mg,2]); up=mg[W[mg,2]>=cz0]; lo=mg[W[mg,2]<cz0]
        xs=np.linspace(W[mg,0].min(),W[mg,0].max(),19); rows=[]
        for a,b in zip(xs[:-1],xs[1:]):
            u=up[(W[up,0]>=a)&(W[up,0]<b)]; l=lo[(W[lo,0]>=a)&(W[lo,0]<b)]
            if len(u) and len(l):
                zu0,zl0=W[u,2].mean(),W[l,2].mean(); zu1=(W[u,2]+D[u,2]/1000).mean(); zl1=(W[l,2]+D[l,2]/1000).mean()
                yu1=(W[u,1]+D[u,1]/1000).mean(); yl1=(W[l,1]+D[l,1]/1000).mean()
                rows.append(dict(x_mm=round(float((a+b)/2)*1000,1),gap_rest_mm=round(float(zu0-zl0)*1000,2),gap_100_mm=round(float(zu1-zl1)*1000,2),y_offset_100_mm=round(float(yu1-yl1)*1000,2),upper_move_mm=round(float(np.linalg.norm(D[u],axis=1).mean()),2),lower_move_mm=round(float(np.linalg.norm(D[l],axis=1).mean()),2)))
        g100=np.array([r["gap_100_mm"] for r in rows]); S["margin"]=dict(upper_verts=len(up),lower_verts=len(lo),bins=rows,gap100_min=round(float(g100.min()),2),gap100_max=round(float(g100.max()),2),bins_overlap_or_crossing=int((g100<0).sum()),
           bins_gap_gt1mm=int((g100>1).sum()))
    # --- M4 abruptness: hops/distance from moving verts to static ones through skin graph (same side, welded)
    ga,gb=gid[ed[:,0]],gid[ed[:,1]]; kp=ga!=gb; ga,gb=ga[kp],gb[kp]
    gpos=np.zeros((G,3)); gpos[gid]=W; Lg=np.linalg.norm(gpos[ga]-gpos[gb],axis=1)*1000
    sideg=np.zeros(G,bool); sideg[gid[sd]]=True
    adj=[[] for _ in range(G)]
    for a,b,l in zip(ga.tolist(),gb.tolist(),Lg.tolist()):
        if sideg[a] and sideg[b]: adj[a].append((b,l)); adj[b].append((a,l))
    gm=np.zeros(G); np.maximum.at(gm,gid,MB)
    static=np.where(sideg&(gm<0.3)&np.isin(np.arange(G),gid[dbox<=60]))[0]
    dist=np.full(G,np.inf); hop=np.full(G,10**6); h=[(0.0,0,int(g)) for g in static]
    for _,_,g in h: dist[g]=0; hop[g]=0
    heapq.heapify(h)
    while h:
        d_,hp,g=heapq.heappop(h)
        if d_>dist[g]: continue
        for o,l in adj[g]:
            if d_+l<dist[o]: dist[o]=d_+l; hop[o]=hp+1; heapq.heappush(h,(d_+l,hp+1,o))
    big=np.where(sideg&(gm>8)&np.isfinite(dist))[0]
    S["abruptness_vertices_moving_gt8mm"]=dict(count=int(len(big)),hops_to_static_p10_p50_p90=[int(np.percentile(hop[big],q)) for q in (10,50,90)],dist_mm_p10_p50_p90=[round(float(np.percentile(dist[big],q)),1) for q in (10,50,90)],
        within_1hop=int((hop[big]<=1).sum()),within_2hop=int((hop[big]<=2).sum()),max_motion_mm=round(float(gm[big].max()),1))
    # --- M5 edge stretch at 100% by rest length
    L0=np.linalg.norm(W[ed[:,0]]-W[ed[:,1]],axis=1)*1000; L1=np.linalg.norm((W[ed[:,0]]*1000+D[ed[:,0]])-(W[ed[:,1]]*1000+D[ed[:,1]]),axis=1)
    inband=sd[ed[:,0]]&sd[ed[:,1]]&((dbox[ed[:,0]]<=14)|(dbox[ed[:,1]]<=14))&((MB[ed[:,0]]>1)|(MB[ed[:,1]]>1))&(L0>0.05)
    st=inband&(L1/np.maximum(L0,1e-9)>3)
    S["edge_stretch_gt3x_at_100"]=dict(band_edges=int(inband.sum()),stretched=int(st.sum()),rest_len_lt0p5mm=int((st&(L0<0.5)).sum()),rest_len_0p5_2mm=int((st&(L0>=0.5)&(L0<2)).sum()),rest_len_gt2mm=int((st&(L0>=2)).sum()),
        median_rest_len_band_mm=round(float(np.median(L0[inband])),2),median_rest_len_stretched_mm=round(float(np.median(L0[st])),2) if st.any() else None,
        stretched_len_after_p50_p90_mm=[round(float(np.percentile(L1[st],q)),1) for q in (50,90)] if st.any() else None)
    # --- M6 reversed (front-facing at rest, back-facing at 100%) skin faces in the band
    P0=W*1000; P1=P0+D
    def nrm(P): return np.cross(P[tri[:,1]]-P[tri[:,0]],P[tri[:,2]]-P[tri[:,0]])
    n0=nrm(P0); n1=nrm(P1); inb=sd[tri].any(1)&((dbox[tri]<=14).any(1))&(tmat==0)
    rev=inb&(n0[:,1]<0)&(n1[:,1]>0)
    areaxz=np.abs((P1[tri[:,1],0]-P1[tri[:,0],0])*(P1[tri[:,2],2]-P1[tri[:,0],2])-(P1[tri[:,2],0]-P1[tri[:,0],0])*(P1[tri[:,1],2]-P1[tri[:,0],2]))/2
    S["front_to_back_reversed_faces_skin_slot"]=dict(faces=int(rev.sum()),projected_area_mm2=round(float(areaxz[rev].sum()),1),band_faces=int(inb.sum()))
    R[side]=S
# ---- compare E0.3-B on the same key: only temple area differs
dd=np.abs(A3B["Blink"]-A02["Blink"]).max(axis=1)*1000; ch=np.where(dd>0)[0]
R["E03B_vs_E02B"]=dict(changed_verts_Blink=int(len(ch)),x_range_mm=[round(float(W[ch,0].min()*1000),1),round(float(W[ch,0].max()*1000),1)],
  right_changed_Blink_R=int((np.abs(A3B["Blink_R"]-A02["Blink_R"]).max(axis=1)>0).sum()),
  right_Blink_R_x_range_mm=[round(float(W[np.abs(A3B["Blink_R"]-A02["Blink_R"]).max(axis=1)>0,0].min()*1000),1),round(float(W[np.abs(A3B["Blink_R"]-A02["Blink_R"]).max(axis=1)>0,0].max()*1000),1)],
  right_Blink_R_changed_with_x_ge_0=int(((np.abs(A3B["Blink_R"]-A02["Blink_R"]).max(axis=1)>0)&(W[:,0]>=0)).sum()),
  left_Blink_L_changed=int((np.abs(A3B["Blink_L"]-A02["Blink_L"]).max(axis=1)>0).sum()),left_Blink_L_x_range_mm=[round(float(W[np.abs(A3B["Blink_L"]-A02["Blink_L"]).max(axis=1)>0,0].min()*1000),1),round(float(W[np.abs(A3B["Blink_L"]-A02["Blink_L"]).max(axis=1)>0,0].max()*1000),1)],
  max_dist_from_eye_box_of_changed_mm=round(float(dbox[ch].max()),1),min_dist=round(float(dbox[ch].min()),1))
# ---- fixed-condition lip render test: same camera/material/keys, order A,B,A,B
for o in bpy.data.objects:
    if o.type=="MESH" and o is not ob: o.hide_render=True
for o in list(bpy.data.objects):
    if o.type=="CAMERA": bpy.data.objects.remove(o)
cam=setup_render(500,500)
def put(A):
    for k in ("Blink","Blink_L","Blink_R"): KB[k].data.foreach_set("co",A[k].ravel())
    me.update()
for k in KB:
    if k.name!="Basis": k.value=0
KB["Blink"].value=1.0
paths=[]
for i,(tag,A) in enumerate((("E02B",A02),("E03B",A3B),("E02B",A02),("E03B",A3B))):
    put(A); p=f"{OUT}/lip_{i}_{tag}.png"; shoot(cam,Vector((0,-0.07,1.47)),0.09,45,0,p); paths.append(p)
json.dump(R,open(f"{OUT}/e04a_geometry.json","w"),indent=1,default=float)
print("Q",json.dumps(R,default=float)[:12000])
