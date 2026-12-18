"""EarLab E0.4-B2-A: single (left) eye closure target on the E0.2-B baseline. Experiment copies only.
Method: lid-margin loop (verts shared by skin faces and eye-material faces) gets hard targets on a designed closure curve; eye-material patch interior stays fixed;
everything outside a geodesic region is fixed at zero; the rest is solved as a biharmonic (thin-plate-like, ||L d||^2) displacement field on the position-welded surface graph with CG.
env: F (closure fraction between lower and upper margin, default .35), RG (region radius mm, 24), SHEET (fixed|follow), OUTN (output name), RENDERLESS
Outputs Library/HairV2/E04C/Suiyue_<OUTN>.blend and tools/SuiyueHairV2/e04c/<OUTN>_report.json"""
import sys,os,json,hashlib,heapq; sys.path.insert(0,"D:/Unity Project/RailwayRenaissance/Library/HairV2")
import numpy as np,bpy
from collections import defaultdict,Counter
from mathutils.bvhtree import BVHTree
from mathutils import Vector
ROOT="D:/Unity Project/RailwayRenaissance"; FBXP=ROOT+"/Assets/Models/Characters/Suiyue/Suiyue_Meshy_Base.fbx"
sha=hashlib.sha256(open(FBXP,"rb").read()).hexdigest(); assert sha=="a2a0fcefb6a5e9051ee27291081dcb82bbbd0a7148cfccfce3be7ac0293554b1"
BL=ROOT+"/Library/HairV2/E04C"; OUT=ROOT+"/tools/SuiyueHairV2/e04c"; os.makedirs(OUT,exist_ok=True)
FR=float(os.environ.get("F",.35)); RG=float(os.environ.get("RG",24)); SHEET=os.environ.get("SHEET","fixed"); SEAMTOL=float(os.environ.get("SEAMTOL",0.5)); METHOD=os.environ.get("METHOD","graph"); RS=float(os.environ.get("RS",24)); DP=float(os.environ.get("DP",3.0)); LAM=float(os.environ.get("LAM",1e-4)); OUTN=os.environ.get("OUTN","B2A"); UPY=float(os.environ.get("UPY",-0.4)); OVL=float(os.environ.get("OVL",0.0)); BIH=int(os.environ.get("BIH",1))
bpy.ops.wm.open_mainfile(filepath=ROOT+"/Library/HairV2/E02B/Suiyue_E02B.blend")
ob=bpy.data.objects["Suiyue_Body"]; me=ob.data; n=len(me.vertices); KB=me.shape_keys.key_blocks; keys=[k.name for k in KB]; assert n==232351
Mw=np.array(ob.matrix_world)[:3,:3]; T=np.array(ob.matrix_world)[:3,3]
def arr(k):
    a=np.empty(n*3,np.float32); KB[k].data.foreach_get("co",a); return a.reshape(n,3).copy()
K0={k:arr(k) for k in keys}; B=K0["Basis"]; W=B@Mw.T+T; Wmm=W*1000
dW=lambda K,k:(K[k]-B)@Mw.T*1000
DBo=dW(K0,"Blink"); DLo=dW(K0,"Blink_L"); DRo=dW(K0,"Blink_R")
ed=np.empty(len(me.edges)*2,np.int32); me.edges.foreach_get("vertices",ed); ed=ed.reshape(-1,2)
me.calc_loop_triangles(); tri=np.empty(len(me.loop_triangles)*3,np.int32); me.loop_triangles.foreach_get("vertices",tri); tri=tri.reshape(-1,3)
tp=np.empty(len(me.loop_triangles),np.int32); me.loop_triangles.foreach_get("polygon_index",tp)
pm=np.load(BL+"/slot_pm.npz")["pm"]; assert len(pm)==len(me.polygons); tm=pm[tp]       # E02B blend lost slot ids: take them from the FBX import (identical topology, verified)
s0=np.zeros(n,bool); s1=np.zeros(n,bool); s0[tri[tm==0].ravel()]=True; s1[tri[tm==1].ravel()]=True
par=np.arange(n)
def find(x):
    while par[x]!=x: par[x]=par[par[x]]; x=par[x]
    return x
for a,b in ed.tolist():
    ra,rb=find(a),find(b)
    if ra!=rb: par[ra]=rb
