"""EarLab E0.3 (one side only, x>0 = Blink_L): attenuate abnormal temple-tail displacement. Experiment copy only; official FBX read-only.
Seeds Z = tail verts (side, |x|>0.06, >12mm from eye box, moving >0.3mm). Protected K = verts within DK mm of eye box (lid, lashes, corners).
w=0 on Z, ramps to 1 along the real mesh graph (welded positions), forced 1 on K. Blink_L := B + w*dL ; Blink := Blink - (1-w)*dL (so Blink = L+R is kept).
env: BLEND, FBXP, OUTD, DK(6), LD(12)"""
import sys,os,json,hashlib,heapq,math; sys.path.insert(0,"D:/Unity Project/RailwayRenaissance/Library/HairV2")
import numpy as np,bpy
from mathutils import Vector
from common import setup_render,shoot
BLEND=os.environ["BLEND"]; FBXP=os.environ["FBXP"]; OUTD=os.environ["OUTD"]; os.makedirs(OUTD,exist_ok=True)
DK=float(os.environ.get("DK",6)); LD=float(os.environ.get("LD",12)); SIDE=1; SM=int(os.environ.get("SM",8)); RENDER=int(os.environ.get("RENDER",1))
sha=hashlib.sha256(open(FBXP,"rb").read()).hexdigest(); assert sha=="a2a0fcefb6a5e9051ee27291081dcb82bbbd0a7148cfccfce3be7ac0293554b1","FBX changed: re-derive baseline, do not reuse indices"
bpy.ops.wm.open_mainfile(filepath=BLEND)
ob=bpy.data.objects["Suiyue_Body"]; me=ob.data; n=len(me.vertices); KB=me.shape_keys.key_blocks; assert n==232351
Mw=np.array(ob.matrix_world)[:3,:3]; T=np.array(ob.matrix_world)[:3,3]
def arr(k):
    a=np.empty(n*3,np.float32); k.data.foreach_get("co",a); return a.reshape(n,3).copy()
keys=[k.name for k in KB]; base={k:arr(KB[k]) for k in keys}; B=base["Basis"]; W=B@Mw.T+T
DL=base["Blink_L"]-B; DR=base["Blink_R"]-B; DLw=DL@Mw.T; DRw=DR@Mw.T; ML=np.linalg.norm(DLw,axis=1)*1000
cx=np.clip(np.abs(W[:,0]),0.015,0.075); cy=np.clip(W[:,1],-0.085,-0.035); cz=np.clip(W[:,2],1.545,1.64)
dbox=np.sqrt((np.abs(W[:,0])-cx)**2+(W[:,1]-cy)**2+(W[:,2]-cz)**2)*1000
side=(W[:,0]*SIDE>0)
key=np.round(W*1e5).astype(np.int64); _,gid=np.unique(key,axis=0,return_inverse=True); gid=gid.ravel(); G=gid.max()+1
ed=np.empty(len(me.edges)*2,np.int32); me.edges.foreach_get("vertices",ed); ed=ed.reshape(-1,2)
ga,gb=gid[ed[:,0]],gid[ed[:,1]]; keep=ga!=gb; ga,gb=ga[keep],gb[keep]
gpos=np.zeros((G,3)); gpos[gid]=W; Lg=np.linalg.norm(gpos[ga]-gpos[gb],axis=1)*1000
sideg=np.zeros(G,bool); sideg[gid[side]]=True
adj=[[] for _ in range(G)]
for a,b,l in zip(ga.tolist(),gb.tolist(),Lg.tolist()):
    if sideg[a] and sideg[b]: adj[a].append((b,l)); adj[b].append((a,l))
def dijk(seed_g,lim):
    d=np.full(G,np.inf); h=[]
    for g in seed_g: d[g]=0; h.append((0.0,int(g)))
    heapq.heapify(h)
    while h:
        x,g=heapq.heappop(h)
        if x>d[g] or x>lim: continue
        for o,l in adj[g]:
            if x+l<d[o]: d[o]=x+l; heapq.heappush(h,(x+l,o))
    return d
Kg=np.zeros(G,bool); Kg[gid[side&(dbox<=DK)]]=True
Zv=side&(dbox>12)&(np.abs(W[:,0])>0.06)&(ML>0.3); Zg=np.zeros(G,bool); Zg[gid[Zv]]=True
dK=dijk(np.where(Kg)[0],80); dZ=dijk(np.where(Zg)[0],80)
ss=lambda x: np.where(x>=1,1.0,np.where(x<=0,0.0,x*x*(3-2*x)))
with np.errstate(all="ignore"):
    w1=ss(np.where(np.isfinite(dK),dZ/(dZ+dK+1e-9),1.0)); w2=ss(dZ/LD)
