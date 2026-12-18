import sys,json; sys.path.insert(0,'.')
from common import *
import numpy as np
OUT="D:/Unity Project/RailwayRenaissance/Library/HairV2/"
bpy.ops.wm.open_mainfile(filepath=OUT+"HairV2_V22.blend")
body=bpy.data.objects["Suiyue_Body"]; hair=bpy.data.objects["Suiyue_Hair"]; v21=bpy.data.objects["Hair_V21"]; cap=bpy.data.objects["HairCap_V22"]
for o in bpy.data.objects:
    if o.type=="MESH" and o not in (body,hair,v21,cap): o.hide_render=True
def paint(o,c):
    m=bpy.data.materials.new("p_"+o.name); m.diffuse_color=c; o.data.materials.clear(); o.data.materials.append(m)
paint(body,(.85,.68,.6,1)); paint(hair,(.30,.21,.36,1)); paint(v21,(.30,.21,.36,1)); paint(cap,(.95,.5,.1,1))
sc=bpy.context.scene; cam=setup_render(900,900); sc.display.shading.color_type="MATERIAL"
T=Vector((0,0.017,1.60))
views={"fc":(0,8),"l45":(-45,18),"r45":(45,18),"l":(-90,8),"r":(90,8),"back":(180,12),"top":(0,80),"ear_l":(-80,10)}
conf={"orig":(hair,),"V21":(v21,),"V21+cap":(v21,cap)}
for cn,objs in conf.items():
    for o in (hair,v21,cap): o.hide_render=True
    for o in objs: o.hide_render=False
    for vn,(y,p) in views.items():
        sc_=0.3 if vn!="ear_l" else 0.12
        TT=T if vn!="ear_l" else Vector((0.0,0.02,1.60))
        shoot(cam,TT,sc_,y,p,OUT+f"R22_{cn.replace('+','_')}_{vn}.png")
