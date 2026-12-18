"""E0.4-B3: classify closure-line intersections / folds of A (official), B (E0.2-B), C (E0.4-B2-A) at Blink 0.90/0.95/1.00, using the
Unity-import-equivalent deltas (BlendShape deltas < 1 mm are dropped by the Unity FBX importer, see SuiyueB3Verify.ImportThreshold).
Read-only. Output: tools/SuiyueHairV2/e04d/classify.json and Library/HairV2/E04D/classes.npz (triangles in Blender local metres for the Unity overlay)."""
import sys,os,json,hashlib; sys.path.insert(0,"D:/Unity Project/RailwayRenaissance/Library/HairV2")
import numpy as np,bpy
from mathutils.bvhtree import BVHTree
from mathutils import Vector
ROOT="D:/Unity Project/RailwayRenaissance"; E="/Library/HairV2/E04D"; OUT=ROOT+"/tools/SuiyueHairV2/e04d"
ex=json.load(open(ROOT+E+"/export.json")); names=ex["names"]; N=ex["nverts"]; K=len(names)-1
B=np.fromfile(ROOT+E+"/basis.bin","<f4").reshape(N,3)
D={t:np.fromfile(ROOT+E+f"/delta_{t}.bin","<f4").reshape(K,N,3) for t in "ABC"}
iB=names.index("Blink")-1
bpy.ops.wm.open_mainfile(filepath=ROOT+"/Library/HairV2/E02B/Suiyue_E02B.blend"); ob=bpy.data.objects["Suiyue_Body"]; me=ob.data
Mw=np.array(ob.matrix_world)[:3,:3]; T=np.array(ob.matrix_world)[:3,3]
me.calc_loop_triangles(); tri=np.empty(len(me.loop_triangles)*3,np.int32); me.loop_triangles.foreach_get("vertices",tri); tri=tri.reshape(-1,3)
tp=np.empty(len(me.loop_triangles),np.int32); me.loop_triangles.foreach_get("polygon_index",tp)
pm=np.load(ROOT+"/Library/HairV2/E04C/slot_pm.npz")["pm"]; tm=pm[tp]
W=(B@Mw.T+T)*1000
key=np.round(W*100).astype(np.int64); _,gid=np.unique(key,axis=0,return_inverse=True); gid=gid.ravel()
def thr(d): d=d.copy(); d[np.linalg.norm(d,axis=1)<1e-3]=0; return d     # 1 mm
# region of interest: left eye window + margin
sel=((W[tri][:,:,0]>-2)&(W[tri][:,:,0]<95)&(W[tri][:,:,2]>1455)&(W[tri][:,:,2]<1650)&(W[tri][:,:,1]<-15)).all(1)
ids=np.where(sel)[0]; trR=tri[ids]
occ=np.where(((W[tri][:,:,0]>-6)&(W[tri][:,:,0]<115)&(W[tri][:,:,2]>1430)&(W[tri][:,:,2]<1660)&(W[tri][:,:,1]<-10)).all(1))[0]; trO=tri[occ]
Y=lambda d: np.array(d)@Mw                              # world direction -> local
c45,s45=np.cos(np.radians(45)),np.sin(np.radians(45)); c80,s80=np.cos(np.radians(80)),np.sin(np.radians(80))
DIRS={"front":Y((0,-1,0)),"left45":Y((s45,-c45,0)),"right45":Y((-s45,-c45,0)),"left80":Y((s80,-c80,0))}
def normals(P,tr):
    nr=np.cross(P[tr[:,1]]-P[tr[:,0]],P[tr[:,2]]-P[tr[:,0]]); return nr
def flips(P0,P1):
    n0=normals(P0,trR); n1=normals(P1,trR); A0=np.linalg.norm(n0,axis=1)
    def ld(nrm):
        vn=np.zeros((N,3))
        for k in range(3): np.add.at(vn,trR[:,k],nrm)
        s=np.zeros(len(trR))
        for k in range(3):
            o=vn[trR[:,k]]-nrm; s+=(o/(np.linalg.norm(o,axis=1)+1e-18)[:,None]*nrm).sum(1)/(np.linalg.norm(nrm,axis=1)+1e-18)
        return s/3
    return (ld(n0)>0)&(ld(n1)<0)&(A0>1e-12)
def plane_pen(P,ta,tb):
    # penetration depth of the pair: min over the two triangles of max |distance| of its vertices to the other's plane (only verts on the 'wrong' side)
    def d(t1,t2):
        a,b,c=P[t2]; nn=np.cross(b-a,c-a); nn=nn/(np.linalg.norm(nn)+1e-18); return np.abs((P[t1]-a)@nn).max()
    return min(d(ta,tb),d(tb,ta))*1000