wg=np.where(np.isfinite(dZ),np.maximum(w1,w2),1.0); wg[Zg]=0.0; wg[Kg]=1.0; wg=np.where(sideg,wg,1.0)
free=sideg&~Kg&~Zg&(wg<1)
for it in range(SM):
    nw=wg.copy()
    for g in np.where(free)[0]:
        nb=[wg[o] for o,_ in adj[g]]
        if nb: nw[g]=0.5*wg[g]+0.5*float(np.mean(nb))
    wg=np.clip(nw,0,1)
wv=wg[gid]; wv[~side]=1.0; wv[gid_K:=Kg[gid]]=1.0
mod=wv<1-1e-6
print("P DK",DK,"LD",LD,"seed verts",int(Zv.sum()),"modified verts",int(mod.sum()),"w==0",int((wv<1e-6).sum()),"max ML modified",round(float(ML[mod].max()),2),
      "max dZ of modified",round(float(dZ[gid][mod].max()),1),"modified within DK of box (must be 0):",int((mod&(dbox<=DK)).sum()))
# ---- apply
nL=base["Blink_L"].copy(); nB=base["Blink"].copy()
nL[mod]=B[mod]+wv[mod,None]*DL[mod]; nB[mod]=base["Blink"][mod]-(1-wv[mod,None])*DL[mod]
new=dict(base); new["Blink_L"]=nL; new["Blink"]=nB
# ---- geometry stats
me.calc_loop_triangles(); nt=len(me.loop_triangles)
tri=np.empty(nt*3,np.int32); me.loop_triangles.foreach_get("vertices",tri); tri=tri.reshape(-1,3)
# adjacency ring for the region: modified verts + 1 ring (graph, same side)
reg=mod.copy()
mg=np.zeros(G,bool); mg[gid[mod]]=True; mg|=(np.isfinite(dZ)&(dZ<=18)&~Kg); rg=mg.copy()
for g in np.where(mg)[0]:
    for o,_ in adj[g]: rg[o]=True
reg=rg[gid]
ft=reg[tri].any(1); tri_r=tri[ft]; print("P region faces",len(tri_r))
Dnew_w=lambda t: (nL-B)@Mw.T
def stats(dLw,dRw,t,label):
    P0=W; P1=W+t*(dLw+dRw)
    def geom(P,tr):
        a=P[tr[:,1]]-P[tr[:,0]]; b=P[tr[:,2]]-P[tr[:,0]]; c=P[tr[:,2]]-P[tr[:,1]]
        nrm=np.cross(a,b); A=np.linalg.norm(nrm,axis=1)/2
        e2=np.maximum.reduce([(a*a).sum(1),(b*b).sum(1),(c*c).sum(1)])
        return nrm,A,e2/(2*A+1e-18)
    n0,A0,as0=geom(P0,tri_r); n1,A1,as1=geom(P1,tri_r)
    ok=A0>1e-10
    ratio=A1/np.maximum(A0,1e-18)
    # local flip: face normal vs mean normal of the OTHER faces around its vertices (area-weighted), compared t=0 vs t
    def local_dot(nrm,P):
        vn=np.zeros((n,3)); 
        for k in range(3): np.add.at(vn,tri_r[:,k],nrm)
        s=np.zeros(len(tri_r))
        for k in range(3):
            o=vn[tri_r[:,k]]-nrm; on=np.linalg.norm(o,axis=1)+1e-18; s+= (o/on[:,None]*nrm).sum(1)/(np.linalg.norm(nrm,axis=1)+1e-18)
        return s/3
    d0=local_dot(n0,P0); d1=local_dot(n1,P1)
    flip=(d0>0)&(d1<0)&ok
    plain_flip=((n0*n1).sum(1)<0)&ok
    # edge gradient
    E=np.vstack([tri_r[:,[0,1]],tri_r[:,[1,2]],tri_r[:,[2,0]]]); E=np.unique(np.sort(E,1),axis=0)
    L0=np.linalg.norm(P0[E[:,0]]-P0[E[:,1]],axis=1)*1000+1e-6; g=np.linalg.norm(t*(dLw+dRw)[E[:,0]]-t*(dLw+dRw)[E[:,1]],axis=1)*1000/L0
    g=np.where(L0>0.05,g,0)  # ignore degenerate (<0.05 mm) welded duplicates
    return dict(label=label,w=t,faces=len(tri_r),area_ratio_gt3=int(((ratio>3)&ok).sum()),area_ratio_gt10=int(((ratio>10)&ok).sum()),area_ratio_max=round(float(ratio[ok].max()),2),
      aspect_gt30=int(((as1>30)&ok).sum()),aspect_gt30_new_vs_rest=int(((as1>30)&(as0<=30)&ok).sum()),aspect_max=round(float(as1[ok].max()),1),
      local_flipped=int(flip.sum()),normal_rot_gt90=int(plain_flip.sum()),edge_g_gt1=int((g>1).sum()),edge_g_gt2p5=int((g>2.5).sum()),edge_g_max=round(float(g.max()),2),edges=len(E))
