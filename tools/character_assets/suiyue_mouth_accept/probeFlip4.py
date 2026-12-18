import sys, bpy, numpy as np
from collections import defaultdict
src=sys.argv[sys.argv.index("--")+1]
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=src, use_anim=False)
b=bpy.data.objects["Suiyue_Body"]; Mw=b.matrix_world; R=Mw.to_3x3(); me=b.data
P=np.array([tuple(Mw@v.co) for v in me.vertices])
_,cid=np.unique(np.round(P/2e-6).astype(np.int64),axis=0,return_inverse=True); cid=cid.ravel()
edge=defaultdict(list); nrm={}
for p in me.polygons:
    vs=list(p.vertices); n=np.array(tuple(R@p.normal)); nrm[p.index]=n
    for a in range(len(vs)):
        k=tuple(sorted((cid[vs[a]],cid[vs[(a+1)%len(vs)]])))
        edge[k].append(p.index)
bad=[]
for p in me.polygons:
    c=Mw@p.center
    if not(abs(c.x)<.07 and 1.40<c.z<1.54 and c.y<-.02): continue
    vs=list(p.vertices); nb=set()
    for a in range(len(vs)):
        k=tuple(sorted((cid[vs[a]],cid[vs[(a+1)%len(vs)]])))
        nb.update(q for q in edge[k] if q!=p.index)
    if len(nb)<2: continue
    m=sum(nrm[q] for q in nb); l=np.linalg.norm(m)
    if l<1e-9: continue
    d=float(nrm[p.index]@(m/l))
    if d<-.1 and p.area>1e-7: bad.append((round(c.x,4),round(c.z,4),round(c.y,4),round(d,2),round(p.area*1e6,2)))
print("BF4",len(bad)); print("BF4EX",bad[:60])
