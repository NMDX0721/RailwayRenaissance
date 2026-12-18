"""EarLab E0.4-B1: lid seam displacement consistency experiment (experiment copies only; official FBX / Basis / topology untouched).
Baseline = E0.2-B. Step 1 = class A (same-island seam duplicates). Step 2 = class B (cross-piece seams) on top of step 1. Class C is never touched.
Outputs: Library/HairV2/E04B/Suiyue_E04B1_step1.blend, Suiyue_E04B1_step2.blend; tools/SuiyueHairV2/e04b1/{e04b1_report.json,step1_patch.npz,step2_patch.npz}"""
import sys,os,json,hashlib,heapq; sys.path.insert(0,"D:/Unity Project/RailwayRenaissance/Library/HairV2")
import numpy as np,bpy
from collections import defaultdict,Counter
from mathutils.bvhtree import BVHTree
ROOT="D:/Unity Project/RailwayRenaissance"; FBXP=ROOT+"/Assets/Models/Characters/Suiyue/Suiyue_Meshy_Base.fbx"
sha=hashlib.sha256(open(FBXP,"rb").read()).hexdigest(); assert sha=="a2a0fcefb6a5e9051ee27291081dcb82bbbd0a7148cfccfce3be7ac0293554b1"
OUT=ROOT+"/tools/SuiyueHairV2/e04b1"; BL=ROOT+"/Library/HairV2/E04B"; os.makedirs(OUT,exist_ok=True)
POL=os.environ.get("POL","M"); RR=float(os.environ.get("RR","4")); SWEEP=int(os.environ.get("SWEEP","1"))
bpy.ops.wm.open_mainfile(filepath=ROOT+"/Library/HairV2/E02B/Suiyue_E02B.blend")
ob=bpy.data.objects["Suiyue_Body"]; me=ob.data; n=len(me.vertices); KB=me.shape_keys.key_blocks; keys=[k.name for k in KB]; assert n==232351
Mw=np.array(ob.matrix_world)[:3,:3]; T=np.array(ob.matrix_world)[:3,3]
def arr(k):
    a=np.empty(n*3,np.float32); KB[k].data.foreach_get("co",a); return a.reshape(n,3).copy()
K0={k:arr(k) for k in keys}; B=K0["Basis"]; W=B@Mw.T+T
dW=lambda K,k:(K[k]-B)@Mw.T*1000        # world delta, mm
DB=dW(K0,"Blink"); DL=dW(K0,"Blink_L"); DR=dW(K0,"Blink_R")
cx=np.clip(np.abs(W[:,0]),0.015,0.075); cy=np.clip(W[:,1],-0.085,-0.035); cz=np.clip(W[:,2],1.545,1.64)
dbox=np.sqrt((np.abs(W[:,0])-cx)**2+(W[:,1]-cy)**2+(W[:,2]-cz)**2)*1000
ed=np.empty(len(me.edges)*2,np.int32); me.edges.foreach_get("vertices",ed); ed=ed.reshape(-1,2)
me.calc_loop_triangles(); tri=np.empty(len(me.loop_triangles)*3,np.int32); me.loop_triangles.foreach_get("vertices",tri); tri=tri.reshape(-1,3)
tp=np.empty(len(me.loop_triangles),np.int32); me.loop_triangles.foreach_get("polygon_index",tp)
pm=np.empty(len(me.polygons),np.int32); me.polygons.foreach_get("material_index",pm); tm=pm[tp]
s1=np.zeros(n,bool); s1[tri[tm==1].ravel()]=True
par=np.arange(n)
def find(x):
    while par[x]!=x: par[x]=par[par[x]]; x=par[x]
    return x
for a,b in ed.tolist():
    ra,rb=find(a),find(b)
    if ra!=rb: par[ra]=rb
isl=np.array([find(i) for i in range(n)]); _,isl=np.unique(isl,return_inverse=True)
nbrs=[[] for _ in range(n)]
for a,b in ed.tolist(): nbrs[a].append(b); nbrs[b].append(a)
Lrest=lambda a,b: float(np.linalg.norm(W[a]-W[b])*1000)
key=np.round(W*1e5).astype(np.int64); _,gid=np.unique(key,axis=0,return_inverse=True); gid=gid.ravel()
CL=json.load(open(OUT+"/classification.json"))       # from v234_classify.py (same baseline)
groups={c:[g for g in CL if g["cls"]==c] for c in ("A","B","C")}
Cmask=np.zeros(n,bool)
for g in groups["C"]:
    for m in g["members"]: Cmask[m["v"]]=True