DLn=(nL-B)@Mw.T
rep=dict(params=dict(DK=DK,LD=LD,smooth_iters=SM,seed_verts=int(Zv.sum()),modified_verts=int(mod.sum()),zero_verts=int((wv<1e-6).sum()),region_faces=int(len(tri_r)),side="x>0 (Blink_L)"),fbx_sha256=sha)
rep["stats_before"]=[stats(DLw,DRw,t,"before") for t in (0,.25,.5,.75,1)]
rep["stats_after"]=[stats(DLn,DRw,t,"after") for t in (0,.25,.5,.75,1)]
for a,b in zip(rep["stats_before"],rep["stats_after"]): print("P w",a["w"],"before",{k:a[k] for k in("area_ratio_gt3","area_ratio_gt10","aspect_gt30","local_flipped","normal_rot_gt90","edge_g_gt2p5","edge_g_max","aspect_max")}); print("P     after ",{k:b[k] for k in("area_ratio_gt3","area_ratio_gt10","aspect_gt30","aspect_gt30_new_vs_rest","local_flipped","normal_rot_gt90","edge_g_gt2p5","edge_g_max","aspect_max")})
# tail-only stats: faces touching seed verts
Zf=Zv[tri].any(1)
def tailstat(dLw_,t):
    P0=W;P1=W+t*(dLw_+DRw); tr=tri[Zf]
    a=P1[tr[:,1]]-P1[tr[:,0]];b=P1[tr[:,2]]-P1[tr[:,0]];c=P1[tr[:,2]]-P1[tr[:,1]]; A1=np.linalg.norm(np.cross(a,b),axis=1)/2
    a0=P0[tr[:,1]]-P0[tr[:,0]];b0=P0[tr[:,2]]-P0[tr[:,0]];A0=np.linalg.norm(np.cross(a0,b0),axis=1)/2
    e2=np.maximum.reduce([(a*a).sum(1),(b*b).sum(1),(c*c).sum(1)]); ok=A0>1e-10
    return dict(faces=len(tr),ratio_gt3=int(((A1/np.maximum(A0,1e-18)>3)&ok).sum()),ratio_max=round(float((A1/np.maximum(A0,1e-18))[ok].max()),1),aspect_gt30=int(((e2/(2*A1+1e-18)>30)&ok).sum()),aspect_max=round(float((e2/(2*A1+1e-18))[ok].max()),1),max_move_mm=round(float(np.linalg.norm(t*(dLw_),axis=1)[Zv].max()*1000),2))
rep["tail_faces_before_w100"]=tailstat(DLw,1); rep["tail_faces_after_w100"]=tailstat(DLn,1); print("P tail",rep["tail_faces_before_w100"],rep["tail_faces_after_w100"])

