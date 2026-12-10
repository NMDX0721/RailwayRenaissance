"""E0.4-B2 step 2: functional analysis of the LEFT eye (x>0) on E0.2-B. Read-only. Prints piece table, renders island-coloured diagnostic."""
import sys,os,json,numpy as np,bpy
sys.path.insert(0,"D:/Unity Project/RailwayRenaissance/Library/HairV2")
from collections import Counter
from mathutils import Vector
from common import setup_render,shoot
OUT="D:/Unity Project/RailwayRenaissance/Library/HairV2/E04C"
bpy.ops.wm.open_mainfile(filepath="D:/Unity Project/RailwayRenaissance/Library/HairV2/E02B/Suiyue_E02B.blend")
ob=bpy.data.objects["Suiyue_Body"]; me=ob.data; n=len(me.vertices); KB=me.shape_keys.key_blocks
Mw=np.array(ob.matrix_world)[:3,:3]; T=np.array(ob.matrix_world)[:3,3]
def arr(k):
    a=np.empty(n*3,np.float32); KB[k].data.foreach_get("co",a); return a.reshape(n,3).copy()
B=arr("Basis"); W=B@Mw.T+T; DB=(arr("Blink")-B)@Mw.T*1000
ed=np.empty(len(me.edges)*2,np.int32); me.edges.foreach_get("vertices",ed); ed=ed.reshape(-1,2)
me.calc_loop_triangles(); tri=np.empty(len(me.loop_triangles)*3,np.int32); me.loop_triangles.foreach_get("vertices",tri); tri=tri.reshape(-1,3)
tp=np.empty(len(me.loop_triangles),np.int32); me.loop_triangles.foreach_get("polygon_index",tp)
pm=np.load("D:/Unity Project/RailwayRenaissance/Library/HairV2/E04C/slot_pm.npz")["pm"]; tm=pm[tp]   # E02B blend lost slot ids; FBX import has identical topology
par=np.arange(n)
def find(x):
    while par[x]!=x: par[x]=par[par[x]]; x=par[x]
    return x
for a,b in ed.tolist():
    ra,rb=find(a),find(b)
    if ra!=rb: par[ra]=rb
isl=np.array([find(i) for i in range(n)]); _,isl=np.unique(isl,return_inverse=True)
s1=np.zeros(n,bool); s1[tri[tm==1].ravel()]=True
# slot1 (eye disc) verts, left
print("slot1 total",int(s1.sum()),"islands",len(set(isl[s1].tolist())),"bbox",np.round(W[s1].min(0)*1000) if s1.any() else None,np.round(W[s1].max(0)*1000) if s1.any() else None, "polys with mat1",int((pm==1).sum()))
m1=s1&(W[:,0]>0)
pass
# region of interest
R=(W[:,0]>0.005)&(W[:,0]<0.08)&(W[:,1]<-0.03)&(W[:,2]>1.51)&(W[:,2]<1.62)
rows=[]
for i,c in Counter(isl[R].tolist()).most_common(14):
    m=(isl==i); mr=m&R
    rows.append((i,int(m.sum()),c,np.round(W[mr].mean(0)*1000,1).tolist(),np.round(W[mr].min(0)*1000).tolist(),np.round(W[mr].max(0)*1000).tolist(),round(float((np.linalg.norm(DB[mr],axis=1)>1).mean()),2),np.round(DB[mr].mean(0),1).tolist(),bool(s1[m].any())))
for r in rows: print("ISL",r)
# colour diagnostics
for o in bpy.data.objects:
    if o.type=="MESH" and o is not ob: o.hide_render=True
for o in list(bpy.data.objects):
    if o.type=="CAMERA": bpy.data.objects.remove(o)
rng=np.random.RandomState(3); pal=rng.rand(isl.max()+1,3)*0.8+0.15
big=[r[0] for r in rows[:8]]
col=np.full((n,4),(.75,.75,.75,1.0)); 
for i,idx in enumerate(big): col[isl==idx,:3]=[(1,.2,.2),(.2,.7,.2),(.2,.3,1),(1,.8,0),(0,.8,.8),(.8,.2,.8),(1,.5,0),(.5,.3,.1)][i]
col[s1]=(1,1,1,1)
ca=me.color_attributes.new("isl","FLOAT_COLOR","POINT"); ca.data.foreach_set("color",col.astype(np.float32).ravel())
cam=setup_render(900,700); bpy.context.scene.display.shading.color_type="VERTEX"
for t in (0,1):
    for k in KB:
        if k.name!="Basis": k.value=0
    KB["Blink"].value=t; shoot(cam,Vector((0.045,-0.06,1.565)),0.10,0,0,f"{OUT}/pieces_front_{t}.png"); shoot(cam,Vector((0.045,-0.06,1.565)),0.10,90,0,f"{OUT}/pieces_side_{t}.png")
