import sys; sys.path.insert(0,"D:/Unity Project/RailwayRenaissance/Library/HairV2")
from e221_common import *
body,hair,v21,cap=open_assets()
for o in bpy.data.objects:
    if o.type=="MESH" and o not in (body,hair,v21,cap): o.hide_render=True
def paint(o,c):
    m=bpy.data.materials.new("p_"+o.name); m.diffuse_color=c; o.data.materials.clear(); o.data.materials.append(m)
paint(body,(.8,.8,.82,1)); paint(cap,(.95,.45,.05,1)); paint(v21,(.3,.2,.4,1))
# window box as a translucent-ish marker: thin red frame objects
def box(name,b):
    (x0,x1),(y0,y1),(z0,z1)=b; bm=bmesh.new(); vs=[bm.verts.new((x,y,z)) for x in (x0,x1) for y in (y0,y1) for z in (z0,z1)]
    ob=bpy.data.objects.new(name,bpy.data.meshes.new(name)); bm.to_mesh(ob.data); bpy.context.scene.collection.objects.link(ob)
    mod=ob.modifiers.new("w","WIREFRAME"); mod.thickness=0.0012; paint(ob,(.9,.05,.05,1)); bm.free()
box("wL",((-0.115,-0.055),(-0.04,0.09),(1.545,1.585))); box("wR",((0.055,0.115),(-0.04,0.09),(1.545,1.585)))
v21.hide_render=True; hair.hide_render=True; cap.hide_render=False
sc=bpy.context.scene; cam=setup_render(900,900); sc.display.shading.color_type="MATERIAL"
T=Vector((0,0.017,1.60))
for n,(y,p) in {"L":(-90,8),"R":(90,8),"back":(180,12),"top":(0,85)}.items(): shoot(cam,T,0.30,y,p,OUT+f"E221_capview_{n}.png")