excl=Cmask|s1|(dbox>40)
ss=lambda x:np.where(x>=1,1.0,np.where(x<=0,0.0,x*x*(3-2*x)))
# ---------- L/R correspondence verification on the Blink key
resid=np.linalg.norm(DB-DL-DR,axis=1)
sideL=W[:,0]>0
chk=dict(blink_minus_LR_max_mm=float(resid.max()),
 verts_with_L_motion_on_right=int(((np.linalg.norm(DL,axis=1)>1e-4)&~sideL).sum()),verts_with_R_motion_on_left=int(((np.linalg.norm(DR,axis=1)>1e-4)&sideL).sum()),
 left_verts_Blink_eq_BlinkL=bool(np.abs(DB[sideL]-DL[sideL]).max()<1e-3),right_verts_Blink_eq_BlinkR=bool(np.abs(DB[~sideL]-DR[~sideL]).max()<1e-3))
print("LR check",chk)
# ---------- the repair
def fix(D,sel,R,pol,protect=()):
    """D: world delta (mm) of Blink (n,3). sel: list of group dicts. returns new D, per-group log."""
    Dn=D.copy(); seed={}; log=[]
    for g in sel:
        vs=[m["v"] for m in g["members"]]; vset=set(vs); e={}
        for v in vs:
            us=[u for u in nbrs[v] if u not in vset]
            e[v]=float(np.linalg.norm(D[v]-D[us].mean(0))) if us else -1.0
        cred=[v for v in vs if e[v]<=1.0]
        cand=cred if cred else vs
        if pol=="O" and (not cred or len(cred)==len(vs)):      # outlier-only policy: nothing to repair if every member agrees with its own piece
            log.append(dict(g=g["g"],cls=g["cls"],side=g["side"],n=len(vs),spread_before=g["spread_mm"],n_credible=len(cred),chosen=None,policy=pol,note="all members self-consistent: left as is" if cred else "no credible member"))
            continue
        mag={v:float(np.linalg.norm(D[v])) for v in cand}
        ref=max(cand,key=lambda v:mag[v]) if pol=="M" else min(cand,key=lambda v:mag[v])
        close=[v for v in cand if np.linalg.norm(D[v]-D[ref])<=0.5]
        dstar=np.median(D[close],axis=0)
        for v in vs: seed[v]=(dstar-D[v]) if (pol!="O" or e[v]>1.0) else np.zeros(3)
        log.append(dict(g=g["g"],cls=g["cls"],side=g["side"],n=len(vs),spread_before=g["spread_mm"],n_credible=len(cred),chosen=int(ref),dstar_mm=[round(float(x),2) for x in dstar],
                        policy=pol,max_corr_mm=round(float(max(np.linalg.norm(seed[v]) for v in vs)),2)))
    num=np.zeros((n,3)); den=np.zeros(n)
    for s,c in seed.items():
        dist={s:0.0}; h=[(0.0,s)]
        while h:
            d_,v=heapq.heappop(h)
            if d_>dist[v]: continue
            for u in nbrs[v]:
                if u in seed or u in protect or excl[u] or isl[u]!=isl[s]: continue
                nd=d_+Lrest(v,u)
                if nd<R and nd<dist.get(u,1e9): dist[u]=nd; heapq.heappush(h,(nd,u))
        for v,d_ in dist.items():
            if v in seed: continue
            f=float(ss(np.array(1-d_/R))); num[v]+=f*c; den[v]+=f
    for s,c in seed.items(): Dn[s]=D[s]+c
    nz=np.where(den>0)[0]
    Dn[nz]=D[nz]+num[nz]/np.maximum(1.0,den[nz])[:,None]
    return Dn,log
