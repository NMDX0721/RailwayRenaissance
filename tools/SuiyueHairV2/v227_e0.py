import sys; sys.path.insert(0,"D:/Unity Project/RailwayRenaissance/Library/HairV2")
import numpy as np, json
from common import *
OUT_="D:/Unity Project/RailwayRenaissance/Library/HairV2/"
body,hair=load(); bpy.data.objects.remove(hair,do_unlink=True)
me=body.data; Bw=np.array(body.matrix_world); n=len(me.vertices)
def arr(kb):
    a=np.empty(n*3,np.float32); kb.data.foreach_get("co",a); a=a.reshape(n,3)
    return (a@Bw[:3,:3].T)+Bw[:3,3]
KB=me.shape_keys.key_blocks
print("E0 keys",[(k.name,k.relative_key.name,round(k.slider_min,2),round(k.slider_max,2),k.mute) for k in KB][:30])
base=arr(KB[0]); W=base
names=["Blink","Blink_L","Blink_R"]
# island labels
bm=bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table()
isl=-np.ones(n,int); ni=0
for v in bm.verts:
    if isl[v.index]>=0: continue
    st=[v]; isl[v.index]=ni
    while st:
        x=st.pop()
        for e in x.link_edges:
            o=e.other_vert(x)
            if isl[o.index]<0: isl[o.index]=ni; st.append(o)
    ni+=1
print("E0 islands",ni,[int((isl==i).sum()) for i in range(min(ni,8))])
def zone(p):
    x,y,z=p; ax=abs(x)
    if 1.545<z<1.64 and -0.085<y<-0.035 and 0.015<ax<0.075: return "eye/eyelid"
    if ax>0.078 and 0<y<0.06 and 1.47<z<1.56: return "ear"
    if ax>0.06 and -0.02<y<0.09 and 1.56<=z<1.60: return "above-ear"
    if ax>0.05 and -0.05<y<=0 and 1.50<z<1.62: return "temple"
    if ax>0.04 and -0.08<y<0.0 and 1.40<z<1.50: return "cheek"
    return "other"
R={}
for nm in names:
    k=KB[nm]; rel=arr(k.relative_key); d=arr(k)-rel; m=np.linalg.norm(d,axis=1)*1000
    side=lambda msk: ("x<0(char right)" if (W[msk,0]<0).sum()>=(W[msk,0]>0).sum() else "x>0(char left)")
    aff=m>0.05; zones={}
    for i in np.where(aff)[0]:
        z=zone(W[i]); s="x<0" if W[i,0]<0 else "x>0"; zones.setdefault(f"{z}|{s}",[]).append(i)
    zs={kk:dict(verts=len(v),max_mm=round(float(m[v].max()),3),mean_mm=round(float(m[v].mean()),3)) for kk,v in zones.items()}
    top=np.argsort(-m)[:8]
    R[nm]=dict(relative=k.relative_key.name,affected_gt0p05mm=int(aff.sum()),max_mm=round(float(m.max()),3),hist={"0.05-0.5":int(((m>0.05)&(m<=0.5)).sum()),"0.5-2":int(((m>0.5)&(m<=2)).sum()),"2-5":int(((m>2)&(m<=5)).sum()),">5":int((m>5).sum())},
        zones=zs,top=[dict(i=int(i),pos=[round(float(c),4) for c in W[i]],delta_mm=[round(float(c)*1000,2) for c in d[i]],mag=round(float(m[i]),2),zone=zone(W[i]),island=int(isl[i])) for i in top])
    # closing direction: mean delta of eyelid-zone verts per side
    for s,sg in (("x<0",-1),("x>0",1)):
        sel=[i for i in np.where(m>0.3)[0] if zone(W[i])=="eye/eyelid" and W[i,0]*sg>0]
        if sel: R[nm]["lid_"+s]=dict(verts=len(sel),mean_delta_mm=[round(float(c)*1000,2) for c in d[sel].mean(0)],max_mm=round(float(m[sel].max()),2))
    # outside eye zone
    far=[i for i in np.where(m>0.05)[0] if zone(W[i])!="eye/eyelid"]
    R[nm]["non_eye_affected"]=len(far); R[nm]["non_eye_max_mm"]=round(float(m[far].max()),3) if far else 0
    print("E0",nm,json.dumps({k2:v2 for k2,v2 in R[nm].items() if k2!="top"}))
    print("E0TOP",nm,json.dumps(R[nm]["top"][:5]))
    R[nm]["_m"]=m
json.dump({k:{a:b for a,b in v.items() if a!="_m"} for k,v in R.items()},open(OUT_+"v227_blink_stats.json","w"),indent=1)
np.save(OUT_+"v227_m_Blink.npy",R["Blink"]["_m"])
# --- locate non-eye affected verts (Blink) by island ---
m=R["Blink"]["_m"]; from collections import defaultdict
G=defaultdict(list)
for i in np.where(m>0.3)[0]: G[(zone(W[i]),int(isl[i]))].append(i)
rows=[]
for (z,il),v in G.items():
    if z=="eye/eyelid": continue
    P=W[v]; rows.append((z,il,len(v),int((isl==il).sum()),[round(float(c),3) for c in P.min(0)],[round(float(c),3) for c in P.max(0)],round(float(m[v].max()),2)))
rows.sort(key=lambda r:-r[2])
for r in rows[:14]: print("E0LOC",r)
ab=[i for i in np.where(m>0.3)[0] if zone(W[i])=="above-ear"]
for i in ab: print("E0ABOVE",i,[round(float(c),4) for c in W[i]],round(float(m[i]),2),"island",int(isl[i]),"size",int((isl==isl[i]).sum()))
# island 589 / 42 geometry (what are they)
for il in (589,42,48):
    P=W[isl==il]; print("E0ISL",il,int((isl==il).sum()),[round(float(c),3) for c in P.min(0)],[round(float(c),3) for c in P.max(0)])
# vertices in ear box affected by ANY key
for nm in [k.name for k in KB][1:]:
    d=np.linalg.norm(arr(KB[nm])-arr(KB[nm].relative_key),axis=1)*1000
    ebox=np.array([zone(p) in("ear","above-ear") for p in W]); a=np.where(ebox&(d>0.05))[0]
    if len(a): print("E0EARKEY",nm,len(a),round(float(d[a].max()),2))
