import sys; sys.path.insert(0,"D:/Unity Project/RailwayRenaissance/Library/HairV2")
from e221_common import *
import json,math
bpy.ops.wm.open_mainfile(filepath=OUT+"HairV2_V222.blend")
g=bpy.data.objects; body,hair,v21,capold,cap=g["Suiyue_Body"],g["Suiyue_Hair"],g["Hair_V21"],g["HairCap_V22"],g["HairCap_V222_t28"]
for o in bpy.data.objects:
    if o.type=="MESH" and o not in (body,hair,v21,capold,cap,g["HairCap_V222_t60"]): o.hide_render=True
g["HairCap_V222_t60"].hide_render=True
def paint(o,c):
    m=bpy.data.materials.new("p_"+o.name); m.diffuse_color=c; o.data.materials.clear(); o.data.materials.append(m)
SKIN=(.85,.68,.6,1); HAIR=(.30,.21,.36,1)
sc=bpy.context.scene; cam=setup_render(900,900); sc.display.shading.color_type="MATERIAL"
cj=json.load(open(OUT+"e221_cam.json")); T0=Vector(cj["T0"]); SC=cj["scale"]
def show(*objs):
    for o in (hair,v21,capold,cap): o.hide_render=True
    for o in objs: o.hide_render=False
# 1 ear close-ups, diagnostic colours
paint(body,(.3,.8,.35,1)); paint(v21,(.2,.35,.9,1)); paint(capold,(.95,.75,.1,1)); paint(cap,(.95,.15,.1,1))
for s,yaw in cj["sides"].items():
    show(v21); shoot(cam,T0,SC,yaw,10,OUT+f"V222_ear_before_{s}.png")
    show(v21,cap); shoot(cam,T0,SC,yaw,10,OUT+f"V222_ear_after_{s}.png")
    show(capold); shoot(cam,T0,0.30,yaw,10,OUT+f"V222_cap_old_{s}.png")
    show(cap); shoot(cam,T0,0.30,yaw,10,OUT+f"V222_cap_new_{s}.png")
# 2 head views: V21 vs V21+cap with natural colours (cap hair-coloured)
paint(body,SKIN); paint(v21,HAIR); paint(capold,HAIR); paint(cap,HAIR)
T=Vector((0,0.017,1.60)); views={"fc":(0,8),"l45":(-45,15),"r45":(45,15),"L":(-90,8),"R":(90,8)}
for tag,objs in (("base",(v21,)),("new",(v21,cap))):
    show(*objs)
    for vn,(y,p) in views.items(): shoot(cam,T,0.30,y,p,OUT+f"V222_head_{tag}_{vn}.png")
# 3 sections
sk_t,_=world_bvh(body)
dat=json.load(open(OUT+"e221_quant.json")); SEC={}
for s,yaw in cj["sides"].items():
    r=math.radians(yaw); p_=math.radians(10); d=Vector((math.sin(r)*math.cos(p_),-math.cos(r)*math.cos(p_),math.sin(p_)))
    dh=Vector((d.x,d.y,0)).normalized(); nrm=dh.cross(Vector((0,0,1))).normalized(); ctr=Vector(dat[s]["gap_centroid_world"]); SEC[s]=[]
    for off in (-0.025,0.0,0.025):
        P0=ctr+nrm*off; lines={}
        for name,o in (("skin",body),("outer hair V2.1",v21),("old cap",capold),("new cap",cap)):
            dg=bpy.context.evaluated_depsgraph_get(); m=o.evaluated_get(dg).to_mesh(); m.transform(o.matrix_world)
            b=bmesh.new(); b.from_mesh(m); res=bmesh.ops.bisect_plane(b,geom=b.verts[:]+b.edges[:]+b.faces[:],plane_co=P0,plane_no=nrm,clear_inner=False,clear_outer=False)
            lines[name]=[[(e.verts[0].co-P0).dot(dh),e.verts[0].co.z,(e.verts[1].co-P0).dot(dh),e.verts[1].co.z] for e in res["geom_cut"] if isinstance(e,bmesh.types.BMEdge)]; b.free()
        SEC[s].append(dict(off=off,lines=lines))
json.dump(SEC,open(OUT+"v222_sec.json","w"))
