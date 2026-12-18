import sys, bpy, numpy as np
from collections import Counter
src=sys.argv[sys.argv.index("--")+1]
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=src, use_anim=False)
b=bpy.data.objects["Suiyue_Body"]; Mw=b.matrix_world; me=b.data
P=np.array([tuple(Mw@v.co) for v in me.vertices])
_,cid=np.unique(np.round(P/2e-6).astype(np.int64),axis=0,return_inverse=True); cid=cid.ravel()
ec=Counter(); rep={}
for i,c in enumerate(cid): rep.setdefault(c,i)
for p in me.polygons:
    vs=list(p.vertices)
    for a in range(len(vs)):
        x,y=cid[vs[a]],cid[vs[(a+1)%len(vs)]]
        if x!=y: ec[(min(x,y),max(x,y))]+=1
out=[]
for (a,c),n in ec.items():
    if n==1:
        pa=P[rep[a]]
        if abs(pa[0])<.065 and 1.42<pa[2]<1.53 and pa[1]<-.03: out.append((round(pa[0],4),round(pa[2],4),round(pa[1],4)))
import json; json.dump([list(map(float,o)) for o in out],open(sys.argv[-1],"w")); print("HOLEEDGES",len(out))
