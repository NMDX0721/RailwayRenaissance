"""EarLab E0.4-B2: combo regression, cross-section segments, integrity report for the chosen variant (default B2A_t2). Read-only on all blends.
Outputs tools/SuiyueHairV2/e04c/combo_integrity.json and Library/HairV2/E04C/sections.npz"""
import sys,os,json,hashlib; sys.path.insert(0,"D:/Unity Project/RailwayRenaissance/Library/HairV2")
import numpy as np,bpy
from mathutils.bvhtree import BVHTree
from mathutils import Vector
ROOT="D:/Unity Project/RailwayRenaissance"; BL=ROOT+"/Library/HairV2"; OUT=ROOT+"/tools/SuiyueHairV2/e04c"; V=os.environ.get("VAR","B2A_t2")
sha=hashlib.sha256(open(ROOT+"/Assets/Models/Characters/Suiyue/Suiyue_Meshy_Base.fbx","rb").read()).hexdigest(); assert sha=="a2a0fcefb6a5e9051ee27291081dcb82bbbd0a7148cfccfce3be7ac0293554b1"
KEYS=("Basis","Blink","Blink_L","Blink_R","Eye_Smile","Eye_Wide","Mouth_A")
def grab(path):
    bpy.ops.wm.open_mainfile(filepath=path); ob=bpy.data.objects["Suiyue_Body"]; me=ob.data; n=len(me.vertices); kb=me.shape_keys.key_blocks
    def arr(k):
        a=np.empty(n*3,np.float32); kb[k].data.foreach_get("co",a); return a.reshape(n,3).copy()
    allk={k.name:arr(k.name) for k in kb}
    return allk,ob
KB0,ob=grab(BL+"/E02B/Suiyue_E02B.blend"); me=ob.data; n=len(me.vertices)
Mw=np.array(ob.matrix_world)[:3,:3]; T=np.array(ob.matrix_world)[:3,3]; B=KB0["Basis"]; Wmm=(B@Mw.T+T)*1000
ed=np.empty(len(me.edges)*2,np.int32); me.edges.foreach_get("vertices",ed); ed=ed.reshape(-1,2)
me.calc_loop_triangles(); tri=np.empty(len(me.loop_triangles)*3,np.int32); me.loop_triangles.foreach_get("vertices",tri); tri=tri.reshape(-1,3)
tp=np.empty(len(me.loop_triangles),np.int32); me.loop_triangles.foreach_get("polygon_index",tp)
pm=np.load(BL+"/E04C/slot_pm.npz")["pm"]; tm=pm[tp]
key=np.round(Wmm*100).astype(np.int64); _,gid=np.unique(key,axis=0,return_inverse=True); gid=gid.ravel()
topo=dict(polys=len(me.polygons),verts=n,uv_layers=len(me.uv_layers),vertex_groups=len(ob.vertex_groups))
KB1,ob1=grab(f"{BL}/E04C/Suiyue_{V}.blend")
dW=lambda K,k:(K[k]-B)@Mw.T*1000
# ---------- integrity
changed={k:int((np.abs(KB1[k]-KB0[k]).max(1)>0).sum()) for k in KB0}
chg=np.where(np.abs(KB1["Blink_L"]-KB0["Blink_L"]).max(1)>0)[0]
lip=np.where((np.linalg.norm(KB0["Mouth_A"]-B,axis=1)*1000>1.0)&(Wmm[:,2]<1520)&(Wmm[:,2]>1440))[0]
res=np.linalg.norm((KB1["Blink"]-B)-(KB1["Blink_L"]-B)-(KB1["Blink_R"]-B),axis=1)*1000
res0=np.linalg.norm((KB0["Blink"]-B)-(KB0["Blink_L"]-B)-(KB0["Blink_R"]-B),axis=1)*1000
bl_vs_b=np.abs((KB1["Blink"]-B)-(KB1["Blink_L"]-B)-(KB1["Blink_R"]-B)).max()
integ=dict(fbx_sha256=sha,variant=V,keys_changed_vertex_counts={k:v for k,v in changed.items() if v},basis_identical=bool(np.array_equal(KB1["Basis"],KB0["Basis"])),
  Blink_L_changed_verts=int(len(chg)),Blink_L_changed_x_range_mm=[round(float(Wmm[chg,0].min()),1),round(float(Wmm[chg,0].max()),1)],Blink_L_changed_z_range_mm=[round(float(Wmm[chg,2].min()),1),round(float(Wmm[chg,2].max()),1)],
  right_eye_Blink_R_identical=bool(np.array_equal(KB1["Blink_R"],KB0["Blink_R"])),Blink_on_right_side_identical=bool(np.array_equal(KB1["Blink"][Wmm[:,0]<0],KB0["Blink"][Wmm[:,0]<0])),
  Blink_minus_L_minus_R_max_mm_before=round(float(res0.max()),6),after=round(float(res.max()),6),float_max_abs_local_units=float(bl_vs_b),
  lip_band_verts=int(len(lip)),lip_band_any_key_changed=bool(any(np.abs(KB1[k][lip]-KB0[k][lip]).max()>0 for k in KB0)),mouth_keys_identical=all(np.array_equal(KB1[k],KB0[k]) for k in KB0 if k.startswith("Mouth_")),
  other_keys_identical=all(np.array_equal(KB1[k],KB0[k]) for k in KB0 if k not in("Blink","Blink_L")),
  E02B_shared_offset_fix_still_valid="Blink_R and Mouth/Eye/Brow keys bit-identical to E0.2-B, Blink_L/Blink changed only inside the left eye window; lip band unchanged",
  topology_baseline=topo,topology_variant=dict(polys=len(ob1.data.polygons),verts=len(ob1.data.vertices),uv_layers=len(ob1.data.uv_layers),vertex_groups=len(ob1.vertex_groups)),topology_equal=bool(topo==dict(polys=len(ob1.data.polygons),verts=len(ob1.data.vertices),uv_layers=len(ob1.data.uv_layers),vertex_groups=len(ob1.vertex_groups))),
  eye_patch_changed_verts_gt0p5mm=int(((np.linalg.norm(dW(KB1,"Blink_L")-dW(KB0,"Blink_L"),axis=1)>0.5)&np.isin(np.arange(n),np.unique(tri[tm==1])) ).sum()))
