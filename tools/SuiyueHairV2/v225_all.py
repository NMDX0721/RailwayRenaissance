import sys; sys.path.insert(0,"D:/Unity Project/RailwayRenaissance/Library/HairV2")
from e221_common import *
OUT_="D:/Unity Project/RailwayRenaissance/Library/HairV2/"
bpy.ops.wm.open_mainfile(filepath=OUT_+"HairV2_V225.blend")
g=bpy.data.objects
def paint(o,c):
    m=bpy.data.materials.new("p"); m.diffuse_color=(*c,1); o.data.materials.clear(); o.data.materials.append(m)
sc=bpy.context.scene; cam=setup_render(900,900); sc.display.shading.color_type="MATERIAL"
g["Hair_V21"].hide_render=False; paint(g["Hair_V21"],(.30,.21,.36)); g["Suiyue_Body"].hide_render=False
P={k:g["Patch225_"+k] for k in ("P1","P2","P3")}; P["P3"].hide_render=True
Tc=Vector((-0.09,0.03,1.565))
for diag in (0,1):
    for v in "AC":
        for k in ("P1","P2"): P[k].hide_render=(v=="A"); paint(P[k],(.9,.15,.15) if diag else (.30,.21,.36))
        for n,(y,p) in {"L":(-90,5),"l45":(-45,10)}.items(): shoot(cam,Tc,0.17,y,p,OUT_+f"V225_all_{'diag' if diag else 'pur'}_{v}_{n}.png")
g["Hair_V21"].hide_render=True
for k in ("P1","P2"): P[k].hide_render=False; paint(P[k],(.6,.6,.62))
for n,(y,p) in {"L":(-90,5),"l45":(-45,10)}.items(): shoot(cam,Tc,0.17,y,p,OUT_+f"V225_allalone_{n}.png")
