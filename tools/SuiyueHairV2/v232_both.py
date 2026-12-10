"""EarLab E0.3-B: (1) left residual audit, (2) right side attenuation (Blink_R + Blink), (3) two-sided acceptance. Experiment copies only.
env: B02 (E02B blend, 'before'), B03 (E03 blend, left done), FBXP, OUTD, DK(6), LD(10), SM(8)"""
import sys,os,json,hashlib,heapq; sys.path.insert(0,"D:/Unity Project/RailwayRenaissance/Library/HairV2")
import numpy as np,bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from common import setup_render,shoot
B02=os.environ["B02"]; B03=os.environ["B03"]; FBXP=os.environ["FBXP"]; OUTD=os.environ["OUTD"]; os.makedirs(OUTD,exist_ok=True)
DK=float(os.environ.get("DK",6)); LD=float(os.environ.get("LD",10)); SM=int(os.environ.get("SM",8))
sha=hashlib.sha256(open(FBXP,"rb").read()).hexdigest(); assert sha=="a2a0fcefb6a5e9051ee27291081dcb82bbbd0a7148cfccfce3be7ac0293554b1"
def grab(path):
    bpy.ops.wm.open_mainfile(filepath=path); ob=bpy.data.objects["Suiyue_Body"]; me=ob.data; n=len(me.vertices); KB=me.shape_keys.key_blocks
    def arr(k):
        a=np.empty(n*3,np.float32); k.data.foreach_get("co",a); return a.reshape(n,3).copy()
    return {k.name:arr(k) for k in KB}
A02=grab(B02); A03=grab(B03)           # 'before' (E0.2-B) and 'left done' (E0.3)
bpy.ops.wm.open_mainfile(filepath=B03)
ob=bpy.data.objects["Suiyue_Body"]; me=ob.data; n=len(me.vertices); KB=me.shape_keys.key_blocks; keys=[k.name for k in KB]; assert n==232351
Mw=np.array(ob.matrix_world)[:3,:3]; T=np.array(ob.matrix_world)[:3,3]
B=A03["Basis"]; assert np.array_equal(B,A02["Basis"]); W=B@Mw.T+T
for k in keys:
    if k not in ("Blink","Blink_L"): assert np.array_equal(A03[k],A02[k]),k
dw=lambda A,k:(A[k]-B)@Mw.T
cx=np.clip(np.abs(W[:,0]),0.015,0.075); cy=np.clip(W[:,1],-0.085,-0.035); cz=np.clip(W[:,2],1.545,1.64)
dbox=np.sqrt((np.abs(W[:,0])-cx)**2+(W[:,1]-cy)**2+(W[:,2]-cz)**2)*1000
key=np.round(W*1e5).astype(np.int64); _,gid=np.unique(key,axis=0,return_inverse=True); gid=gid.ravel(); G=gid.max()+1
ed=np.empty(len(me.edges)*2,np.int32); me.edges.foreach_get("vertices",ed); ed=ed.reshape(-1,2)
ga,gb=gid[ed[:,0]],gid[ed[:,1]]; kp=ga!=gb; ga,gb=ga[kp],gb[kp]
gpos=np.zeros((G,3)); gpos[gid]=W; Lg=np.linalg.norm(gpos[ga]-gpos[gb],axis=1)*1000
me.calc_loop_triangles(); tri=np.empty(len(me.loop_triangles)*3,np.int32); me.loop_triangles.foreach_get("vertices",tri); tri=tri.reshape(-1,3)
ss=lambda x: np.where(x>=1,1.0,np.where(x<=0,0.0,x*x*(3-2*x)))
def build(SIDE,D0w,LD=LD):    # D0w = world delta of the side's key before any attenuation
    ML=np.linalg.norm(D0w,axis=1)*1000; side=(W[:,0]*SIDE>0); sideg=np.zeros(G,bool); sideg[gid[side]]=True
    adj=[[] for _ in range(G)]
    for a,b,l in zip(ga.tolist(),gb.tolist(),Lg.tolist()):
        if sideg[a] and sideg[b]: adj[a].append((b,l)); adj[b].append((a,l))
    def dijk(seed,lim):
        d=np.full(G,np.inf); h=[(0.0,int(g)) for g in seed]
        for _,g in h: d[g]=0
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
    wv=wg[gid]; wv[~side]=1.0; wv[Kg[gid]]=1.0; mod=wv<1-1e-6
    mg=np.zeros(G,bool); mg[gid[mod]]=True; mg|=(np.isfinite(dZ)&(dZ<=18)&~Kg); rg=mg.copy()
    for g in np.where(mg)[0]:
        for o,_ in adj[g]: rg[o]=sideg[o] or rg[o]
    reg=rg[gid]
    return dict(side=side,ML=ML,Kg=Kg,Zv=Zv,dZ=np.where(np.isfinite(dZ[gid]),dZ[gid],99.0),wv=wv,mod=mod,reg=reg,adj=adj)
