import sys, bpy, numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
src=sys.argv[sys.argv.index("--")+1]
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=src, use_anim=False)
b=bpy.data.objects["Suiyue_Body"]; Mw=b.matrix_world; R=Mw.to_3x3(); me=b.data
P=[Mw@v.co for v in me.vertices]; tris=[]; pol=[]
for p in me.polygons:
    vs=list(p.vertices)
    for k in range(1,len(vs)-1): tris.append((vs[0],vs[k],vs[k+1])); pol.append(p.index)
bvh=BVHTree.FromPolygons(P,tris)
out={}
for z in np.arange(1.466,1.56,.0004):
    for x in np.arange(-.07,.0701,.0004):
        h=bvh.ray_cast(Vector((x,-1,z)),Vector((0,1,0)))
        if h[0] is None: continue
        n=R@me.polygons[pol[h[2]]].normal
        if h[0].y>-0.025 or n.y>0.02: out[pol[h[2]]]=(round(x,4),round(z,4),round(h[0].y,4),round(n.y,2))
print("RAY3",len(out)); print("RAY3EX",list(out.values())[:40])
