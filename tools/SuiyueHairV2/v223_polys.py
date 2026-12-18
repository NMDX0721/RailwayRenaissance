import numpy as np,math
from mathutils import Vector
RAW={"L":[(398,500),(470,492),(560,494),(650,498),(730,504),(772,520),(772,572),(735,584),(690,588),(630,592),(600,597),(540,600),(490,603),(445,590),(415,560),(398,530)],
      "R":[(242,436),(300,446),(380,466),(460,486),(540,502),(595,515),(596,560),(585,590),(540,596),(500,602),(440,604),(380,598),(320,592),(262,584),(244,540)]}
def chaikin(P,k=3):
    P=[np.array(p,float) for p in P]
    for _ in range(k):
        Q=[]
        for i in range(len(P)):
            a,b=P[i],P[(i+1)%len(P)]; Q+=[0.75*a+0.25*b,0.25*a+0.75*b]
        P=Q
    return P
POLYS={s:chaikin(RAW[s]) for s in RAW}
def pip(pt,poly):
    x,y=pt; c=False; n=len(poly)
    for i in range(n):
        x1,y1=poly[i]; x2,y2=poly[(i+1)%n]
        if (y1>y)!=(y2>y) and x<(x2-x1)*(y-y1)/(y2-y1+1e-12)+x1: c=not c
    return c
def basis(yaw):
    r=math.radians(yaw); p_=math.radians(5); d=Vector((math.sin(r)*math.cos(p_),-math.cos(r)*math.cos(p_),math.sin(p_)))
    q=(-d).to_track_quat('-Z','Y'); return d,q@Vector((1,0,0)),q@Vector((0,1,0))