# ---------- face metrics (same definition as E0.3-B)
def faceinfo(P0,P1,tr):
    def geom(P):
        a=P[tr[:,1]]-P[tr[:,0]]; b=P[tr[:,2]]-P[tr[:,0]]; c=P[tr[:,2]]-P[tr[:,1]]; nrm=np.cross(a,b); A=np.linalg.norm(nrm,axis=1)/2
        return nrm,A,np.maximum.reduce([(a*a).sum(1),(b*b).sum(1),(c*c).sum(1)])/(2*A+1e-18)
    n0,A0,as0=geom(P0); n1,A1,as1=geom(P1); ok=A0>1e-10
    def ld(nrm):
        vn=np.zeros((n,3))
        for k in range(3): np.add.at(vn,tr[:,k],nrm)
        s=np.zeros(len(tr))
        for k in range(3):
            o=vn[tr[:,k]]-nrm; s+=(o/(np.linalg.norm(o,axis=1)+1e-18)[:,None]*nrm).sum(1)/(np.linalg.norm(nrm,axis=1)+1e-18)
        return s/3
    d0=ld(n0); d1=ld(n1); cosang=(n0*n1).sum(1)/(np.linalg.norm(n0,axis=1)*np.linalg.norm(n1,axis=1)+1e-18)
    return dict(ratio=A1/np.maximum(A0,1e-18),flip=(d0>0)&(d1<0)&ok,rot90=(cosang<0)&ok,as0=as0,as1=as1,ok=ok)
def pairs_ix(P,tr,ids):
    bv=BVHTree.FromPolygons([tuple(p) for p in P.tolist()],[tuple(t) for t in tr.tolist()],epsilon=0.0); out=set()
    for a,b in bv.overlap(bv):
        if a>=b: continue
        if set(gid[tr[a]].tolist())&set(gid[tr[b]].tolist()): continue
        out.add((int(ids[a]),int(ids[b])))
    return out
def metrics(Dsets,state,t,tr,ids,do_ix=True):
    """Dsets: dict label->(n,3) delta mm for the chosen state. returns per label sets for comparison."""
    res={}
    for lab,Dx in Dsets.items():
        P1=W*1000+t*Dx; fi=faceinfo(W*1000,P1,tr)
        E=np.unique(np.sort(np.vstack([tr[:,[0,1]],tr[:,[1,2]],tr[:,[2,0]]]),1),axis=0)
        L0=np.linalg.norm(W[E[:,0]]-W[E[:,1]],axis=1)*1000; L1=np.linalg.norm(P1[E[:,0]]-P1[E[:,1]],axis=1)
        stre=np.where((L0>0.05)&(L1/np.maximum(L0,1e-9)>3))[0]
        res[lab]=dict(flip=set(ids[np.where(fi["flip"])[0]].tolist()),rot90=set(ids[np.where(fi["rot90"])[0]].tolist()),area3=set(ids[np.where((fi["ratio"]>3)&fi["ok"])[0]].tolist()),
                      edge3=set(map(tuple,E[stre].tolist())),ix=pairs_ix(P1,tr,ids) if do_ix else set())
    return res
def compare(res,a,b):
    out={}
    for m in ("flip","rot90","area3","edge3","ix"):
        A_,B_=res[a][m],res[b][m]; out[m]=dict(before=len(A_),after=len(B_),new=len(B_-A_),resolved=len(A_-B_),persistent=len(A_&B_))
    return out
# ---------- variants
selA=groups["A"]; selB=groups["B"]; selAB=selA+selB
variants={}
if SWEEP:
    for pol in ("M","S","O"):
        for R in (2.0,4.0,8.0):
            D1,_=fix(DB,selA,R,pol); P1=set(m['v'] for g in selA for m in g['members']); D2,_=fix(D1,selB,R,pol,protect=P1); variants[(pol,R)]=(D1,D2)
    print("sweep built",list(variants))
D1,log1=fix(DB,selA,RR,POL); P1=set(m['v'] for g in selA for m in g['members']); D2,log2=fix(D1,selB,RR,POL,protect=P1); variants[(POL,RR)]=(D1,D2)
# ---------- region = eye band + every vertex any variant touched (+1 ring)
touched=np.zeros(n,bool)
for (_,D2v) in variants.values(): touched|=(np.abs(D2v-DB).max(1)>1e-9)
tv=touched.copy()
for v in np.where(touched)[0]:
    for u in nbrs[v]: tv[u]=True
