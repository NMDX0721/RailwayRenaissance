import bpy,bmesh,sys,math
from mathutils import Vector
from mathutils.bvhtree import BVHTree
f=sys.argv[sys.argv.index("--")+1]
if f.endswith(".fbx"):
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=f,use_anim=False)
else: bpy.ops.wm.open_mainfile(filepath=f)
o=bpy.data.objects["Suiyue_Body"]; Mw=o.matrix_world
bm=bmesh.new(); bm.from_mesh(o.data); uvl=bm.loops.layers.uv.active
def blk(fc):
    u=fc.loops[0][uvl].uv; px=u.x*4096; py=(1-u.y)*4096
    if 1284<=px<1304 and 160<=py<=224: return "teeth"
    if 1316<=px<1328 and 160<=py<=224: return "tongue"
    return "o"
C=Vector((0,-.075,1.4887)); P=[];L=[];T=[]
vi={}
for fc in bm.faces:
    c=fc.calc_center_median(); w=Mw@c
    if abs(w.x)>.06 or abs(w.z-1.4887)>.06 or w.y>-.02: continue
    idx=[]
    for v in fc.verts:
        if v.index not in vi: vi[v.index]=len(P); P.append(tuple(Mw@v.co))
        idx.append(vi[v.index])
    L.append(tuple(idx)); T.append(blk(fc))
bvh=BVHTree.FromPolygons(P,L,all_triangles=False)
res={}; hits=[]
tot=0
for yaw in (-45,-25,0,25,45):
    for pitch in (-45,-30,-20,-10,0,10,20):
        y=math.radians(yaw); p=math.radians(pitch)
        d=Vector((math.sin(y)*math.cos(p),-math.cos(y)*math.cos(p),math.sin(p)))
        cam=C+d*.2; fwd=(C-cam).normalized(); right=fwd.cross(Vector((0,0,1))).normalized(); up=right.cross(fwd)
        n=0
        for i in range(-24,25):
            for j in range(-24,25):
                tgt=C+right*(i*.0008)+up*(j*.0008)
                dirv=(tgt-cam).normalized()
                h=bvh.ray_cast(cam,dirv,1.0)
                if h[0] is not None and T[h[2]]=="teeth":
                    n+=1; hits.append((round(h[0].x*1e3,1),round(h[0].y*1e3,1),round((h[0].z-1.4887)*1e3,1)))
        res[(yaw,pitch)]=n; tot+=n
bad={k:v for k,v in res.items() if v>0}
print("LEAK total_pixels",tot,"cams_with_teeth",len(bad),bad)

print('LEAKPOS',sorted(set(hits)))
