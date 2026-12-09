import bpy,numpy as np,sys
from mathutils import Vector
from mathutils.bvhtree import BVHTree
f=sys.argv[sys.argv.index("--")+1]; key=sys.argv[sys.argv.index("--")+2]
bpy.ops.wm.open_mainfile(filepath=f)
o=bpy.data.objects["Suiyue_Body"]; me=o.data; n=len(me.vertices); M=np.array(o.matrix_world.to_3x3()); t=np.array(o.matrix_world.translation)
x=np.zeros(n*3); me.shape_keys.key_blocks[key].data.foreach_get('co',x); P=(x.reshape(-1,3)@M.T)+t
isn=np.zeros(n,np.int32); me.attributes['isnew'].data.foreach_get('value',isn); pr=np.zeros(n,np.int32); me.attributes['prole'].data.foreach_get('value',pr)
polys=[tuple(p.vertices) for p in me.polygons]
bv=BVHTree.FromPolygons([Vector(p) for p in P],polys)
ZC=1.4887
for dz in (8,5,3,1,-1,-3,-5,-7,-9,-11):
    cur=Vector((0.0007,-0.2,ZC+dz/1000)); d=Vector((0,1,0)); hit=[]
    for k in range(3):
        loc,nrm,idx,dist=bv.ray_cast(cur,d)
        if loc is None: break
        vs=polys[idx]; hit.append((round(loc.y*1000,1),"new" if any(isn[v] for v in vs) else "old","r"+"".join(str(pr[v]) for v in vs[:4]),"m",me.polygons[idx].material_index))
        cur=loc+d*1e-5
    print("RAY dz",dz,hit)
