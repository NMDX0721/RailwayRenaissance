import numpy as np
import sys; sys.path.insert(0,"D:/Unity Project/RailwayRenaissance/Library/HairV2")
from e221_common import *
exec(open("D:/Unity Project/RailwayRenaissance/Library/HairV2/v223_polys.py").read())
OUT_="D:/Unity Project/RailwayRenaissance/Library/HairV2/"
bpy.ops.wm.open_mainfile(filepath=OUT_+"HairV2_V223.blend")
g=bpy.data.objects; sk,_=world_bvh(g["Suiyue_Body"]); hv,_=world_bvh(g["Hair_V21"])
T=Vector((0.05,0.03,1.575)); W=300; SCV=0.24
def basisp(yaw,pit):
    r=math.radians(yaw); p_=math.radians(pit); d=Vector((math.sin(r)*math.cos(p_),-math.cos(r)*math.cos(p_),math.sin(p_)))
    q=(-d).to_track_quat('-Z','Y'); return d,q@Vector((1,0,0)),q@Vector((0,1,0))
for yaw,pit in ((45,10),(70,5),(110,10),(135,10),(90,40),(90,-15),(60,25)):
    d,right,up=basisp(yaw,pit); ex={}
    for py in range(0,W):
        for px in range(0,W):
            o=T+d*0.6+right*((px/W-0.5)*SCV)+up*((0.5-py/W)*SCV); a=sk.ray_cast(o,-d,2.0)
            if a[0] is None or a[0].x<0.03: continue
            b=hv.ray_cast(o,-d,2.0)
            if b[0] is None or b[3]>=a[3]-1e-5: ex[(px,py)]=a[0].copy()
    seen=set();comps=[]
    for k in ex:
        if k in seen: continue
        st=[k];seen.add(k);c=[k]
        while st:
            p=st.pop()
            for dx,dy in((1,0),(-1,0),(0,1),(0,-1)):
                q=(p[0]+dx,p[1]+dy)
                if q in ex and q not in seen: seen.add(q);st.append(q);c.append(q)
        comps.append(c)
    comps.sort(key=len,reverse=True); mm=SCV/W*1000
    out=[]
    for c in comps[1:6]:
        P=np.mean([ex[k] for k in c],axis=0); out.append((round(len(c)*mm*mm),[round(float(v),3) for v in P]))
    print("VIEW",yaw,pit,"main",round(len(comps[0])*mm*mm) if comps else 0,"others(mm2,worldpos)",out)
