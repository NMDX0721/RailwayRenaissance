import sys; sys.path.insert(0,"D:/Unity Project/RailwayRenaissance/Library/HairV2")
from e221_common import *
body,hair,v21,cap=open_assets()
print("WORLD scale/euler body",body.matrix_world.to_scale()[:],"hair",hair.matrix_world.to_scale()[:],"v21",v21.matrix_world.to_scale()[:],"cap",cap.matrix_world.to_scale()[:])
res={}
# transforms for all four
for n,o in (("body",body),("orig_hair",hair),("v21",v21),("cap",cap)):
    P=np.array([(o.matrix_world@v.co)[:] for v in o.data.vertices]); res[n+"_world_bbox"]=[P.min(0).round(3).tolist(),P.max(0).round(3).tolist()]
# known tests with a unit cube at a known place and a plane
bm=bmesh.new(); bmesh.ops.create_cube(bm,size=0.1); bmesh.ops.translate(bm,vec=(0.5,0.5,0.5),verts=bm.verts); bmesh.ops.triangulate(bm,faces=bm.faces[:]); cube=BVHTree.FromBMesh(bm)
t1=cube.ray_cast(Vector((0.5,0.5,1.0)),Vector((0,0,-1)),2)[0]; t2=cube.ray_cast(Vector((0.9,0.5,1.0)),Vector((0,0,-1)),2)[0]
res["ray_known_hit"]=bool(t1 is not None and abs(t1.z-0.55)<1e-6); res["ray_known_miss"]=t2 is None
# overlap test on two known overlapping/non-overlapping cubes
bm2=bmesh.new(); bmesh.ops.create_cube(bm2,size=0.1); bmesh.ops.translate(bm2,vec=(0.53,0.5,0.5),verts=bm2.verts); bmesh.ops.triangulate(bm2,faces=bm2.faces[:]); c2=BVHTree.FromBMesh(bm2)
bm3=bmesh.new(); bmesh.ops.create_cube(bm3,size=0.1); bmesh.ops.translate(bm3,vec=(0.8,0.5,0.5),verts=bm3.verts); bmesh.ops.triangulate(bm3,faces=bm3.faces[:]); c3=BVHTree.FromBMesh(bm3)
res["overlap_known_true"]=len(cube.overlap(c2))>0; res["overlap_known_false"]=len(cube.overlap(c3))==0
# skin detector: a known inside / outside point of the head
sk=skin_bvh(body); C=Vector((0,0.017,1.60))
loc,n,i,d=sk.find_nearest(C+Vector((0,0,0.0)),0.2); inside_test=(C-loc).dot(n)
res["skin_inside_point_signed_dist_mm(<0 means detector says inside)"]=round(inside_test*1000,2)
out=C+Vector((0,0,0.2)); loc,n,i,d=sk.find_nearest(out,0.3); res["skin_outside_point_signed_dist_mm(>0)"]=round((out-loc).dot(n)*1000,2)
# the old (wrong) local-space BVH reproduces the earlier mistake
dg=bpy.context.evaluated_depsgraph_get(); old=BVHTree.FromObject(body,dg); l2=old.find_nearest(C,0.2)[0]; res["old_local_space_bvh_finds_head_center_neighbour"]=l2 is not None
# cap vs skin: signed distance world
cs=[];
for v in cap.data.vertices:
    p=cap.matrix_world@v.co; loc,n,i,d=sk.find_nearest(p,0.02)
    if loc: cs.append((p-loc).dot(n))
cs=np.array(cs); res["cap_vs_skin_signed_mm_min_max"]=[round(cs.min()*1000,2),round(cs.max()*1000,2)]
import json; json.dump(res,open(OUT+"e221_selftest.json","w"),indent=1); print("SELFTEST",json.dumps(res))
