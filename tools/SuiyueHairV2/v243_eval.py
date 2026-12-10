"""EarLab E0.4-B2 evaluation (left eye, key Blink_L = what Blink does on x>0). Same region and definitions for every variant.
env: VARS="B2A_h,B2A" (names of Library/HairV2/E04C/Suiyue_<name>.blend), STEPS=21 (every 5 %), OUTN=eval
Metrics per weight: local flip, rot>90, area>3x, edge>3x, self-intersection pairs; new/resolved/persistent vs E0.2-B baseline; visible (front, camera -y) vs hidden; aperture = visible eye-material area fraction; closure gap at margins."""
import sys,os,json,hashlib; sys.path.insert(0,"D:/Unity Project/RailwayRenaissance/Library/HairV2")
import numpy as np,bpy
from collections import defaultdict
from mathutils.bvhtree import BVHTree
from mathutils import Vector
ROOT="D:/Unity Project/RailwayRenaissance"; BL=ROOT+"/Library/HairV2/E04C"; OUT=ROOT+"/tools/SuiyueHairV2/e04c"
VARS=os.environ.get("VARS","B2A_h").split(","); OUTN=os.environ.get("OUTN","eval"); NST=int(os.environ.get("STEPS",21))
ws=np.linspace(0,1,NST)
def grab(path):
    bpy.ops.wm.open_mainfile(filepath=path); ob=bpy.data.objects["Suiyue_Body"]; me=ob.data; n=len(me.vertices)
    def arr(k):
        a=np.empty(n*3,np.float32); me.shape_keys.key_blocks[k].data.foreach_get("co",a); return a.reshape(n,3).copy()
    return {k:arr(k) for k in ("Basis","Blink","Blink_L","Blink_R")},ob
K,ob=grab(BL.replace("E04C","E02B")+"/Suiyue_E02B.blend"); me=ob.data; n=len(me.vertices)
Mw=np.array(ob.matrix_world)[:3,:3]; T=np.array(ob.matrix_world)[:3,3]; B=K["Basis"]; Wmm=(B@Mw.T+T)*1000
dW=lambda Kk,k:(Kk[k]-B)@Mw.T*1000
ed=np.empty(len(me.edges)*2,np.int32); me.edges.foreach_get("vertices",ed); ed=ed.reshape(-1,2)
me.calc_loop_triangles(); tri=np.empty(len(me.loop_triangles)*3,np.int32); me.loop_triangles.foreach_get("vertices",tri); tri=tri.reshape(-1,3)
tp=np.empty(len(me.loop_triangles),np.int32); me.loop_triangles.foreach_get("polygon_index",tp)
pm=np.load(BL+"/slot_pm.npz")["pm"]; tm=pm[tp]
key=np.round(Wmm*100).astype(np.int64); _,gid=np.unique(key,axis=0,return_inverse=True); gid=gid.ravel()
DL0=dW(K,"Blink_L")
D={"base":DL0}
for v in VARS:
    Kv,_=grab(f"{BL}/Suiyue_{v}.blend"); D[v]=dW(Kv,"Blink_L")
bpy.ops.wm.open_mainfile(filepath=BL.replace("E04C","E02B")+"/Suiyue_E02B.blend")
# region: faces touching any vertex that moves in any variant, plus the eye-material faces, plus 2 rings
mv=np.zeros(n,bool)
for k,v in D.items(): mv|=(np.linalg.norm(v,axis=1)>0.05)&(Wmm[:,0]>0)
s1=np.zeros(n,bool); s1[tri[tm==1].ravel()]=True; s1&=(Wmm[:,0]>0)
mv|=s1
nb=[[] for _ in range(n)]
for a,b in ed.tolist(): nb[a].append(b); nb[b].append(a)
reg=mv.copy()
for _ in range(2):
    nz=np.where(reg)[0]; add=[u for v in nz for u in nb[v]]; reg[add]=True
