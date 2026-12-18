import sys, re, collections
sys.path.insert(0,"tools/SuiyueHairV2/e12h1")
import numpy as np, lib
lib.LAB="Library/E12H2"; lib.SUB.update({6:"wall",7:"fill",8:"skirt"})
from lib import load, EC
from layers import classify
m=classify(load("H2"))
col={}
for l in open("Library/E12H2/vertex_map.tsv",encoding="utf-8").read().splitlines()[1:]:
    f=l.split("\t"); r=re.match(r"(wallFront|wallBack|skirtTop|skirtBottom)(\d+)",f[1])
    if r: col[int(f[0])]=(r.group(1),int(r.group(2)))
ids=m["ids"]; tri=m["tri"]
P={s:(v-EC)*1000 for s,v in m["states"].items()}
# ring positions
ring={"wallFront":{},"wallBack":{}}
for k,u in enumerate(ids):
    if int(u) in col and col[int(u)][0] in ring: ring[col[int(u)][0]][col[int(u)][1]]=k
M=31
F=lambda s:np.array([P[s][ring["wallFront"][i]] for i in range(M)]); Bk=lambda s:np.array([P[s][ring["wallBack"][i]] for i in range(M)])
r0f,r0b=F("W0_B0"),Bk("W0_B0")
print("column: front rest xyz | front blink100 disp | back blink100 disp")
for i in range(M): print(i, r0f[i].round(1), (F("W0_B100")-r0f)[i].round(2), (Bk("W0_B100")-r0b)[i].round(2))
for s in ("W0_B50","W0_B75","W0_B85","W0_B90","W0_B100"):
    for nm,R,R0 in (("front",F(s),r0f),("back",Bk(s),r0b)):
        d=np.diff(R,axis=0); d0=np.diff(R0,axis=0)
        rev=[i for i in range(M-1) if d[i]@d0[i]<0]; short=[i for i in range(M-1) if np.linalg.norm(d[i])<0.15 and np.linalg.norm(d0[i])>=0.15]
        print(s,nm,"reversed segments",rev,"collapsed",short)
    wall=np.nonzero(m["sub"]==6)[0]; T=P[s][tri[wall]]; T0=P["W0_B0"][tri[wall]]
    n=np.cross(T[:,1]-T[:,0],T[:,2]-T[:,0]); n0=np.cross(T0[:,1]-T0[:,0],T0[:,2]-T0[:,0])
    a=np.linalg.norm(n,axis=1)/2; a0=np.linalg.norm(n0,axis=1)/2
    for k,t in enumerate(wall):
        f=(n[k]@n0[k]<0 and a[k]>.01 and a0[k]>.01); c=(a[k]<.005 and a0[k]>=.005)
        if f or c: print("   ",s,"FLIP" if f else "COLLAPSE",[col[int(ids[v])][0][4]+str(col[int(ids[v])][1]) for v in tri[t]],"area",round(float(a0[k]),2),"->",round(float(a[k]),3))

print("---- original skin faces that flip near the hinge (F2 skin, not ours)")
skin=np.nonzero(m["sub"]==0)[0]
T0=P["W0_B0"][tri[skin]]; near=np.linalg.norm(T0.mean(1)-np.array([-16.5,2,-7]),axis=1)<8
for s in ("W0_B50","W0_B85","W0_B100"):
    T=P[s][tri[skin]]
    n=np.cross(T[:,1]-T[:,0],T[:,2]-T[:,0]); n0=np.cross(T0[:,1]-T0[:,0],T0[:,2]-T0[:,0])
    a=np.linalg.norm(n,axis=1)/2; a0=np.linalg.norm(n0,axis=1)/2
    fl=((n*n0).sum(1)<0)&(a>.01)&(a0>.01); co=(a<.005)&(a0>=.005)
    print(s,"near hinge: flipped",int((fl&near).sum()),"collapsed",int((co&near).sum()),"| whole eye region flipped",int(fl.sum()),"collapsed",int(co.sum()))

print("---- wall crossings by side (B1)")
sys.path.insert(0,"tools/SuiyueHairV2/e12h2"); import analyze; lib.LAB="Library/E12H2"
L=m["layer"]; w=m["weld"]
wall=np.nonzero(m["sub"]==6)[0]
def lid_of_wall(t):
    c=np.mean([col[int(ids[v])][1] for v in tri[t]]); return "up" if c<22 else "low"
rest=P["W0_B0"]
near=np.nonzero(np.linalg.norm(rest[tri].mean(1)-np.array([-12,0,-5]),axis=1)<26)[0]
share=np.array([[len(set(w[tri[i]])&set(w[tri[j]]))>0 for j in near] for i in wall])
dy=m["dy"]
def side(j):
    if L[j] in ("lid_up","sheet_up"): return "upLid"
    if L[j]=="lid_low": return "lowLid"
    return L[j]
for s in ("W0_B0","W0_B50","W0_B100"):
    hit=analyze.crossings(P[s][tri[wall]],P[s][tri[near]])&~share
    c=collections.Counter()
    for a,b in zip(*np.nonzero(hit)):
        c[(lid_of_wall(wall[a]),side(near[b]))]+=1
    print(s,dict(c))
# baseline: how much do the ORIGINAL lid sheets already cross each other when closed
skin=np.nonzero(m["sub"]==0)[0]; sk=skin[np.linalg.norm(rest[tri[skin]].mean(1)-np.array([-12,0,-5]),axis=1)<26]
for s in ("W0_B0","W0_B100"):
    up=sk[dy[sk]<-.5]; lo=sk[dy[sk]>.5]
    h=analyze.crossings(P[s][tri[up]],P[s][tri[lo]]); sh=np.array([[len(set(w[tri[i]])&set(w[tri[j]]))>0 for j in lo] for i in up]); 
    print(s,"original upper-skin x lower-skin crossing pairs",int((h&~sh).sum()))

print("---- per column at B100 (partner side counts), and original upLid self crossing")
hit=analyze.crossings(P["W0_B100"][tri[wall]],P["W0_B100"][tri[near]])&~share
by=collections.defaultdict(collections.Counter)
for a,b in zip(*np.nonzero(hit)):
    by[min(col[int(ids[v])][1] for v in tri[wall[a]])][str(side(near[b]))]+=1
for k in sorted(by): print(" col",k,dict(by[k]))
up=sk[dy[sk]<-.5]
for s in ("W0_B0","W0_B100"):
    h=analyze.crossings(P[s][tri[up]],P[s][tri[up]]); sh=np.array([[len(set(w[tri[i]])&set(w[tri[j]]))>0 for j in up] for i in up])
    print(s,"original upper-skin x upper-skin pairs",int((h&~sh).sum()//2))