if os.environ.get("DIAG"):
    dzv=np.where(np.isfinite(dZ[gid]),dZ[gid],99)
    def diag(dLw_,label):
        P0=W;P1=W+(dLw_+DRw); tr=tri_r
        a=P1[tr[:,1]]-P1[tr[:,0]];b=P1[tr[:,2]]-P1[tr[:,0]];c=P1[tr[:,2]]-P1[tr[:,1]];A1=np.linalg.norm(np.cross(a,b),axis=1)/2
        a0=P0[tr[:,1]]-P0[tr[:,0]];b0=P0[tr[:,2]]-P0[tr[:,0]];c0=P0[tr[:,2]]-P0[tr[:,1]];A0=np.linalg.norm(np.cross(a0,b0),axis=1)/2
        e1=np.maximum.reduce([(a*a).sum(1),(b*b).sum(1),(c*c).sum(1)])/(2*A1+1e-18); e0=np.maximum.reduce([(a0*a0).sum(1),(b0*b0).sum(1),(c0*c0).sum(1)])/(2*A0+1e-18)
        zmin=dzv[tr].min(1); ok=A0>1e-10; nb=np.cross(a,b); nb0=np.cross(a0,b0); fl=((nb*nb0).sum(1)<0)&ok
        for lo,hi in ((0,3),(3,6),(6,12),(12,18),(18,99.5)):
            m=(zmin>=lo)&(zmin<hi)&ok
            print("D",label,"dZ",lo,hi,"faces",int(m.sum()),"new_thin(>30 & rest<=30)",int((m&(e1>30)&(e0<=30)).sum()),"area>3",int((m&(A1/np.maximum(A0,1e-18)>3)).sum()),"normal>90",int((m&fl).sum()),"maxasp",round(float(e1[m].max()),0) if m.any() else 0)
    diag(DLw,"before"); diag(DLn,"after")
# ---- write keys (only modified verts differ)
for k in ("Blink_L","Blink"): KB[k].data.foreach_set("co",new[k].ravel())
me.update()
cur={k:arr(KB[k]) for k in keys}
chg={k:np.abs(cur[k]-base[k]).max(axis=1)>0 for k in keys}
lip=np.where((np.linalg.norm(base["Mouth_A"]-B,axis=1)*1000>1.0)&(W[:,2]<1.52)&(W[:,2]>1.44))[0]
res=np.linalg.norm((cur["Blink"]-B)-(cur["Blink_L"]-B)-(cur["Blink_R"]-B),axis=1)*1000
res0=np.linalg.norm((base["Blink"]-B)-(base["Blink_L"]-B)-(base["Blink_R"]-B),axis=1)*1000
lidcore=side&(dbox<=DK)
rep["integrity"]=dict(changed_keys=[k for k in keys if chg[k].any()],basis_identical=bool(np.array_equal(cur["Basis"],B)),
 mesh_vertices_identical=bool(np.array_equal(np.array([tuple(v.co) for v in me.vertices],np.float32),B)),
 changed_verts_L=int(chg["Blink_L"].sum()),changed_verts_Blink=int(chg["Blink"].sum()),changed_subset_of_mod=bool((chg["Blink_L"]<=mod).all() and (chg["Blink"]<=mod).all()),
 changed_on_other_side=int((chg["Blink_L"]&~side).sum()),changed_in_protected_core=int((chg["Blink_L"]&lidcore).sum()),
 core_verts_checked=int(lidcore.sum()),core_max_disp_change_mm=0.0 if not (chg["Blink_L"]&lidcore).any() else float(np.abs(cur["Blink_L"]-base["Blink_L"])[lidcore].max()*1000),
 other_keys_bitwise_unchanged=all(not chg[k].any() for k in keys if k not in("Blink","Blink_L")),
 blink_vs_LR_resid_before_max_mm=round(float(res0.max()),5),blink_vs_LR_resid_after_max_mm=round(float(res.max()),5),
 lip_band_blink_L_max_mm=round(float(np.linalg.norm(cur["Blink_L"][lip]-B[lip],axis=1).max()*1000),5),lip_band_blink_max_mm=round(float(np.linalg.norm(cur["Blink"][lip]-B[lip],axis=1).max()*1000),5),
 n_polys=len(me.polygons),n_loops=len(me.loops),n_edges=len(me.edges),vertex_groups=len(ob.vertex_groups),uv_layers=len(me.uv_layers))
mx=np.linalg.norm(cur["Blink_L"]-base["Blink_L"],axis=1)*1000
rep["integrity"]["max_change_mm_L"]=round(float(mx.max()),3)
# lid motion preserved: verts with ML>3 and within protected core or not modified
rep["lid_motion"]=dict(core_verts_moving_gt1mm=int((lidcore&(ML>1)).sum()),core_changed=int((chg["Blink_L"]&lidcore&(ML>1)).sum()),
  moving_gt3_total=int((ML>3).sum()),moving_gt3_changed=int((chg["Blink_L"]&(ML>3)).sum()),moving_gt3_changed_max_dbox=round(float(dbox[chg["Blink_L"]&(ML>3)].max()),1) if (chg["Blink_L"]&(ML>3)).any() else None,
  mean_w_of_modified=round(float(wv[mod].mean()),3),dist_of_modified_from_box_mm=[round(float(dbox[mod].min()),1),round(float(dbox[mod].max()),1)])