isl=np.array([find(i) for i in range(n)]); _,isl=np.unique(isl,return_inverse=True)
key=np.round(W*1e5).astype(np.int64); _,gid=np.unique(key,axis=0,return_inverse=True); gid=gid.ravel(); G=gid.max()+1
inbox=(Wmm[:,0]>0.0)&(Wmm[:,0]<100)&(Wmm[:,1]>-125)&(Wmm[:,1]<-15)&(Wmm[:,2]>1455)&(Wmm[:,2]<1670)
L=(Wmm[:,0]>3)&(Wmm[:,0]<85)&(Wmm[:,2]>1500)&(Wmm[:,2]<1625)
mg=np.where(s0&s1&L)[0]; eyeL=(s1&(Wmm[:,0]>0)&(Wmm[:,2]>1500))
sheet_i=[i for i in set(isl[L].tolist()) if (isl==i).sum()==360][0]; sheetv=(isl==sheet_i)

# ---- seam welding by tolerance: boundary vertices of DIFFERENT skin pieces (slot0 only, normals agreeing) closer than SEAMTOL mm are treated as one seam point (equal displacement)
loop_e=np.empty(len(me.loops),np.int32); me.loops.foreach_get("edge_index",loop_e); ecount=np.bincount(loop_e,minlength=len(me.edges))
bnd=np.zeros(n,bool); be=np.where(ecount==1)[0]; bnd[ed[be].ravel()]=True
pn=np.cross(Wmm[tri[:,1]]-Wmm[tri[:,0]],Wmm[tri[:,2]]-Wmm[tri[:,0]]); vn=np.zeros((n,3))
for k in range(3): np.add.at(vn,tri[:,k],pn)
vn/=np.linalg.norm(vn,axis=1)[:,None]+1e-20
cand=np.where(bnd&s0&~s1&(Wmm[:,0]>0)&(Wmm[:,0]<100)&(Wmm[:,1]>-125)&(Wmm[:,1]<-15)&(Wmm[:,2]>1455)&(Wmm[:,2]<1670))[0]
cell=lambda p:tuple((p/max(SEAMTOL,1e-3)).astype(int)); H=defaultdict(list)
for v in cand: H[cell(Wmm[v])].append(v)
import itertools
best={}
for v in cand:
    c=cell(Wmm[v])
    for d in itertools.product((-1,0,1),repeat=3):
        for u in H.get((c[0]+d[0],c[1]+d[1],c[2]+d[2]),()):
            if u==v or isl[u]==isl[v] or gid[u]==gid[v]: continue
            dd=float(np.linalg.norm(Wmm[u]-Wmm[v]))
            if dd<=SEAMTOL and vn[u]@vn[v]>0.3 and (v not in best or dd<best[v][0]): best[v]=(dd,u)
pairs=[(v,u) for v,(dd,u) in best.items() if best.get(u,(9,-1))[1]==v and v<u]      # mutual nearest only
par2=np.arange(G)
def f2(x):
    while par2[x]!=x: par2[x]=par2[par2[x]]; x=par2[x]
    return x
for v,u in pairs:
    a,b=f2(gid[v]),f2(gid[u])
    if a!=b: par2[a]=b
gid=np.array([f2(g) for g in range(G)])[gid]; _,gid=np.unique(gid,return_inverse=True); gid=gid.ravel(); G=gid.max()+1
print("seam pairs welded (mutual nearest, <=%.2f mm, different pieces):"%SEAMTOL,len(pairs))
# ---- groups
Mg=np.zeros(G,bool); Mg[gid[mg]]=True
Pg=np.zeros(G,bool); Pg[gid[np.where(eyeL)[0]]]=True; Pg&=~Mg
Sg=np.zeros(G,bool); Sg[gid[sheetv]]=True; Sg&=~Mg&~Pg
# ---- closure curve from the margin's own geometry
xm=Wmm[mg,0]; mid0=1544+(xm-18)*(2/47); up=Wmm[mg,2]>mid0
cu=np.polyfit(xm[up],Wmm[mg,2][up],3); cl=np.polyfit(xm[~up],Wmm[mg,2][~up],3); cy=np.polyfit(xm,Wmm[mg,1],3)
x0,x1=float(xm.min()),float(xm.max()); st=np.linspace(x0,x1,7)
zu_s=np.polyval(cu,st); zl_s=np.polyval(cl,st); gap=np.maximum(zu_s-zl_s,0)
# corners meet: force the two margin curves to coincide at the corners
gap[0]=0; gap[-1]=0
zc_s=zl_s+FR*gap; cc=np.polyfit(st,zc_s,4)
Cz=lambda x:np.polyval(cc,x); Cy=lambda x:np.polyval(cy,x)
ctrl=dict(stations_x_mm=[round(float(v),1) for v in st],upper_margin_z=[round(float(v),1) for v in zu_s],lower_margin_z=[round(float(v),1) for v in zl_s],closure_z=[round(float(v),1) for v in zc_s],closure_fraction=FR)
print("curve",ctrl)
# ---- targets per margin vertex (world mm delta)
tgt=np.zeros((n,3)); isup=np.zeros(n,bool)
for v in mg:
    x,y,z=Wmm[v]; u=z>(np.polyval(cu,x)+np.polyval(cl,x))/2; isup[v]=u
    yt=Cy(x)+(UPY if u else -UPY); tgt[v]=(0,yt-y,Cz(x)-z-(OVL if u else 0.0))