ids=np.where(reg[tri].any(1)&(Wmm[tri][:,:,0].min(1)>-2))[0]; trR=tri[ids]; tmR=tm[ids]
# visibility occluder set: all faces in a wide box around the left eye
occ=np.where(((Wmm[tri][:,:,0]>-5)&(Wmm[tri][:,:,0]<110)&(Wmm[tri][:,:,2]>1480)&(Wmm[tri][:,:,2]<1640)&(Wmm[tri][:,:,1]<-20)).all(1))[0]
trO=tri[occ]
def faceinfo(P0,P1,tr):
    def geom(P):
        a=P[tr[:,1]]-P[tr[:,0]]; b=P[tr[:,2]]-P[tr[:,0]]; c=P[tr[:,2]]-P[tr[:,1]]; nrm=np.cross(a,b); A=np.linalg.norm(nrm,axis=1)/2
        return nrm,A
    n0,A0=geom(P0); n1,A1=geom(P1); ok=A0>1e-6
    def ld(nrm):
        vn=np.zeros((n,3))
        for k in range(3): np.add.at(vn,tr[:,k],nrm)
        s=np.zeros(len(tr))
        for k in range(3):
            o=vn[tr[:,k]]-nrm; s+=(o/(np.linalg.norm(o,axis=1)+1e-18)[:,None]*nrm).sum(1)/(np.linalg.norm(nrm,axis=1)+1e-18)
        return s/3
    d0=ld(n0); d1=ld(n1); cosang=(n0*n1).sum(1)/(np.linalg.norm(n0,axis=1)*np.linalg.norm(n1,axis=1)+1e-18)
    # surface rotation of the whole region is also reported: median normal turn of 'ok' faces; flip needs relative reversal (d0>0,d1<0), rot90 is absolute
    return dict(ratio=A1/np.maximum(A0,1e-9),flip=(d0>0)&(d1<0)&ok,rot90=(cosang<0)&ok,ok=ok,n1=n1,A1=A1,A0=A0)
def state(Dx,t):
    P1=Wmm+t*Dx; P0=Wmm
    fi=faceinfo(P0,P1,trR)
    E=np.unique(np.sort(np.vstack([trR[:,[0,1]],trR[:,[1,2]],trR[:,[2,0]]]),1),axis=0)
    L0=np.linalg.norm(P0[E[:,0]]-P0[E[:,1]],axis=1); L1=np.linalg.norm(P1[E[:,0]]-P1[E[:,1]],axis=1)
    st=np.where((L0>0.05)&(L1/np.maximum(L0,1e-9)>3))[0]
    bv=BVHTree.FromPolygons([tuple(p) for p in P1.tolist()],[tuple(t_) for t_ in trR.tolist()],epsilon=0.0); ix=set()
    for a,b in bv.overlap(bv):
        if a>=b: continue
        if set(gid[trR[a]].tolist())&set(gid[trR[b]].tolist()): continue
        ix.add((int(ids[a]),int(ids[b])))
    # visibility from the front (-y) of every region face: occluded if a ray from its centroid toward -y hits an occluder face other than itself
    bo=BVHTree.FromPolygons([tuple(p) for p in P1.tolist()],[tuple(t_) for t_ in trO.tolist()],epsilon=0.0)
    cen=P1[trR].mean(1); vis=np.zeros(len(trR),bool)
    nn=fi["n1"]; nl=np.linalg.norm(nn,axis=1)+1e-18
    for i in range(len(trR)):
        o=Vector(cen[i]+np.array([0,-0.02,0])); h=bo.ray_cast(o,Vector((0,-1,0)),200.0)
        vis[i]=h[0] is None
    front=(-nn[:,1]/nl)>0     # normal toward the camera
    return dict(flip=set(ids[np.where(fi["flip"])[0]].tolist()),rot90=set(ids[np.where(fi["rot90"])[0]].tolist()),area3=set(ids[np.where((fi["ratio"]>3)&fi["ok"])[0]].tolist()),
      edge3=set(map(tuple,E[st].tolist())),ix=ix,visible=set(ids[np.where(vis&front)[0]].tolist()),vis_all=set(ids[np.where(vis)[0]].tolist()),
      aperture=float(fi["A1"][(tmR==1)&vis&front].sum()/max(fi["A0"][tmR==1].sum(),1e-9)),eye_faces_visible=int(((tmR==1)&vis&front).sum()),eye_faces=int((tmR==1).sum()))
