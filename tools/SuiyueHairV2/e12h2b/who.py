import sys, json, collections
sys.path.insert(0,"tools/SuiyueHairV2/e12h1"); sys.path.insert(0,"tools/SuiyueHairV2/e12h2b")
import numpy as np, lib
from lib import raster, camera, EC
from layers import classify
from metrics import box, img, red_of
lib.SUB.update({6:"wall",7:"fill",8:"skirt"})
def who(v,state,yaw):
    lib.LAB="Library/E12H2B"; m=classify(lib.load(v)); old=set(lib.TWO_SIDED); lib.TWO_SIDED.update(set(lib.SUB.values()))
    T,D,B=raster(m,state,camera(yaw),hide=("crease",)); lib.TWO_SIDED.clear(); lib.TWO_SIDED.update(old)
    red=red_of(img("Library/E12H2B/shots",f"leak_{v}_{state}_y{yaw}"))&box(yaw,"wide")
    real=img("Library/E12H2B/shots",f"{v}_{state}_y{yaw}"); bg=np.abs(real-np.array([235,235,240])).sum(-1)<=6
    P=(m["states"][state]-EC)*1000
    for nm,sel in (("red&bg",red&bg),("red not bg",red&~bg)):
        c=collections.Counter(); ex={}
        for y,x in zip(*np.nonzero(sel)):
            t=T[0][y,x]
            if t<0: c["none"]+=1; continue
            k=f"{m['layer'][t]}/isl{m['isl'][t]}"; c[k]+=1
            ex.setdefault(k,collections.Counter())[t]+=1
        print(v,state,yaw,nm,dict(c.most_common()))
        if nm=="red&bg":
            for k in list(dict(c.most_common(3))):
                if k in ex:
                    t=ex[k].most_common(1)[0][0]; print("     e.g.",k,"at",P[m["tri"][t]].round(1).tolist())
for v in ("B1","B20","B24"): who(v,"W0_B50",-60)
who("B24","W0_B0",-70); who("B24","W0_B0",-65)
L=json.load(open("tools/SuiyueHairV2/e12h2b/leaks.json"))
d=sorted(((L[k]["wide"][0]-L["B1"+k[3:]]["wide"][0],k) for k in L if k.startswith("B24|")),reverse=True)
print("enclosed B24-B1 largest",[(round(a,2),k) for a,k in d[:6]])
by=collections.Counter()
for a,k in d: by[k.split("|")[2]]+=a
print("enclosed change by yaw",{k:round(v,1) for k,v in by.items()})
