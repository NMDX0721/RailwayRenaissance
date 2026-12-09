import sys; sys.path.insert(0,"D:/Unity Project/RailwayRenaissance/Library/HairV2")
from e221_common import *
import json
body,hair,v21,cap=open_assets()
for o in bpy.data.objects:
    if o.type=="MESH" and o not in (body,hair,v21,cap): o.hide_render=True
def paint(o,c):
    m=bpy.data.materials.new("p_"+o.name); m.diffuse_color=c; o.data.materials.clear(); o.data.materials.append(m)
SKIN=(.85,.68,.6,1); HAIR=(.30,.21,.36,1); CAP=(.95,.5,.1,1)
paint(body,SKIN); paint(hair,HAIR); paint(v21,HAIR); paint(cap,CAP)
sc=bpy.context.scene; cam=setup_render(1000,1000); sc.display.shading.color_type="MATERIAL"
T0=Vector((0,0.02,1.575)); SCALE=0.12
confs={"A_orig+skin":(hair,),"B_V21+skin":(v21,),"C_V21+cap+skin":(v21,cap),"D_cap+skin":(cap,),"E_diag":(v21,cap)}
sides={"L":-80,"R":80}
for sn,yaw in sides.items():
    for cn,objs in confs.items():
        for o in (hair,v21,cap): o.hide_render=True
        for o in objs: o.hide_render=False
        if cn=="E_diag": paint(v21,(.2,.35,.9,1)); paint(cap,(.95,.15,.1,1)); paint(body,(.3,.8,.35,1))
        else: paint(v21,HAIR); paint(cap,CAP); paint(body,SKIN)
        shoot(cam,T0,SCALE,yaw,10,OUT+f"E221_{cn.replace('+','_')}_{sn}.png")
json.dump(dict(T0=list(T0),scale=SCALE,sides=sides),open(OUT+"e221_cam.json","w"))