regf=(dbox[tri]<=14).any(1)|tv[tri].any(1); ids=np.where(regf)[0]; trR=tri[ids]
print("region faces",len(ids),"touched verts",int(touched.sum()))
sweep={}
if SWEEP:
    for (pol,R),(Da,Db) in variants.items():
        row={}
        for t in (0.5,1.0):
            r=metrics({"base":DB,"s2":Db},"Blink",t,trR,ids); row[str(t)]=compare(r,"base","s2")
        sweep[f"{pol}_R{R}"]=row
        c=row["1.0"]; print("SWEEP",pol,R,"t=1 new flip",c["flip"]["new"],"new ix",c["ix"]["new"],"new edge3",c["edge3"]["new"],"new area3",c["area3"]["new"],"| t=.5 new flip",row["0.5"]["flip"]["new"],"new ix",row["0.5"]["ix"]["new"])
# ---------- final metrics at 0/25/50/75/100, Blink, both steps vs baseline
final={}
for t in (0,.25,.5,.75,1.0):
    r=metrics({"base":DB,"s1":D1,"s2":D2},"Blink",t,trR,ids)
    final[str(t)]=dict(step1_vs_base=compare(r,"base","s1"),step2_vs_base=compare(r,"base","s2"),step2_vs_step1=compare(r,"s1","s2"))
# L-only / R-only (the same correction goes to the owner key): derive the keys
cL=(D2-DB)*sideL[:,None]; cR=(D2-DB)*(~sideL)[:,None]; DLn=DL+cL; DRn=DR+cR
for tag,(Db,Dn) in {"L_only":(DL,DLn),"R_only":(DR,DRn)}.items():
    final[tag]={}
    for t in (.5,1.0):
        r=metrics({"base":Db,"s2":Dn},tag,t,trR,ids); final[tag][str(t)]=compare(r,"base","s2")
# ---------- seam metrics
def seam(Dx):
    out={}
    for c in ("A","B","C"):
        sp=[]
        for g in groups[c]:
            vs=[m["v"] for m in g["members"]]; d=Dx[vs]; sp.append(float(np.linalg.norm(d[:,None]-d[None],axis=2).max()))
        sp=np.array(sp) if sp else np.zeros(1)
        out[c]=dict(groups=len(groups[c]),spread_gt1=int((sp>1).sum()),spread_gt0p1=int((sp>0.1).sum()),max_mm=round(float(sp.max()),3))
    return out
seams=dict(base=seam(DB),step1=seam(D1),step2=seam(D2))
sweep_seams={f'{p_}_R{R_}':{c:v for c,v in seam(Db_).items() if c!='C'} for (p_,R_),(Da_,Db_) in variants.items()}
for k_,v_ in sweep_seams.items(): print('SWEEPSEAM',k_,v_)
# ---------- change statistics
def chg(Da,Db,name):
    d=np.linalg.norm(Db-Da,axis=1); ch=np.where(d>1e-9)[0]
    return dict(changed=int(len(ch)),gt0p1=int((d>0.1).sum()),gt1=int((d>1).sum()),gt5=int((d>5).sum()),max_mm=round(float(d.max()),2),
      changed_in_C=int(Cmask[ch].sum()),changed_in_slot1=int(s1[ch].sum()),changed_dbox_le3=int((dbox[ch]<=3).sum()),
      changed_that_were_static_lt0p1=int((np.linalg.norm(Da[ch],axis=1)<0.1).sum()),changed_that_were_moving_gt1=int((np.linalg.norm(Da[ch],axis=1)>1).sum()),
      x_range_mm=[round(float(W[ch,0].min()*1000),1),round(float(W[ch,0].max()*1000),1)] if len(ch) else None)
cstat=dict(step1=chg(DB,D1,"s1"),step2_vs_base=chg(DB,D2,"s2"),step2_vs_step1=chg(D1,D2,"s2-s1"))
# ---------- write blends
def local(c): return (c/1000)@Mw
def make(Dx,path,tag):
    c=Dx-DB; cl=local(c).astype(np.float32); K=dict(K0)
    K["Blink"]=K0["Blink"]+cl; K["Blink_L"]=K0["Blink_L"]+cl*sideL[:,None]; K["Blink_R"]=K0["Blink_R"]+cl*(~sideL)[:,None]
    for k in ("Blink","Blink_L","Blink_R"): KB[k].data.foreach_set("co",K[k].ravel())
    me.update(); bpy.ops.wm.save_as_mainfile(filepath=path)
    return K