# a welded group's target = mean of its margin members' targets (they sit at one position => identical x; y/z differ only through y)
gt=np.zeros((G,3)); gc=np.zeros(G)
for v in mg: gt[gid[v]]+=tgt[v]; gc[gid[v]]+=1
gt[gc>0]/=gc[gc>0][:,None]
# ---- welded surface graph inside the box
ga,gb=gid[ed[:,0]],gid[ed[:,1]]; ok=(ga!=gb)&inbox[ed[:,0]]&inbox[ed[:,1]]; ga,gb=ga[ok],gb[ok]
pr=np.unique(np.sort(np.stack([ga,gb],1),1),axis=0); ga,gb=pr[:,0],pr[:,1]
gpos=np.zeros((G,3)); gpos[gid]=Wmm; Le=np.linalg.norm(gpos[ga]-gpos[gb],axis=1); we=1.0/np.maximum(Le,0.2)
nodes=np.unique(np.concatenate([ga,gb])); idx=-np.ones(G,np.int64); idx[nodes]=np.arange(len(nodes)); N=len(nodes)
ia,ib=idx[ga],idx[gb]; rows=np.concatenate([ia,ib]); cols=np.concatenate([ib,ia]); wv=np.concatenate([we,we]); deg=np.bincount(rows,weights=wv,minlength=N)
def S(x): return np.bincount(rows,weights=wv*x[cols],minlength=N)
def Lop(x): return x-S(x)/deg
def LTop(z): return z-S(z/deg)
# ---- geodesic region (not through patch/sheet)
adj=defaultdict(list)
for a,b,l in zip(ia.tolist(),ib.tolist(),Le.tolist()): adj[a].append((b,l)); adj[b].append((a,l))
blocked=np.zeros(N,bool); blocked[idx[np.where(Pg|Sg)[0]][idx[np.where(Pg|Sg)[0]]>=0]]=True
dist=np.full(N,np.inf); h=[]
for g in np.where(Mg)[0]:
    if idx[g]>=0: dist[idx[g]]=0; h.append((0.0,int(idx[g])))
heapq.heapify(h)
while h:
    d_,a=heapq.heappop(h)
    if d_>dist[a] or d_>RG+10: continue
    for b,l in adj[a]:
        if blocked[b]: continue
        if d_+l<dist[b]: dist[b]=d_+l; heapq.heappush(h,(d_+l,b))
fixed=np.ones(N,bool); free=(dist<RG)&~blocked&~Mg[nodes]; fixed[free]=False
xc=np.zeros((N,3))
for g in np.where(Mg)[0]:
    if idx[g]>=0: xc[idx[g]]=gt[g]
# sheet: variant follow = tied to the upper-margin closure displacement at the same x (interpolated), else fixed at 0
if SHEET=="follow":
    um=mg[isup[mg]]; order=np.argsort(Wmm[um,0]); ux=Wmm[um,0][order]; uz=tgt[um,2][order]; uy=tgt[um,1][order]
    for g in np.where(Sg)[0]:
        if idx[g]>=0: xc[idx[g]]=(0,np.interp(gpos[g,0],ux,uy),np.interp(gpos[g,0],ux,uz))