print("P integrity",json.dumps(rep["integrity"])); print("P lid",rep["lid_motion"])
np.savez_compressed(f"{OUTD}/temple_L_patch.npz",indices=np.where(mod)[0].astype(np.int32),w=wv[mod].astype(np.float32),base_fbx_sha256=sha,verts=n)
json.dump(rep,open(f"{OUTD}/e03_report.json","w"),indent=1,default=float)
if not RENDER: sys.exit()
# ---- renders
for o in bpy.data.objects:
    if o.type=="MESH" and o is not ob: o.hide_render=True
for o in list(bpy.data.objects):
    if o.type=="CAMERA": bpy.data.objects.remove(o)
cam=setup_render(640,640)
def setkeys(t): 
    for k in KB:
        if k.name!="Basis": k.value=0
    KB["Blink_L"].value=t; KB["Blink_R"].value=t
VIEWS={"L50":(50,Vector((0.058,-0.045,1.545)),0.09),"Lfront":(0,Vector((0.05,-0.05,1.545)),0.11)}
def render(tag):
    for t in (0,.25,.5,.75,1):
        setkeys(t)
        for vn,(y,Tc,sz) in VIEWS.items(): shoot(cam,Tc,sz,y,0,f"{OUTD}/{tag}_{vn}_{int(t*100)}.png")
for k in ("Blink_L","Blink"): KB[k].data.foreach_set("co",base[k].ravel())
me.update(); render("before")
for k in ("Blink_L","Blink"): KB[k].data.foreach_set("co",new[k].ravel())
me.update(); render("after"); setkeys(0)
# visualisation: attenuation (1-w) and per-vertex max edge gradient at 100%
sc=bpy.context.scene; sc.display.shading.color_type="VERTEX"
def vgrad(dL_,dR_):
    E=ed; L0=np.linalg.norm(W[E[:,0]]-W[E[:,1]],axis=1)*1000+1e-6; d=dL_+dR_
    g=np.linalg.norm(d[E[:,0]]-d[E[:,1]],axis=1)*1000/L0; g=np.where(L0>0.05,g,0)
    vg=np.zeros(n); np.maximum.at(vg,E[:,0],g); np.maximum.at(vg,E[:,1],g); return vg
def cmap(x):   # 0 blue -> 0.5 green/yellow -> 1 red
    x=np.clip(x,0,1); r=np.clip(2*x,0,1); b=np.clip(1-2*x,0,1); g=1-np.abs(2*x-1)*0.8
    return np.stack([r,g*0.85,b],1)
def addcol(name,vals):
    ca=me.color_attributes.new(name,'FLOAT_COLOR','POINT'); rgb=cmap(vals); col=np.concatenate([rgb,np.ones((n,1))],1).astype(np.float32); ca.data.foreach_set("color",col.ravel()); return ca
gB=vgrad(DLw,DRw); gA=vgrad(DLn,DRw)
for nm,vals in (("att",1-wv),("gradB",np.minimum(gB/3,1)),("gradA",np.minimum(gA/3,1))):
    ca=addcol(nm,vals); me.color_attributes.active_color=ca; me.color_attributes.render_color_index=list(me.color_attributes.keys()).index(nm)
    setkeys(1.0 if nm!="att" else 0.0)
    if nm=="gradB":
        for k in ("Blink_L","Blink"): KB[k].data.foreach_set("co",base[k].ravel())
        me.update()
    if nm=="gradA":
        for k in ("Blink_L","Blink"): KB[k].data.foreach_set("co",new[k].ravel())
        me.update()
    for vn,(y,Tc,sz) in VIEWS.items(): shoot(cam,Tc,sz,y,0,f"{OUTD}/vis_{nm}_{vn}.png")
setkeys(0)
rep["vis"]=dict(grad_max_before=round(float(gB[mod|reg].max()),2),grad_max_after=round(float(gA[mod|reg].max()),2),verts_grad_gt2p5_before=int(((gB>2.5)&reg).sum()),verts_grad_gt2p5_after=int(((gA>2.5)&reg).sum()))
json.dump(rep,open(f"{OUTD}/e03_report.json","w"),indent=1,default=float)
bpy.ops.wm.save_as_mainfile(filepath=f"{OUTD}/Suiyue_E03.blend")
print("P vis",rep["vis"])