# ===== face metrics
def faceinfo(P0,P1,tr):
    def geom(P):
        a=P[tr[:,1]]-P[tr[:,0]]; b=P[tr[:,2]]-P[tr[:,0]]; c=P[tr[:,2]]-P[tr[:,1]]; nrm=np.cross(a,b); A=np.linalg.norm(nrm,axis=1)/2
        return nrm,A,np.maximum.reduce([(a*a).sum(1),(b*b).sum(1),(c*c).sum(1)])/(2*A+1e-18)
    n0,A0,as0=geom(P0); n1,A1,as1=geom(P1); ok=A0>1e-10
    def ld(nrm):
        vn=np.zeros((n,3)); 
        for k in range(3): np.add.at(vn,tr[:,k],nrm)
        s=np.zeros(len(tr))
        for k in range(3):
            o=vn[tr[:,k]]-nrm; s+=(o/(np.linalg.norm(o,axis=1)+1e-18)[:,None]*nrm).sum(1)/(np.linalg.norm(nrm,axis=1)+1e-18)
        return s/3
    d0=ld(n0); d1=ld(n1)
    cosang=(n0*n1).sum(1)/(np.linalg.norm(n0,axis=1)*np.linalg.norm(n1,axis=1)+1e-18)
    return dict(A0=A0*1e6,A1=A1*1e6,ratio=A1/np.maximum(A0,1e-18),as0=as0,as1=as1,flip=(d0>0)&(d1<0)&ok,rot90=(cosang<0)&ok,ang=np.degrees(np.arccos(np.clip(cosang,-1,1))),ok=ok)
def edgeg(P0,D,tr):
    E=np.unique(np.sort(np.vstack([tr[:,[0,1]],tr[:,[1,2]],tr[:,[2,0]]]),1),axis=0)
    L0=np.linalg.norm(P0[E[:,0]]-P0[E[:,1]],axis=1)*1000+1e-6; g=np.linalg.norm(D[E[:,0]]-D[E[:,1]],axis=1)*1000/L0
    return np.where(L0>0.05,g,0)
def pairs_intersect(P,tr):
    bv=BVHTree.FromPolygons([tuple(p) for p in P.tolist()],[tuple(t) for t in tr.tolist()],epsilon=0.0)
    out=[]
    for a,b in bv.overlap(bv):
        if a>=b: continue
        if set(gid[tr[a]].tolist())&set(gid[tr[b]].tolist()): continue
        out.append((a,b))
    return out