K1=make(D1,BL+"/Suiyue_E04B1_step1.blend","s1")
K2=make(D2,BL+"/Suiyue_E04B1_step2.blend","s2")
for tag,Dx,K in (("step1",D1,K1),("step2",D2,K2)):
    ch=np.where(np.abs(K["Blink"]-K0["Blink"]).max(1)>0)[0]
    np.savez_compressed(f"{OUT}/{tag}_patch.npz",indices=ch.astype(np.int32),Blink_delta_local=(K["Blink"]-K0["Blink"])[ch],base_fbx_sha256=sha,verts=n,policy=POL,R_mm=RR)
# ---------- integrity (re-read from the saved step2 blend)
bpy.ops.wm.open_mainfile(filepath=BL+"/Suiyue_E04B1_step2.blend"); ob=bpy.data.objects["Suiyue_Body"]; me=ob.data; KB=me.shape_keys.key_blocks
def arr2(k):
    a=np.empty(n*3,np.float32); KB[k].data.foreach_get("co",a); return a.reshape(n,3).copy()
cur={k:arr2(k) for k in keys}
lipv=np.where((np.linalg.norm(K0["Mouth_A"]-B,axis=1)*1000>1.0)&(W[:,2]<1.52)&(W[:,2]>1.44))[0]
fin_res=np.linalg.norm((cur["Blink"]-B)-(cur["Blink_L"]-B)-(cur["Blink_R"]-B),axis=1)*1000
integ=dict(fbx_sha256=sha,keys_order_same=[k.name for k in KB]==keys,changed_keys=[k for k in keys if not np.array_equal(cur[k],K0[k])],basis_identical=bool(np.array_equal(cur["Basis"],B)),
  mesh_verts_identical=bool(np.array_equal(np.array([tuple(v.co) for v in me.vertices],np.float32),B)),rest_state_changed_verts=0,
  polys=len(me.polygons),loops=len(me.loops),edges=len(me.edges),vertex_groups=len(ob.vertex_groups),uv_layers=len(me.uv_layers),
  slot1_eye_disc_verts_changed=int((np.abs(cur["Blink"]-K0["Blink"]).max(1)>0)[s1].sum()),class_C_verts_changed=int((np.abs(cur["Blink"]-K0["Blink"]).max(1)>0)[Cmask].sum()),
  blink_minus_LR_max_mm_before=round(float(resid.max()),6),blink_minus_LR_max_mm_after=round(float(fin_res.max()),6),
  lip_band_verts=int(len(lipv)),lip_band_changed_keys=[k for k in keys if k.startswith("Blink") and np.abs(cur[k][lipv]-K0[k][lipv]).max()>0],
  mouth_keys_unchanged=all(np.array_equal(cur[k],K0[k]) for k in keys if k.startswith("Mouth_")),
  non_blink_keys_unchanged=all(np.array_equal(cur[k],K0[k]) for k in keys if k not in("Blink","Blink_L","Blink_R")),
  blink_L_changed_on_right_side=int(((np.abs(cur["Blink_L"]-K0["Blink_L"]).max(1)>0)&~sideL).sum()),blink_R_changed_on_left_side=int(((np.abs(cur["Blink_R"]-K0["Blink_R"]).max(1)>0)&sideL).sum()))
rep=dict(fbx_sha256=sha,policy=POL,R_mm=RR,LR_check=chk,class_counts={c:Counter(g["side"] for g in groups[c]) for c in groups},
  step1_groups=log1,step2_groups=log2,sweep=sweep,sweep_seams=sweep_seams,metrics_final=final,seams=seams,change_stats=cstat,integrity=integ,region_faces=int(len(ids)))
json.dump(rep,open(OUT+"/e04b1_report.json","w"),indent=1,default=float)
print("SEAMS",json.dumps(seams)); print("CHG",json.dumps(cstat)); print("INTEG",json.dumps(integ,default=float))
for t in ("0.5","1.0"):
    f=final[t]; print("FINAL t",t,"step1",{m:(v["new"],v["resolved"]) for m,v in f["step1_vs_base"].items()},"step2",{m:(v["new"],v["resolved"]) for m,v in f["step2_vs_base"].items()})
print("DONE")