# ---------- combos on the left-eye region
s1=np.zeros(n,bool); s1[tri[tm==1].ravel()]=True
mvv=(np.linalg.norm(dW(KB0,"Blink_L"),axis=1)>0.05)|(np.linalg.norm(dW(KB1,"Blink_L"),axis=1)>0.05)
reg=(mvv|s1)&(Wmm[:,0]>0)
nb=[[] for _ in range(n)]
for a,b in ed.tolist(): nb[a].append(b); nb[b].append(a)
for _ in range(2):
    nz=np.where(reg)[0]; reg[[u for v in nz for u in nb[v]]]=True
ids=np.where(reg[tri].any(1)&(Wmm[tri][:,:,0].min(1)>-2))[0]; trR=tri[ids]
occ=np.where(((Wmm[tri][:,:,0]>-5)&(Wmm[tri][:,:,0]<110)&(Wmm[tri][:,:,2]>1440)&(Wmm[tri][:,:,2]<1640)&(Wmm[tri][:,:,1]<-20)).all(1))[0]; trO=tri[occ]
def finfo(P0,P1,tr):
    def g(P):
        nr=np.cross(P[tr[:,1]]-P[tr[:,0]],P[tr[:,2]]-P[tr[:,0]]); return nr,np.linalg.norm(nr,axis=1)/2
    n0,A0=g(P0); n1,A1=g(P1); ok=A0>1e-6
    def ld(nrm):
        vn=np.zeros((n,3))
        for k in range(3): np.add.at(vn,tr[:,k],nrm)
        s=np.zeros(len(tr))
        for k in range(3):
            o=vn[tr[:,k]]-nrm; s+=(o/(np.linalg.norm(o,axis=1)+1e-18)[:,None]*nrm).sum(1)/(np.linalg.norm(nrm,axis=1)+1e-18)
        return s/3
    d0,d1=ld(n0),ld(n1); cs=(n0*n1).sum(1)/(np.linalg.norm(n0,axis=1)*np.linalg.norm(n1,axis=1)+1e-18)
    return dict(ratio=A1/np.maximum(A0,1e-9),flip=(d0>0)&(d1<0)&ok,rot=(cs<0)&ok,ok=ok,n1=n1)