rep={"fbx_sha256":sha}
# ===== PART 1: left residual audit (E0.2-B vs E0.3)
DL2=dw(A02,"Blink_L"); DR2=dw(A02,"Blink_R"); DLn=dw(A03,"Blink_L")
SL=build(1,DL2); regL=SL["reg"]; trL=tri[regL[tri].any(1)]; print("P left region faces",len(trL),"(E0.3 reported 529)")
P0=W; Pb=W+(DL2+DR2); Pa=W+(DLn+DR2)
fb=faceinfo(P0,Pb,trL); fa=faceinfo(P0,Pa,trL)
ib=set(np.where(fb["flip"])[0]); ia=set(np.where(fa["flip"])[0])
pers=sorted(ib&ia); new=sorted(ia-ib); res=sorted(ib-ia)
ixb=pairs_intersect(Pb,trL); ixa=pairs_intersect(Pa,trL)
ixa_faces=set(x for p in ixa for x in p); ixb_faces=set(x for p in ixb for x in p)
def row(i,cat):
    t=trL[i]; c=W[t].mean(0)
    verdict=("sliver at rest (aspect>30): normal ill-conditioned" if fa["as0"][i]>30 else ("relative only (face turns <90deg, neighbours turn more)" if fa["ang"][i]<90 else "genuine fold (>90deg & relative reversal)"))
    return dict(face=int(i),cat=cat,centroid_mm=[round(float(x)*1000,1) for x in c],dZ_mm=round(float(SL["dZ"][t].min()),1),A0_mm2=round(float(fa["A0"][i]),3),ratio_before=round(float(fb["ratio"][i]),2),ratio_after=round(float(fa["ratio"][i]),2),
      aspect_rest=round(float(fa["as0"][i]),1),aspect_before=round(float(fb["as1"][i]),1),aspect_after=round(float(fa["as1"][i]),1),normal_angle_before=round(float(fb["ang"][i]),1),normal_angle_after=round(float(fa["ang"][i]),1),
      flip_before=bool(i in ib),flip_after=bool(i in ia),in_self_intersection_before=bool(i in ixb_faces),in_self_intersection_after=bool(i in ixa_faces),verdict=verdict,
      touches_modified=bool(SL["mod"][t].any()),touches_seed=bool(SL["Zv"][t].any()))
rows=[row(i,"persistent") for i in pers]+[row(i,"new") for i in new]+[row(i,"resolved") for i in res]
rep["left_audit"]=dict(region_faces=len(trL),flip_before=len(ib),flip_after=len(ia),persistent=len(pers),new=len(new),resolved=len(res),
  self_intersections_before=len(ixb),self_intersections_after=len(ixa),faces_in_intersection_before=len(ixb_faces),faces_in_intersection_after=len(ixa_faces),rows=rows)
from collections import Counter
rep["left_audit"]["verdict_counts_after"]=dict(Counter(r["verdict"] for r in rows if r["flip_after"]))
rep["left_audit"]["new_in_intersection"]=int(sum(1 for r in rows if r["cat"]=="new" and r["in_self_intersection_after"]))
rep["left_audit"]["persistent_touch_modified"]=int(sum(1 for r in rows if r["cat"]=="persistent" and r["touches_modified"]))
print("P LEFT audit",json.dumps({k:v for k,v in rep["left_audit"].items() if k!="rows"}))
for r in rows: print("P  ",r["cat"],r["face"],r["centroid_mm"],"dZ",r["dZ_mm"],"A0",r["A0_mm2"],"asp0",r["aspect_rest"],"ang",r["normal_angle_before"],"->",r["normal_angle_after"],"ix",r["in_self_intersection_before"],"->",r["in_self_intersection_after"],"|",r["verdict"][:28],"mod" if r["touches_modified"] else "")
# ===== vertex-count reconciliation (on E0.2-B data)
ML_L=np.linalg.norm(DL2,axis=1)*1000; ML_R=np.linalg.norm(DR2,axis=1)*1000; MBk=np.linalg.norm(dw(A02,"Blink"),axis=1)*1000
sd_L=W[:,0]>0; sd_R=W[:,0]<0; ax=np.abs(W[:,0])
def cnt(m): return int(m.sum())
rep["vertex_counts"]={"E0.1 '28': Blink key, both sides, dbox>12, Blink>1mm, |x|>0.065 (measured on pre-fix FBX; includes lip-offset contamination era)":cnt((MBk>1)&(dbox>12)&(ax>0.065)),
 "same filter measured here on E0.2-B Blink (|x|>0.065)":cnt((MBk>1)&(dbox>12)&(ax>0.065)),
 "E0.3 report '22': Blink_L, x>0, dbox>12, >1mm, |x|>0.06":cnt(sd_L&(ML_L>1)&(dbox>12)&(ax>0.06)),
 "'11': Blink_R, x<0, dbox>12, >1mm, |x|>0.06":cnt(sd_R&(ML_R>1)&(dbox>12)&(ax>0.06)),
 "E0.3 seeds '23': Blink_L, x>0, dbox>12, >0.3mm, |x|>0.06":cnt(sd_L&(ML_L>0.3)&(dbox>12)&(ax>0.06)),
 "right seeds (same filter, Blink_R >0.3mm)":cnt(sd_R&(ML_R>0.3)&(dbox>12)&(ax>0.06)),
 "L-or-R union at |x|>0.06,>1mm (both keys)":cnt(((ML_L>1)|(ML_R>1))&(dbox>12)&(ax>0.06))}