if METHOD=="tps":
    # spatial thin-plate (3D biharmonic RBF, U(r)=r + affine) displacement field: independent of mesh connectivity, so separate skin pieces / layers move consistently
    rng=np.random.RandomState(7)
    allv=np.where(inbox)[0]; mgp=Wmm[mg]
    def dmin(idxs,chunk=4000):
        out=np.empty(len(idxs))
        for i in range(0,len(idxs),chunk):
            P=Wmm[idxs[i:i+chunk]]; out[i:i+chunk]=np.sqrt(((P[:,None,:]-mgp[None,:,:])**2).sum(2)).min(1)
        return out
    dm=dmin(allv)
    # control points: margin (dedupe by welded group), patch interior anchors, shell anchors, back anchors
    mgids=np.unique(gid[mg]); Pm=np.array([Wmm[mg[np.where(gid[mg]==g)[0][0]]] for g in mgids]); Vm=gt[mgids]
    pat=allv[(s1[allv])&(dm>DP)]; pat=pat[rng.permutation(len(pat))[:160]]
    shell=allv[(dm>RS)&(dm<RS+6)]; shell=shell[rng.permutation(len(shell))[:260]]
    back=allv[(Wmm[allv,1]>-46)&(dm>8)&(dm<RS+30)]; back=back[rng.permutation(len(back))[:120]]
    Pc=np.vstack([Pm,Wmm[pat],Wmm[shell],Wmm[back]]); Vc=np.vstack([Vm,np.zeros((len(pat)+len(shell)+len(back),3))])
    Nn=len(Pc); K_=np.sqrt(((Pc[:,None,:]-Pc[None,:,:])**2).sum(2)); K_[np.arange(Nn),np.arange(Nn)]+=LAM
    Pa=np.hstack([np.ones((Nn,1)),Pc]); M_=np.zeros((Nn+4,Nn+4)); M_[:Nn,:Nn]=K_; M_[:Nn,Nn:]=Pa; M_[Nn:,:Nn]=Pa.T
    sol=np.linalg.solve(M_,np.vstack([Vc,np.zeros((4,3))])); wts,aff=sol[:Nn],sol[Nn:]
    def field(P):
        out=np.empty((len(P),3))
        for i in range(0,len(P),3000):
            Q=P[i:i+3000]; Kq=np.sqrt(((Q[:,None,:]-Pc[None,:,:])**2).sum(2)); out[i:i+3000]=Kq@wts+np.hstack([np.ones((len(Q),1)),Q])@aff
        return out
    Dnew=np.zeros((n,3)); sel=allv[dm<RS+6]; ds=dm[dm<RS+6]
    win=np.where(ds<=RS,1.0,1-np.clip((ds-RS)/6,0,1)); win=win*win*(3-2*win)
    Dnew[sel]=field(Wmm[sel])*win[:,None]
    fit=np.abs(field(Pm)-Vm).max(); print("TPS control points",Nn,"margin",len(Pm),"patch",len(pat),"shell",len(shell),"back",len(back),"margin fit err mm",round(float(fit),4),"anchor max resid mm",round(float(np.abs(field(Wmm[np.concatenate([pat,shell,back])])).max()),4))
    np.savez_compressed(f'{BL}/{OUTN}_ctrl.npz',Pm=Pm,Vm=Vm,pat=Wmm[pat],shell=Wmm[shell],back=Wmm[back],stations=st,zu=zu_s,zl=zl_s,zc=zc_s,cc=cc,mg_up=Wmm[mg][isup[mg]],mg_lo=Wmm[mg][~isup[mg]],tgt=tgt[mg],mgv=mg)
    free=np.zeros(N,bool); its=[0]; dist=np.zeros(N)