S={}
for name,Dx in D.items():
    S[name]=[state(Dx,float(t)) for t in ws]; print("state done",name,flush=True)
rows={}
for name in D:
    if name=="base": continue
    rr=[]
    for i,t in enumerate(ws):
        a,b=S["base"][i],S[name][i]; r=dict(t=round(float(t),2))
        for m in ("flip","rot90","area3","edge3","ix"):
            A_,B_=a[m],b[m]; vA=A_ if m=="edge3" else A_;
            if m in("flip","rot90","area3"):
                nv=B_-A_; r[m]=dict(before=len(A_),after=len(B_),new=len(nv),resolved=len(A_-B_),persistent=len(A_&B_),new_visible=len(nv&b["visible"]),after_visible=len(B_&b["visible"]),before_visible=len(A_&a["visible"]))
            elif m=="ix":
                nv=B_-A_; r[m]=dict(before=len(A_),after=len(B_),new=len(nv),resolved=len(A_-B_),persistent=len(A_&B_),new_visible=len([p for p in nv if p[0] in b["visible"] or p[1] in b["visible"]]),after_visible=len([p for p in B_ if p[0] in b["visible"] or p[1] in b["visible"]]),before_visible=len([p for p in A_ if p[0] in a["visible"] or p[1] in a["visible"]]))
            else: r[m]=dict(before=len(A_),after=len(B_),new=len(B_-A_),resolved=len(A_-B_),persistent=len(A_&B_))
        r["aperture_base"]=round(a["aperture"],3); r["aperture_after"]=round(b["aperture"],3); r["eye_faces_visible_base"]=a["eye_faces_visible"]; r["eye_faces_visible_after"]=b["eye_faces_visible"]
        rr.append(r)
    rows[name]=rr
# closure gap at the margin (rest-defined margin loop, left): per x-bin upper-lower gap and y offset at t=1, base vs variant
s0=np.zeros(n,bool); s0[tri[tm==0].ravel()]=True
mg=np.where(s0&s1&(Wmm[:,0]>3)&(Wmm[:,2]>1500)&(Wmm[:,2]<1625))[0]
mid=np.polyval(np.polyfit(Wmm[mg,0],Wmm[mg,2],1),Wmm[mg,0]); upm=Wmm[mg,2]>mid
gaps={}
for name,Dx in D.items():
    P=Wmm+Dx; out=[]; xs=np.linspace(Wmm[mg,0].min(),Wmm[mg,0].max(),9)
    for a_,b_ in zip(xs[:-1],xs[1:]):
        sel=(Wmm[mg,0]>=a_)&(Wmm[mg,0]<b_); u=mg[sel&upm]; l=mg[sel&~upm]
        if len(u) and len(l): out.append(dict(x=round(float((a_+b_)/2),1),gap_z_mm=round(float(P[u,2].mean()-P[l,2].mean()),2),rest_gap_z_mm=round(float(Wmm[u,2].mean()-Wmm[l,2].mean()),2),dy_mm=round(float(P[u,1].mean()-P[l,1].mean()),2)))
    gaps[name]=out
ap={name:[round(S[name][i]["aperture"],3) for i in range(len(ws))] for name in D}
json.dump(dict(weights=[round(float(t),2) for t in ws],region_faces=int(len(ids)),rows=rows,gaps_t1=gaps,aperture=ap),open(f"{OUT}/{OUTN}.json","w"),indent=1,default=float)
print("APERTURE",json.dumps(ap))
for name in rows:
    print("VAR",name)
    for r in rows[name]:
        if r["t"] in (0.25,0.5,0.75,1.0): print(" t",r["t"],"flip",r["flip"]["before"],"->",r["flip"]["after"],"n/r",r["flip"]["new"],r["flip"]["resolved"],"vis_after",r["flip"]["after_visible"],"| rot90",r["rot90"]["after"],"| area3",r["area3"]["before"],"->",r["area3"]["after"],"| edge3",r["edge3"]["before"],"->",r["edge3"]["after"],"| ix",r["ix"]["before"],"->",r["ix"]["after"],"n/r",r["ix"]["new"],r["ix"]["resolved"],"vis_after",r["ix"]["after_visible"])
print("GAPS",json.dumps(gaps))