print("P counts",json.dumps(rep["vertex_counts"]))
# ===== PART 2: right side + minimal local correction of NEW flipped faces on both sides
LDR=float(os.environ.get('LDR',LD)); SR=build(-1,DR2,LDR); print("P RIGHT seeds",cnt(SR["Zv"]),"modified",cnt(SR["mod"]),"w0",cnt(SR["wv"]<1e-6))
wL0=A03_w=np.ones(n); _p=np.load("D:/Unity Project/RailwayRenaissance/Library/HairV2/E03/temple_L_patch.npz"); wL0[_p["indices"]]=_p["w"]
assert np.abs(wL0-SL["wv"]).max()<1e-5, "left w differs from E0.3"
TS=(.25,.5,.75,1.0)
def flips_set(Dside_before,w,Dother,sideprefix,tr,mod):
    Dn=w[:,None]*Dside_before; new=set(); 
    for t in TS:
        fb=faceinfo(W,W+t*(Dside_before+Dother),tr)["flip"]; fa=faceinfo(W,W+t*(Dn+Dother),tr)["flip"]
        new|=set(np.where(fa&~fb)[0].tolist())
    return new
def refine(S,Dsb,Dother,tr,tag):
    w=S["wv"].copy(); mod=S["mod"]; log=[]
    for it in range(8):
        nf=flips_set(Dsb,w,Dother,tag,tr,mod); log.append(len(nf))
        if not nf: break
        vs=np.unique(tr[sorted(nf)].ravel()); vs=vs[mod[vs]&(w[vs]>0)]
        if len(vs)==0: break
        # welded duplicates move together
        gsel=set(gid[vs].tolist()); vv=np.array([v for v in np.where(mod)[0] if gid[v] in gsel]); w[vv]*=0.5
    return w,log