else:
    # ---- solve  min ||L d||^2 (BIH=1) or ||grad d||^2 (BIH=0, harmonic) for free nodes, CG per component
    def solve(rhs_fixed):
        x=np.zeros(N); x[fixed]=rhs_fixed[fixed]
        def A(y):
            y=y.copy(); y[fixed]=0
            r=LTop(Lop(y)) if BIH else (deg*y-S(y))
            r[fixed]=0; return r
        b=-(LTop(Lop(x)) if BIH else (deg*x-S(x))); b[fixed]=0
        y=np.zeros(N); r=b-A(y); p=r.copy(); rs=r@r; b0=np.sqrt(b@b)+1e-18
        for it in range(4000):
            Ap=A(p); a=rs/(p@Ap+1e-30); y+=a*p; r-=a*Ap; rn=r@r
            if np.sqrt(rn)<1e-8*b0: break
            p=r+(rn/rs)*p; rs=rn
        x+=y; return x,it
    Dn_g=np.zeros((N,3)); its=[]
    for c in range(3): Dn_g[:,c],it=solve(xc[:,c]); its.append(it)
    print("CG iters",its,"nodes",N,"free",int(free.sum()),"margin groups",int(Mg.sum()),"patch fixed",int((Pg[nodes]).sum()))
    Dnew=np.zeros((n,3)); m=inbox&(idx[gid]>=0); Dnew[m]=Dn_g[idx[gid[m]]]
    Dnew[sheetv&(SHEET!="follow")]=0
    # patch verts (non-margin) fixed zero (already: xc=0 and fixed). Everything outside region 0.

leftv=Wmm[:,0]>0
np.savez_compressed(f"{BL}/{OUTN}_D.npz",Dnew=Dnew.astype(np.float32),free=free,dist=dist)
# ---- new keys: only Blink_L (x>0 verts) and Blink; right eye / other keys untouched
cl_=(Dnew/1000)@Mw                       # world mm -> local
keep=(~leftv)|((np.linalg.norm(Dnew,axis=1)<1e-9)&(np.linalg.norm(DLo,axis=1)<0.001))      # untouched / float-noise vertices stay bit-identical
Kn=dict(K0); Kn["Blink_L"]=np.where(keep[:,None],K0["Blink_L"],K0["Basis"]+cl_).astype(np.float32)
Kn["Blink"]=K0["Blink"]+(Kn["Blink_L"]-K0["Blink_L"])      # delta-add only: untouched vertices stay bit-identical, Blink-(L+R) residual stays at the old float level
for k in ("Blink","Blink_L"): KB[k].data.foreach_set("co",Kn[k].ravel())
me.update(); bpy.ops.wm.save_as_mainfile(filepath=f"{BL}/Suiyue_{OUTN}.blend")
np.savez_compressed(f"{OUT}/{OUTN}_patch.npz",Blink_L_delta_local=(Kn["Blink_L"]-B)[leftv&(np.abs(Kn["Blink_L"]-K0["Blink_L"]).max(1)>0)],indices=np.where(leftv&(np.abs(Kn["Blink_L"]-K0["Blink_L"]).max(1)>0))[0].astype(np.int32),base_fbx_sha256=sha,F=FR,RG=RG,SHEET=SHEET)
rep=dict(params=dict(F=FR,RG=RG,SHEET=SHEET,UPY=UPY,BIH=BIH),curve=ctrl,margin_verts=int(len(mg)),upper=int(isup[mg].sum()),lower=int((~isup[mg]).sum()),patch_verts=int(eyeL.sum()),sheet_verts=int(sheetv.sum()),free_groups=int(free.sum()),cg_iters=its,
 target_dz_upper_mm=[round(float(tgt[mg][isup[mg],2].min()),1),round(float(tgt[mg][isup[mg],2].max()),1)],target_dz_lower_mm=[round(float(tgt[mg][~isup[mg],2].min()),1),round(float(tgt[mg][~isup[mg],2].max()),1)],
 max_new_move_mm=round(float(np.linalg.norm(Dnew,axis=1).max()),2),moved_gt0p1=int((np.linalg.norm(Dnew,axis=1)>0.1).sum()),old_moved_gt0p1_left=int(((np.linalg.norm(DLo,axis=1)>0.1)&leftv).sum()))
json.dump(rep,open(f"{OUT}/{OUTN}_report.json","w"),indent=1,default=float); print("REP",json.dumps(rep,default=float)); print("SAVED",OUTN)
if int(os.environ.get("DBG",0)):
    mv=np.linalg.norm(Dnew,axis=1); top=np.argsort(-mv)[:8]
    for v in top: print("DBG",v,np.round(Wmm[v],1),np.round(Dnew[v],1),"gid margin",bool(Mg[gid[v]]),"patch",bool(Pg[gid[v]]),"sheet",bool(sheetv[v]),"s1",bool(s1[v]))
    print("DBG tgt max abs",np.abs(tgt[mg]).max(0))
