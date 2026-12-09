import numpy as np
import sys; sys.path.insert(0,"D:/Unity Project/RailwayRenaissance/Library/HairV2")
from e221_common import *
import json
exec(open("D:/Unity Project/RailwayRenaissance/Library/HairV2/v223_polys.py").read())
OUT_="D:/Unity Project/RailwayRenaissance/Library/HairV2/"
bpy.ops.wm.open_mainfile(filepath=OUT_+"HairV2_V223.blend")
g=bpy.data.objects; sk,_=world_bvh(g["Suiyue_Body"]); hv,_=world_bvh(g["Hair_V21"])
T=Vector((0,0.03,1.575)); d,right,up=basis(-90); W=800;SCV=0.14;S=4
def org(px,py): return T+d*0.6+right*((px/W-0.5)*SCV)+up*((0.5-py/W)*SCV)
ex={}
for py in range(100,700,S):
    for px in range(0,800,S):
        o=org(px,py); a=sk.ray_cast(o,-d,2.0)
        if a[0] is None: continue
        b=hv.ray_cast(o,-d,2.0)
        if b[0] is None or b[3]>=a[3]-1e-5: ex[(px,py)]=a[0].z
seen=set(); comps=[]
for k in ex:
    if k in seen: continue
    st=[k]; seen.add(k); c=[k]
    while st:
        p=st.pop()
        for dx,dy in((S,0),(-S,0),(0,S),(0,-S)):
            q=(p[0]+dx,p[1]+dy)
            if q in ex and q not in seen: seen.add(q); st.append(q); c.append(q)
    comps.append(c)
comps.sort(key=len,reverse=True)
for i,c in enumerate(comps[:25]):
    xs=[p[0] for p in c]; ys=[p[1] for p in c]; print("COMP",i,len(c)*S*S,"bbox",min(xs),max(xs),min(ys),max(ys),"cent",int(np.mean(xs)),int(np.mean(ys)) if False else int(sum(ys)/len(ys)))
json.dump([[list(p) for p in c] for c in comps[:25]],open(OUT_+"v225_comps.json","w"))