trR_=tri[SR["reg"][tri].any(1)]
wLr,logL=refine(SL,DL2,DR2,trL,"L"); wRr,logR=refine(SR,DR2,DL2,trR_,"R")
print("P refine log L (new flipped faces per pass):",logL,"R:",logR,"| left verts changed by refinement",int((np.abs(wLr-SL["wv"])>1e-9).sum()),"right (vs raw)",int((np.abs(wRr-SR["wv"])>1e-9).sum()))
rep["refine"]=dict(left_new_flip_faces_per_pass=logL,right_new_flip_faces_per_pass=logR,left_verts_w_changed=int((np.abs(wLr-SL["wv"])>1e-9).sum()),right_verts_w_changed=int((np.abs(wRr-SR["wv"])>1e-9).sum()),rule="faces newly locally-flipped (vs before, at same weight) -> halve w of their modified non-protected verts, <=8 passes")
rep['refine']['applied']=False; rep['refine']['note']='tried: halving w on new-flip faces does not converge (6-8 new faces every pass, left intersections 13->17); NOT applied, left stays as E0.3'
wR=SR['wv']; modR=SR['mod']; wLf=SL['wv']
F=dict(A02)
DLl=A02["Blink_L"]-B; DRl=A02["Blink_R"]-B
F["Blink_L"]=B+wLf[:,None]*DLl; F["Blink_R"]=B+wR[:,None]*DRl; F["Blink"]=A02["Blink"]-(1-wLf[:,None])*DLl-(1-wR[:,None])*DRl
DLn=dw(F,"Blink_L"); DRn=dw(F,"Blink_R")
for k in ("Blink_L","Blink_R","Blink"): KB[k].data.foreach_set("co",F[k].ravel())
me.update()
# left audit of the applied state (same face indices; must equal E0.3)
Pa=W+(DLn+DR2); fa2=faceinfo(P0,Pa,trL); ia2=set(np.where(fa2["flip"])[0]); ixa2=pairs_intersect(Pa,trL)
rep["left_audit_applied"]=dict(flip_after=len(ia2),persistent=len(ib&ia2),new=len(ia2-ib),resolved=len(ib-ia2),self_intersections=len(ixa2),new_faces=sorted(int(x) for x in ia2-ib))
print("P LEFT applied",rep["left_audit_applied"])
# right audit (L+R=100%, before vs applied)
trRa=trR_; PbR=W+(DL2+DR2); PaR=W+(DLn+DRn); gb_=faceinfo(W,PbR,trRa); ga_=faceinfo(W,PaR,trRa)
ibR=set(np.where(gb_["flip"])[0]); iaR=set(np.where(ga_["flip"])[0]); ixbR=pairs_intersect(PbR,trRa); ixaR=pairs_intersect(PaR,trRa); ixaF=set(x for p in ixaR for x in p)
rep["right_audit"]=dict(region_faces=len(trRa),flip_before=len(ibR),flip_after=len(iaR),persistent=len(ibR&iaR),new=len(iaR-ibR),resolved=len(ibR-iaR),self_intersections_before=len(ixbR),self_intersections_after=len(ixaR),
  new_in_intersection=int(sum(1 for i in (iaR-ibR) if i in ixaF)),new_faces=[dict(face=int(i),centroid_mm=[round(float(x)*1000,1) for x in W[trRa[i]].mean(0)],normal_angle_after=round(float(ga_["ang"][i]),1),touches_seed=bool(SR["Zv"][trRa[i]].any())) for i in sorted(iaR-ibR)])
print("P RIGHT audit",json.dumps(rep["right_audit"]))
# ===== PART 3: two-sided metrics (before=E0.2-B arrays, after=final) on union region
reg=SL["reg"]|SR["reg"]; trU=tri[reg[tri].any(1)]; trRr=tri[SR["reg"][tri].any(1)]
DBk2=dw(A02,"Blink"); DBkn=dw(F,"Blink")
STATES={"L_only":(lambda t,DL,DR,DB:t*DL),"R_only":(lambda t,DL,DR,DB:t*DR),"Blink":(lambda t,DL,DR,DB:t*DB),"L+R":(lambda t,DL,DR,DB:t*(DL+DR))}
def regmetrics(tr,regmask):
    out={}
    for st,fn in STATES.items():
        out[st]=[]
        for t in (0,.25,.5,.75,1):
            r={}
            for lab,(DL,DR,DB) in (("before",(DL2,DR2,DBk2)),("after",(DLn,DRn,DBkn))):
                Dd=fn(t,DL,DR,DB); fi=faceinfo(W,W+Dd,tr); g=edgeg(W,Dd,tr)
                r[lab]=dict(area_gt3=int(((fi["ratio"]>3)&fi["ok"]).sum()),area_max=round(float(fi["ratio"][fi["ok"]].max()),2),aspect_gt30=int(((fi["as1"]>30)&fi["ok"]).sum()),aspect_new=int(((fi["as1"]>30)&(fi["as0"]<=30)&fi["ok"]).sum()),
                    local_flip=int(fi["flip"].sum()),rot_gt90=int(fi["rot90"].sum()),g_gt2p5=int((g>2.5).sum()),g_max=round(float(g.max()),2))
            out[st].append(dict(w=t,**r))
    return out
