"""diagnostic side view (x>=0 half, seen from the cut plane): part-coloured polygons. args: fbx out.npz pose weight  (plotting is done by plot_diag.py)"""
import sys, bpy, numpy as np
a=sys.argv[sys.argv.index("--")+1:]; src,out,pose,wt=a[0],a[1],a[2],float(a[3])
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=src, use_anim=False)
b=bpy.data.objects["Suiyue_Body"]
for k in b.data.shape_keys.key_blocks[1:]: k.value=0
if pose!="rest": b.data.shape_keys.key_blocks["Mouth_"+pose].value=wt
dg=bpy.context.evaluated_depsgraph_get(); m=bpy.data.meshes.new_from_object(b.evaluated_get(dg)); Mw=b.matrix_world
P=np.array([tuple(Mw@v.co) for v in m.vertices]); uv=m.uv_layers.active.data
def part(u,v):
    px,py=u*4096,(1-v)*4096
    if 2176<=px<=2368 and 1760<=py<=1840: return 1
    if 1264<=px<1284 and 160<=py<=224: return 3
    if 1284<=px<1304 and 160<=py<=224: return 4
    if 1316<=px<1328 and 160<=py<=224: return 5
    return 0
polys=[];cls=[];xs=[];idx=[]
for p in m.polygons:
    vs=list(p.vertices); q=P[vs]; c=q.mean(0)
    if c[0]<-0.0002 or c[1]>-0.02 or c[2]<1.455 or c[2]>1.52 or c[1]<-0.100: continue
    k=part(*uv[p.loop_start].uv)
    if k==1: k=1 if c[1]<-0.0790 else 2          # 1 outer lip, 2 lining
    polys.append(q[:,[1,2]]); cls.append(k); xs.append(c[0]); idx.append(p.index)
np.savez(out, polys=np.array(polys,dtype=object), cls=np.array(cls), xs=np.array(xs), idx=np.array(idx))
print("DIAG2", len(polys))
