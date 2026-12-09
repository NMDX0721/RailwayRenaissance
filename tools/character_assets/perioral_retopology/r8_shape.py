# usage: blender -b -P r8_shape.py -- in.blend out.blend B1|B2|B3
# Independent 3D control curves, all sampled along x (mm, symmetric unless *_L/_R): depth (fwd +), border height (z shift of vermilion border),
# section widths, corner z/tuck per side, philtrum, mentolabial sulcus. Rim row and lining are pinned. World metres, ZC slit height, front=-y.
import bpy,sys,math,numpy as np
a=sys.argv[sys.argv.index("--")+1:]; src,dst,cand=a[:3]
bpy.ops.wm.open_mainfile(filepath=src)
o=bpy.data.objects["Suiyue_Body"]; me=o.data; Mw=o.matrix_world; Mi=Mw.inverted(); ZC=1.4887
X=[0,4,8,12,16,20,24]               # control stations along |x| (mm)
C={ # curves per lip; depth mm, border height mm (+up for upper / +down for lower)
"B1":dict(UD=[.0,.1,.2,.2,.1,0,0],  LD=[.5,.5,.4,.3,.15,0,0], UB=[.0,.2,.1,0,0,0,0],   LB=[0,0,0,0,0,0,0],
          UW=4.0,LW=4.6,UZ=4.0,LZ=6.0,PH=[.15,.3,.1,0,0,0,0],SU=.5,CHIN=.3,CL=(0,0,0),CR=(0,0,0),VB=.05),
"B2":dict(UD=[.9,1.1,1.5,1.4,.9,.3,0], LD=[1.9,2.1,1.9,1.4,.8,.3,0], UB=[-.1,.7,.5,.1,0,0,0], LB=[.0,-.2,-.3,-.1,0,0,0],
          UW=4.5,LW=5.2,UZ=4.5,LZ=6.2,PH=[.2,.8,.4,.1,0,0,0],SU=1.3,CHIN=.9,CL=(0.0,0.0,.5),CR=(0.0,0.0,.5),VB=.45),
"B3":dict(UD=[2.2,2.8,3.4,2.8,1.6,.5,0], LD=[3.6,4.0,3.5,2.6,1.4,.5,0], UB=[-.5,1.6,1.0,.3,0,0,0], LB=[.0,-.6,-.7,-.2,0,0,0],
          UW=4.8,LW=5.6,UZ=5.0,LZ=6.8,PH=[.2,1.6,.8,.2,0,0,0],SU=2.2,CHIN=1.4,CL=(0,0,1.1),CR=(0,0,1.1),VB=1.0)}[cand]
pr=me.attributes.get("prole"); role=[pr.data[i].value for i in range(len(me.vertices))] if pr else [0]*len(me.vertices)
def cv(arr,xm): return float(np.interp(xm,X,arr))
def g(x,s): return math.exp(-(x/s)**2)
def ss(t): t=max(0,min(1,t)); return t*t*(3-2*t)
sk=me.shape_keys.key_blocks[0].data if me.shape_keys else None
import bmesh
bm=bmesh.new(); bm.from_mesh(me); uvl=bm.loops.layers.uv.active; cls=np.zeros(len(me.vertices),np.int8)
for v in bm.verts:
    for l in v.link_loops:
        px,py=l[uvl].uv.x*4096,(1-l[uvl].uv.y)*4096
        if (1264<=px<1304 or 1316<=px<1328) and 160<=py<=224: cls[v.index]=1; break
bm.free()
n=0
for i,v in enumerate(me.vertices):
    if role[i]==1 or role[i]==4 or cls[i]: continue
    p=Mw@v.co; xm=abs(p.x)*1000; zr=(p.z-ZC)*1000
    if xm>32 or abs(zr)>26 or p.y>-0.03: continue
    pin=ss((abs(zr)-0.4)/2.5)
    env=max(0,1-(xm/22.0)**2)
    up=zr>-1; lo=zr<1
    dy=0.0; dz=0.0
    dy+=cv(C["UD"],xm)*g(zr-C["UZ"],C["UW"])*up                  # upper lip depth, own contour/section
    dy+=cv(C["LD"],xm)*g(zr+C["LZ"],C["LW"])*lo                  # lower lip depth
    dy+=C["VB"]*env*(g(zr-9.5,1.3)+g(zr+11.5,1.4))               # vermilion ridges
    dy-=C["SU"]*env**.5*g(zr+14.5,3.0)                           # mentolabial sulcus
    dy+=C["CHIN"]*g(zr+22,5.0)*(xm<14)*0.5                       # chin fullness under sulcus
    dy+=cv(C["PH"],xm)*g(xm-4.0 if False else 0,99)*0 + (cv(C["PH"],xm)-0.8*cv(C["PH"],0)*g(xm,2.5))*g(zr-13,4.0)  # philtrum ridges
    dz+=cv(C["UB"],xm)*g(zr-9.5,3.0)                              # upper border height (cupid bow)
    dz-=cv(C["LB"],xm)*g(zr+11.5,3.0)                             # lower border height
    side=C["CL"] if p.x<0 else C["CR"]                           # (dz, dx, depth) per corner
    gc=g(xm-21.0,3.2)*g(zr,6.0)
    dz+=side[0]*gc; dy-=side[2]*gc
    dx=-side[1]*gc*(1 if p.x>0 else -1)
    f=pin
    p.y-=dy*f*0.001; p.z+=dz*f*0.001; p.x+=dx*f*0.001
    v.co=Mi@p
    if sk is not None: sk[i].co=v.co
    n+=1
me.update()
bpy.context.view_layer.objects.active=o; o.select_set(True)
try: bpy.ops.mesh.customdata_custom_splitnormals_clear()
except Exception as e: print("clear normals failed",e)
me.shade_smooth()
print("R8SHAPE moved",n,cand)
bpy.ops.wm.save_as_mainfile(filepath=dst)
