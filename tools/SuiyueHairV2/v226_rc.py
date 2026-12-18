import sys; sys.path.insert(0,"D:/Unity Project/RailwayRenaissance/Library/HairV2")
from e221_common import *
OUT_="D:/Unity Project/RailwayRenaissance/Library/HairV2/"
bpy.ops.wm.open_mainfile(filepath=OUT_+"HairV2_V223.blend")
g=bpy.data.objects
for o in bpy.data.objects:
    if o.type in("MESH","CURVE") and o not in (g["Suiyue_Body"],g["Hair_V21"]): o.hide_render=True
def paint(o,c):
    m=bpy.data.materials.new("p"); m.diffuse_color=(*c,1); o.data.materials.clear(); o.data.materials.append(m)
paint(g["Suiyue_Body"],(.86,.72,.64)); paint(g["Hair_V21"],(.30,.21,.36))
sc=bpy.context.scene; cam=setup_render(600,600); sc.display.shading.color_type="MATERIAL"
for n,(y,p) in {"90":(90,5),"60":(60,10),"35":(35,10)}.items(): shoot(cam,Vector((0.045,-0.05,1.545)),0.16,y,p,OUT_+f"V226_Rc_{n}.png")