def classify(P):
    bv=BVHTree.FromPolygons([tuple(p) for p in P.tolist()],[tuple(x) for x in trR.tolist()],epsilon=0.0)
    bo=BVHTree.FromPolygons([tuple(p) for p in P.tolist()],[tuple(x) for x in trO.tolist()],epsilon=0.0)
    nrm=normals(P,trR); nrm=nrm/(np.linalg.norm(nrm,axis=1)[:,None]+1e-18); cen=P[trR].mean(1)
    vis={}
    for nmd,dv in DIRS.items():
        v=np.zeros(len(trR),bool)
        for i in range(len(trR)):
            if nrm[i]@dv<=0: continue
            v[i]=bo.ray_cast(Vector(cen[i]+dv*2e-5),Vector(dv),1.0)[0] is None
        vis[nmd]=v
    anyvis=np.zeros(len(trR),bool)
    for v in vis.values(): anyvis|=v
    pairs=[]
    for a,b in bv.overlap(bv):
        if a>=b or set(gid[trR[a]].tolist())&set(gid[trR[b]].tolist()): continue
        pairs.append((a,b,plane_pen(P,trR[a],trR[b])))
    return vis,anyvis,pairs
res={}; store={}
for var in "ABC":
    Dl=thr(D[var][iB]); L=(B[:,0]>-1)       # all verts; threshold applied to every key vertex
    for t in (0.0,0.9,0.95,1.0):
        P=B+t*Dl; P0=B
        fl=flips(P0,P) if t>0 else np.zeros(len(trR),bool)
        vis,anyvis,pairs=classify(P)
        cls=np.full(len(trR),-1,np.int8); pr=np.zeros(len(trR),np.float32); cnt={"contact":0,"hidden_overlap":0,"visible_skin":0,"eye_disc_exposed":0,"fold_flip":int(fl.sum())}
        order={"contact":0,"hidden_overlap":1,"visible_skin":2,"eye_disc_exposed":3,"fold":4}
        pairlist=[]
        for a,b,pen in pairs:
            va,vb=anyvis[a],anyvis[b]; ma,mb=tm[ids[a]],tm[ids[b]]
            if pen<0.15: c="contact"
            elif not(va or vb): c="hidden_overlap"
            elif (va and ma==1) or (vb and mb==1): c="eye_disc_exposed"
            else: c="visible_skin"
            cnt[c]+=1; pairlist.append(c)
            for x in (a,b):
                if order[c]>cls[x]: cls[x]=order[c]; pr[x]=pen
        for i in np.where(fl)[0]:
            if 4>cls[i]: cls[i]=4
        # eye-disc (slot1) triangles visible from the front: exposed eye area
        s1v=np.where((tm[ids]==1)&vis["front"])[0]; A=np.linalg.norm(normals(P,trR[s1v]),axis=1).sum()/2*1e6 if len(s1v) else 0.0
        # aperture proxy: visible eye-material area / rest (t=0 stored)
        res[f"{var}_{t}"]=dict(counts=cnt,pairs_total=len(pairs),flips=int(fl.sum()),flips_visible_front=int((fl&vis["front"]).sum()),flips_visible_any=int((fl&anyvis).sum()),
            tri_visible_any_flagged=int(((cls>=0)&anyvis).sum()),eye_disc_visible_front_tris=int(len(s1v)),eye_disc_visible_front_area_mm2=round(float(A),2),
            visible_front_flagged=int(((cls>=0)&vis["front"]).sum()),pairs_by_pen_mm={"<0.15":int(sum(1 for *_,p in pairs if p<0.15)),"0.15-0.5":int(sum(1 for *_,p in pairs if 0.15<=p<0.5)),">0.5":int(sum(1 for *_,p in pairs if p>=0.5))})
        store[f"{var}_{t}_cls"]=cls; store[f"{var}_{t}_pen"]=pr; store[f"{var}_{t}_P"]=P[trR].astype(np.float32); store[f"{var}_{t}_vis"]=np.stack([vis[k] for k in DIRS]).astype(np.uint8)
        print("CLS",var,t,json.dumps(res[f"{var}_{t}"]["counts"]),"flip vis any",res[f"{var}_{t}"]["flips_visible_any"],"eye-disc front tris",len(s1v))
store["ids"]=ids; store["tm"]=tm[ids]; store["tri"]=trR
np.savez_compressed(ROOT+E+"/classes.npz",**store)
# new vs resolved relative to A (same triangle index): flagged = class>=0
cmp={}
for var in "BC":
    for t in (0.9,0.95,1.0):
        a=store[f"A_{t}_cls"]>=0; b=store[f"{var}_{t}_cls"]>=0; va=store[f"A_{t}_vis"].max(0)>0; vb=store[f"{var}_{t}_vis"].max(0)>0
        cmp[f"{var}_{t}"]=dict(flagged_A=int(a.sum()),flagged_var=int(b.sum()),new=int((b&~a).sum()),resolved=int((a&~b).sum()),persistent=int((a&b).sum()),new_visible=int((b&~a&vb).sum()),visible_A=int((a&va).sum()),visible_var=int((b&vb).sum()))
json.dump(dict(per_state=res,vs_A=cmp,dirs=list(DIRS)),open(OUT+"/classify.json","w"),indent=1); print("CMP",json.dumps(cmp))