rep["two_side_metrics_union_region"]=dict(faces=len(trU),metrics=regmetrics(trU,reg))
rep["right_region_metrics"]=dict(faces=len(trRr),metrics=regmetrics(trRr,SR["reg"]))
# tail-face (touching right seeds) and right audit
ZfR=SR["Zv"][tri].any(1); trZR=tri[ZfR]
def tail(DD,tr):
    fi=faceinfo(W,W+DD,tr); return dict(faces=len(tr),area_gt3=int(((fi["ratio"]>3)&fi["ok"]).sum()),area_max=round(float(fi["ratio"][fi["ok"]].max()),1),aspect_gt30=int(((fi["as1"]>30)&fi["ok"]).sum()),aspect_max=round(float(fi["as1"][fi["ok"]].max()),0),local_flip=int(fi["flip"].sum()))
rep["right_tail_faces_w100"]=dict(before=tail(DR2+0*DL2,trZR),after=tail(DRn,trZR),seed_max_move_before_mm=round(float(ML_R[SR["Zv"]].max()),2))
# self intersections at L+R 100% before/after on union region
Pb2=W+(DL2+DR2); Pa2=W+(DLn+DRn); rep["self_intersections_LR100_union"]=dict(before=len(pairs_intersect(Pb2,trU)),after=len(pairs_intersect(Pa2,trU)))
rep["right_params"]=dict(DK=DK,LD=LDR,smooth=SM,seed_verts=cnt(SR["Zv"]),modified_verts=cnt(modR),zero_verts=cnt(wR<1e-6))
rep["right_max_w_drop"]=round(float((SR["wv"]-wR).max()),3)
# ===== integrity
cur={k:np.empty(0) for k in keys}
def arr(k):
    a=np.empty(n*3,np.float32); KB[k].data.foreach_get("co",a); return a.reshape(n,3).copy()
cur={k:arr(k) for k in keys}
chgR=np.abs(cur["Blink_R"]-A03["Blink_R"]).max(axis=1)>0; chgB=np.abs(cur["Blink"]-A03["Blink"]).max(axis=1)>0
lip=np.where((np.linalg.norm(A03["Mouth_A"]-B,axis=1)*1000>1.0)&(W[:,2]<1.52)&(W[:,2]>1.44))[0]
res=np.linalg.norm((cur["Blink"]-B)-(cur["Blink_L"]-B)-(cur["Blink_R"]-B),axis=1)*1000
protR=(W[:,0]<0)&(dbox<=DK)
rep["integrity"]=dict(changed_keys_vs_E03=[k for k in keys if not np.array_equal(cur[k],A03[k])],changed_keys_vs_E02B=[k for k in keys if not np.array_equal(cur[k],A02[k])],
  basis_identical=bool(np.array_equal(cur["Basis"],B)),left_changed_verts_vs_E03=int((np.abs(cur["Blink_L"]-A03["Blink_L"]).max(axis=1)>0).sum()),
  changed_verts_R=int(chgR.sum()),changed_verts_Blink_vs_E03=int(chgB.sum()),changed_on_left_side=int((chgR&(W[:,0]>0)).sum()),left_changed_in_protected_core=int(((np.abs(cur["Blink_L"]-A02["Blink_L"]).max(axis=1)>0)&(W[:,0]>0)&(dbox<=DK)).sum()),changed_in_right_protected_core=int((chgR&protR).sum()),core_verts=int(protR.sum()),
  right_max_change_mm=round(float(np.linalg.norm(cur["Blink_R"]-A03["Blink_R"],axis=1).max()*1000),3),
  mouth_and_other_keys_unchanged=all(np.array_equal(cur[k],A02[k]) for k in keys if k not in("Blink","Blink_L","Blink_R")),
  blink_vs_LR_resid_max_mm=round(float(res.max()),5),lip_band_max_mm=dict(Blink=round(float(np.linalg.norm(cur["Blink"][lip]-B[lip],axis=1).max()*1000),5),Blink_L=round(float(np.linalg.norm(cur["Blink_L"][lip]-B[lip],axis=1).max()*1000),5),Blink_R=round(float(np.linalg.norm(cur["Blink_R"][lip]-B[lip],axis=1).max()*1000),5)),
  right_core_moving_gt1_changed=int((chgR&protR&(ML_R>1)).sum()),right_moving_gt3_changed=int((chgR&(ML_R>3)).sum()),
  mesh_vertices_identical=bool(np.array_equal(np.array([tuple(v.co) for v in me.vertices],np.float32),B)),n_polys=len(me.polygons),n_loops=len(me.loops),n_edges=len(me.edges),vertex_groups=len(ob.vertex_groups),uv_layers=len(me.uv_layers))
