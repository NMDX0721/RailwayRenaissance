# usage: blender -b -P measure_open.py -- file key [value]
import bpy,bmesh,sys,numpy as np,math
from mathutils import Vector
from mathutils.bvhtree import BVHTree
a=sys.argv[sys.argv.index("--")+1:]; f=a[0]; key=a[1]; val=float(a[2]) if len(a)>2 else 1.0
if f.endswith(".fbx"):
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=f,use_anim=False)
else: bpy.ops.wm.open_mainfile(filepath=f)
o=bpy.data.objects["Suiyue_Body"]; me=o.data; Mw=o.matrix_world; sk=me.shape_keys.key_blocks
n=len(me.vertices)
b=np.zeros(n*3); sk['Basis'].data.foreach_get('co',b); b=b.reshape(-1,3)
co=b.copy()
if key!="Basis":
    k=np.zeros(n*3); sk[key].data.foreach_get('co',k); co=b+(k.reshape(-1,3)-b)*val
M=np.array(Mw)[:3,:3]; T=np.array(Mw)[:3,3]
W=co@M.T+T; Wb=b@M.T+T
uv=me.uv_layers.active.data
def blk(poly):
    u=uv[poly.loop_start].uv; px=u.x*4096; py=(1-u.y)*4096
    if 2176<=px<=2368 and 1760<=py<=1840: return 1   # lip
    if 1264<=px<1284 and 160<=py<=224: return 2      # cav
    if 1284<=px<1304 and 160<=py<=224: return 3      # teeth
    if 1316<=px<1328 and 160<=py<=224: return 4      # tongue
    return 0
isn=np.zeros(n,np.int32)
if 'isnew' in me.attributes: me.attributes['isnew'].data.foreach_get('value',isn)
P=W.tolist(); L=[]; B=[]; isnp=[]
ZC=1.4887
sel=np.where((np.abs(W[:,0])<.07)&(np.abs(W[:,2]-ZC)<.07)&(W[:,1]<-.02))[0]; selset=set(sel.tolist())
for p in me.polygons:
    if all(v in selset for v in p.vertices):
        L.append(tuple(p.vertices)); B.append(blk(p)); isnp.append(any(isn[v] for v in p.vertices))
B=np.array(B)
bvh=BVHTree.FromPolygons(P,L,all_triangles=False)
# 1) frontal opening area + teeth visible area (orthographic rays along +y)
step=.0002; xs=np.arange(-.03,.03,step); zs=np.arange(ZC-.03,ZC+.03,step)
area=0; teeth=0
gaps={}
for x in xs:
    run=0
    for z in zs:
        h=bvh.ray_cast(Vector((x,-.2,z)),Vector((0,1,0)),.3)
        if h[0] is not None:
            c=B[h[2]]
            if c in (2,3,4): area+=1; run+=1
            if c==3: teeth+=1
    gaps[round(x*1e3,1)]=run*step*1e3
def gap_at(x0):
    ks=min(gaps,key=lambda k:abs(k-x0)); return gaps[ks]
res=dict(area_mm2=area*step*step*1e6,teeth_mm2=teeth*step*step*1e6,gap0=gap_at(0),gap8=(gap_at(8)+gap_at(-8))/2,gap14=(gap_at(14)+gap_at(-14))/2,gap19=(gap_at(19)+gap_at(-19))/2)
# 2) lip displacement vs Basis (lip block verts only)
lipv=set(); 
for p,bk in zip(me.polygons,[blk(p) for p in me.polygons]):
    pass
lv=np.zeros(n,bool)
for p in me.polygons:
    if blk(p)==1 and not any(isn[v] for v in p.vertices):
        for v in p.vertices: lv[v]=True
d=W-Wb
up=lv&(Wb[:,2]>ZC)&(np.abs(Wb[:,0])<.015); lo=lv&(Wb[:,2]<=ZC)&(np.abs(Wb[:,0])<.015)
res["upper_lip_max_disp_mm"]=float(np.linalg.norm(d[up],axis=1).max()*1e3) if up.any() else None
res["lower_lip_max_disp_mm"]=float(np.linalg.norm(d[lo],axis=1).max()*1e3) if lo.any() else None
res["upper_lip_mean_dz_mm"]=float(d[up][:,2].mean()*1e3) if up.any() else None
res["lower_lip_mean_dz_mm"]=float(d[lo][:,2].mean()*1e3) if lo.any() else None
# new-patch rim (isnew) displacement
nu=(isn==1)&(Wb[:,2]>ZC-.0012)&(Wb[:,2]<ZC+.0012)&(np.abs(Wb[:,0])<.004)
res["rim_verts_x<4mm_dz_mm"]=[round(float(x),2) for x in (d[nu][:,2]*1e3)[:6]]
# jaw: lower teeth displacement
tv=np.zeros(n,bool)
for p in me.polygons:
    if blk(p)==3:
        for v in p.vertices: tv[v]=True
lt=tv&(Wb[:,2]<ZC)
res["lower_teeth_mean_d_mm"]=[round(float(x),2) for x in d[lt].mean(axis=0)*1e3] if lt.any() else None
print("MEAS",f.split("/")[-1],key,val,res)
