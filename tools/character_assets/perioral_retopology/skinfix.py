# usage: blender -b -P skinfix.py -- in.blend out.blend   : remove the bridge-vs-old-skin intersection by nudging the new bridge vertex (same delta on every shape key)
import bpy,sys,numpy as np,itertools
from mathutils import Vector
from mathutils.bvhtree import BVHTree
a=sys.argv[sys.argv.index("--")+1:]; bpy.ops.wm.open_mainfile(filepath=a[0]); VI=int(a[2]) if len(a)>2 else 219545
o=bpy.data.objects["Suiyue_Body"]; me=o.data; n=len(me.vertices); kb=me.shape_keys.key_blocks
polys=[tuple(p.vertices) for p in me.polygons]
adjf=[i for i,p in enumerate(polys) if VI in p]
Bk=kb['Basis'].data
def wkey(v): c=Bk[v].co; return (round(c.x/2e-6),round(c.y/2e-6),round(c.z/2e-6))
def count(delta):
    P=[Vector(Bk[i].co) for i in range(n)]; P[VI]=P[VI]+Vector(delta)
    mine=set(adjf); wk_mine={wkey(v) for i in adjf for v in polys[i]}
    mine_bvh=BVHTree.FromPolygons(P,[polys[i] for i in adjf])
    others=[i for i in range(len(polys)) if i not in mine and not (set(wkey(v) for v in polys[i])&wk_mine)]
    ob=BVHTree.FromPolygons(P,[polys[i] for i in others])
    return len(mine_bvh.overlap(ob))
print("SKINFIX adj faces",adjf,"base overlaps",count((0,0,0)))
best=None
for r in (0.0003,0.0006,0.001,0.0015):
    for d in itertools.product((-r,0,r),repeat=3):
        c=count(d)
        if c==0 and (best is None or np.linalg.norm(d)<np.linalg.norm(best)): best=d
    if best: break
print("SKINFIX best",best)
if best:
    for k in kb: k.data[VI].co=Vector(k.data[VI].co)+Vector(best)
    me.vertices[VI].co=Vector(me.vertices[VI].co)+Vector(best); me.update()
    print("SKINFIX after",count((0,0,0)))
bpy.ops.wm.save_as_mainfile(filepath=a[1])