def S(P1):
    fi=finfo(Wmm,P1,trR); E=np.unique(np.sort(np.vstack([trR[:,[0,1]],trR[:,[1,2]],trR[:,[2,0]]]),1),axis=0)
    L0=np.linalg.norm(Wmm[E[:,0]]-Wmm[E[:,1]],axis=1); L1=np.linalg.norm(P1[E[:,0]]-P1[E[:,1]],axis=1); st=np.where((L0>0.05)&(L1/np.maximum(L0,1e-9)>3))[0]
    bv=BVHTree.FromPolygons([tuple(p) for p in P1.tolist()],[tuple(x) for x in trR.tolist()],epsilon=0.0); ix=set()
    for a,b in bv.overlap(bv):
        if a>=b or set(gid[trR[a]].tolist())&set(gid[trR[b]].tolist()): continue
        ix.add((int(ids[a]),int(ids[b])))
    bo=BVHTree.FromPolygons([tuple(p) for p in P1.tolist()],[tuple(x) for x in trO.tolist()],epsilon=0.0); cen=P1[trR].mean(1)
    vis=np.array([bo.ray_cast(Vector(cen[i]+np.array([0,-0.02,0])),Vector((0,-1,0)),200.0)[0] is None for i in range(len(trR))])&((-fi["n1"][:,1])>0)
    vf=set(ids[np.where(vis)[0]].tolist())
    return dict(flip=set(ids[np.where(fi["flip"])[0]].tolist()),area3=set(ids[np.where((fi["ratio"]>3)&fi["ok"])[0]].tolist()),edge3=set(map(tuple,E[st].tolist())),ix=ix,vis=vf)
def pose(KB,wd):
    P=Wmm.copy()
    for k,w in wd.items(): P=P+w*dW(KB,k)
    return P
combos={"Blink+Eye_Smile":("Eye_Smile",),"Blink+Eye_Wide":("Eye_Wide",),"Blink+Mouth_A":("Mouth_A",)}
cres={}
for name,(ok_,) in combos.items():
    for w in (0.5,1.0):
        old=S(pose(KB0,{"Blink":w,ok_:1.0})); new=S(pose(KB1,{"Blink":w,ok_:1.0})); alone=S(pose(KB0,{ok_:1.0})); blink_new=S(pose(KB1,{"Blink":w}))
        r={}
        for m in ("flip","area3","edge3","ix"):
            nw=new[m]-old[m]; r[m]=dict(old=len(old[m]),new_state=len(new[m]),new=len(nw),resolved=len(old[m]-new[m]),new_and_not_in_other_alone=len(nw-alone[m]),new_and_not_in_blink_alone=len(nw-blink_new[m]),other_alone=len(alone[m]))
        r["visible_flip_new_state"]=len(new["flip"]&new["vis"]); r["visible_flip_old_state"]=len(old["flip"]&old["vis"])
        lipdiff=float(np.abs(pose(KB1,{"Blink":w,ok_:1.0})[lip]-pose(KB0,{"Blink":w,ok_:1.0})[lip]).max())
        r["lip_band_posed_max_diff_mm"]=lipdiff; cres[f"{name}@Blink{w}"]=r; print("COMBO",name,w,json.dumps({k:(v if not isinstance(v,dict) else {a:v[a] for a in("old","new_state","new","resolved")}) for k,v in r.items()}))
# ---------- cross-section segments (plane x = x0) of the posed region, rest / 50 % / 100 %, old vs new key
def sect(P,x0):
    segs=[];
    for ti,t in zip(ids,trR):
        a=P[t][:,0]-x0; sgn=a>0
        if sgn.all() or (~sgn).all(): continue
        pts=[]
        for i,j in ((0,1),(1,2),(2,0)):
            if sgn[i]!=sgn[j]:
                u=a[i]/(a[i]-a[j]); q=P[t[i]]+u*(P[t[j]]-P[t[i]]); pts.append(q[[1,2]])
        if len(pts)==2: segs.append((pts[0][0],pts[0][1],pts[1][0],pts[1][1],int(tm[ti])))
    return np.array(segs)
sec={}
for x0 in (33.0,45.0):
    for t in (0.0,0.5,1.0):
        sec[f"old_x{int(x0)}_t{int(t*100)}"]=sect(pose(KB0,{"Blink_L":t}),x0); sec[f"new_x{int(x0)}_t{int(t*100)}"]=sect(pose(KB1,{"Blink_L":t}),x0)
np.savez_compressed(BL+"/E04C/sections.npz",**sec)
json.dump(dict(integrity=integ,combos=cres),open(OUT+"/combo_integrity.json","w"),indent=1,default=float); print("INTEG",json.dumps(integ,default=float))