print("P RIGHT params",json.dumps(rep["right_params"])); print("P integrity",json.dumps(rep["integrity"])); print("P right tail",json.dumps(rep["right_tail_faces_w100"])); print("P ix LR100",rep["self_intersections_LR100_union"])
for st in ("R_only","L+R","Blink"):
    for r in rep["two_side_metrics_union_region"]["metrics"][st]:
        if r["w"] in(.5,1): print("P union",st,r["w"],"before",r["before"],"after",r["after"])
np.savez_compressed(f"{OUTD}/temple_R_patch.npz",indices=np.where(modR)[0].astype(np.int32),w=wR[modR].astype(np.float32),base_fbx_sha256=sha,verts=n)
json.dump(rep,open(f"{OUTD}/e03b_report.json","w"),indent=1,default=float)
if not int(os.environ.get('RENDER',1)): sys.exit()
# ===== renders
for o in bpy.data.objects:
    if o.type=="MESH" and o is not ob: o.hide_render=True
for o in list(bpy.data.objects):
    if o.type=="CAMERA": bpy.data.objects.remove(o)
cam=setup_render(640,640)
def setk(d):
    for k in KB:
        if k.name!="Basis": k.value=0
    for k,v in d.items(): KB[k].value=v
def put(arrs): 
    for k in ("Blink","Blink_L","Blink_R"): KB[k].data.foreach_set("co",arrs[k].ravel())
    me.update()
RV=("R50",-50,Vector((-0.058,-0.045,1.545)),0.09)
put(A02); 
for t in (0,.25,.5,.75,1):
    setk({"Blink_L":t,"Blink_R":t}); shoot(cam,RV[2],RV[3],RV[1],0,f"{OUTD}/R_before_{int(t*100)}.png")
put(F)
for t in (0,.25,.5,.75,1):
    setk({"Blink_L":t,"Blink_R":t}); shoot(cam,RV[2],RV[3],RV[1],0,f"{OUTD}/R_after_{int(t*100)}.png")
VV={"front":(0,Vector((0,-0.05,1.55)),0.2),"L45":(45,Vector((0.04,-0.05,1.55)),0.16),"R45":(-45,Vector((-0.04,-0.05,1.55)),0.16)}
for tag,arrs in (("before",A02),("after",F)):
    put(arrs)
    for st,d in {"LR100":{"Blink_L":1,"Blink_R":1},"Blink100":{"Blink":1},"L100":{"Blink_L":1},"R100":{"Blink_R":1}}.items():
        setk(d)
        for vn,(y,Tc,sz) in VV.items():
            if st in("L100","R100") and vn!=("L45" if st=="L100" else "R45"): continue
            shoot(cam,Tc,sz,y,0,f"{OUTD}/both_{tag}_{st}_{vn}.png")
setk({}); bpy.ops.wm.save_as_mainfile(filepath=f"{OUTD}/Suiyue_E03B.blend")
print("P done")
