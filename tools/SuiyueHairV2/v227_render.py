import sys; sys.path.insert(0,"D:/Unity Project/RailwayRenaissance/Library/HairV2")
import numpy as np, json
from common import *
OUT_="D:/Unity Project/RailwayRenaissance/Library/HairV2/"
body,hair=load(); bpy.data.objects.remove(hair,do_unlink=True)
me=body.data; KB=me.shape_keys.key_blocks; n=len(me.vertices)
m=np.load(OUT_+"v227_m_Blink.npy")
def paint(o,c):
    mt=bpy.data.materials.new("p"); mt.diffuse_color=(*c,1); o.data.materials.clear(); o.data.materials.append(mt)
paint(body,(.82,.82,.84))
sc=bpy.context.scene; cam=setup_render(600,600); sc.display.shading.color_type="MATERIAL"
V={"L":(-90,Vector((-0.07,-0.03,1.56))),"R":(90,Vector((0.07,-0.03,1.56))),"F":(0,Vector((0,-0.05,1.56)))}
SCL={"L":0.16,"R":0.16,"F":0.22}
for w in (0,0.5,1.0):
    KB["Blink"].value=w
    for k,(y,T) in V.items(): shoot(cam,T,SCL[k],y,0,OUT_+f"V227_w{int(w*100)}_{k}.png")
KB["Blink"].value=0
# heatmap on rest mesh
col=me.color_attributes.new("h","FLOAT_COLOR","POINT"); cols=[]
for i in range(n):
    t=min(m[i]/20.0,1.0)
    if m[i]<0.05: cols+=[.82,.82,.84,1]
    else: cols+=[min(1,2*t+0.25),max(0,1-abs(2*t-0.6)*1.5)*0.7,1-t,1]
col.data.foreach_set("color",cols); me.color_attributes.active_color=col; sc.display.shading.color_type="VERTEX"
# markers at the two above-ear verts
W=np.array([body.matrix_world@v.co for v in me.vertices]) if False else None
for vi in (20903,20921):
    p=body.matrix_world@me.vertices[vi].co
    bpy.ops.mesh.primitive_uv_sphere_add(radius=0.0012,location=p); mk=bpy.context.active_object; paint(mk,(0,1,0))
for k,(y,T) in V.items(): shoot(cam,T,SCL[k],y,0,OUT_+f"V227_heat_{k}.png")
