# usage: blender -b -P r8_shape.py -- in.blend out.blend B1|B2|B3  (independent 3D control fields; world metres, ZC slit height, front=-y)
import bpy,sys,math,numpy as np
from mathutils import Vector
a=sys.argv[sys.argv.index("--")+1:]; src,dst,cand=a[:3]
bpy.ops.wm.open_mainfile(filepath=src)
o=bpy.data.objects["Suiyue_Body"]; me=o.data; Mw=o.matrix_world; Mi=Mw.inverted()
ZC=1.4887
P={ # forward(+)/back(-) mm per control
 "B1":dict(Vu=.0,Vl=.3,Vb=.05,Vs=.4,Vp=.2,Vc=.2,Du=0.0,Dl=0.0,Su=1.0,Zu=4.0,Zl=6.0),
 "B2":dict(Vu=1.6,Vl=2.1,Vb=.5,Vs=1.4,Vp=.7,Vc=.7,Du=0.0,Dl=0.0,Su=1.0,Zu=4.5,Zl=6.0),
 "B3":dict(Vu=3.2,Vl=4.2,Vb=1.1,Vs=2.2,Vp=1.2,Vc=1.2,Du=0.0,Dl=0.0,Su=1.0,Zu=5.0,Zl=6.5)}[cand]
pr=me.attributes.get("prole"); role=[pr.data[i].value for i in range(len(me.vertices))] if pr else [0]*len(me.vertices)
def g(x,s): return math.exp(-(x/s)**2)
def ss(t): t=max(0,min(1,t)); return t*t*(3-2*t)
n=0
for i,v in enumerate(me.vertices):
    if role[i] in (1,): continue            # lining stays (kept behind outer by build)
    p=Mw@v.co; x=p.x; zr=(p.z-ZC)*1000; xm=abs(x)*1000
    if xm>30 or abs(zr)>26 or p.y>-0.03: continue
    wx=max(0,1-(xm/21.0)**2)                 # lip length envelope, closes into corner
    rimw=ss((abs(zr)-0.4)/2.5)               # rim row (z~0) is pinned
    if role[i]==4: rimw=0
    f=0.0
    f+=P["Vu"]*wx*g(zr-P["Zu"],4.5)*(zr>-1)      # upper lip body
    f+=P["Vl"]*wx*g(zr+P["Zl"],5.0)*(zr<1)       # lower lip body
    f+=P["Vb"]*wx*(g(zr-9.5,1.3)+g(zr+11.5,1.4)) # vermilion borders
    f-=P["Vs"]*wx**.5*g(zr+14.5,3.0)             # mentolabial sulcus
    f+=P["Vp"]*(g(xm-4.0,2.0)-0.8*g(xm,2.5))*g(zr-13,4.0)   # philtrum ridges / dimple
    f-=P["Vc"]*g(xm-21.0,3.0)*g(zr,6.0)          # corner dimple
    f*=rimw
    if f==0: continue
    p.y-=f*0.001
    v.co=Mi@p; n+=1
me.update()
bpy.context.view_layer.objects.active=o; o.select_set(True)
try: bpy.ops.mesh.customdata_custom_splitnormals_clear()
except Exception as e: print("clear normals failed",e)
me.shade_smooth() if hasattr(me,"shade_smooth") else None
print("R8SHAPE moved",n,cand)
bpy.ops.wm.save_as_mainfile(filepath=dst)
