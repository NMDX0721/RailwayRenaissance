import numpy as np
import sys; sys.path.insert(0,"D:/Unity Project/RailwayRenaissance/Library/HairV2")
from e221_common import *
import json
exec(open("D:/Unity Project/RailwayRenaissance/Library/HairV2/v223_polys.py").read())
OUT_="D:/Unity Project/RailwayRenaissance/Library/HairV2/"
bpy.ops.wm.open_mainfile(filepath=OUT_+"HairV2_V225.blend")
g=bpy.data.objects; sk,_=world_bvh(g["Suiyue_Body"]); hv,_=world_bvh(g["Hair_V21"]); pt=world_bvh(g["Patch225_P2"])[0]
T=Vector((0,0.03,1.575)); d,right,up=basis(-90); W=800;SCV=0.14;S=4
org=lambda px,py: T+d*0.6+right*((px/W-0.5)*SCV)+up*((0.5-py/W)*SCV)
exA={};lost=[]
for py in range(250,560,S):
    for px in range(250,800,S):
        o=org(px,py); a=sk.ray_cast(o,-d,2.0)
        if a[0] is None: continue
        b=hv.ray_cast(o,-d,2.0)
        if b[0] is not None and b[3]<a[3]-1e-5: continue
        exA[(px,py)]=a[3]
        h=pt.ray_cast(o,-d,2.0)
        if h[0] is not None and h[3]<a[3]-1e-5: lost.append((px,py,a[0].copy()))
# components of A-exposed
lab={};cid=0
for k in exA:
    if k in lab: continue
    st=[k];lab[k]=cid
    while st:
        p=st.pop()
        for dx,dy in((S,0),(-S,0),(0,S),(0,-S)):
            q=(p[0]+dx,p[1]+dy)
            if q in exA and q not in lab: lab[q]=cid; st.append(q)
    cid+=1
sizes={};[sizes.__setitem__(v,sizes.get(v,0)+1) for v in lab.values()]
big=max(sizes,key=sizes.get)
from collections import Counter
c=Counter(lab[(x,y)] for x,y,_ in lost)
print("LOST",len(lost),"by comp",dict(c),"big",big,"sizes",{k:v for k,v in sizes.items() if v>3 or k in c})
xs=[x for x,y,_ in lost]; ys=[y for x,y,_ in lost]; print("LOSTBOX",min(xs),max(xs),min(ys),max(ys))
print("LOSTWORLD",[round(v,4) for v in np.mean([p for _,_,p in lost],axis=0)])
json.dump([(x,y,lab[(x,y)]) for x,y,_ in lost],open(OUT_+"v226_p2_lost.json","w"))
