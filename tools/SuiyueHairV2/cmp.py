import sys; sys.path.insert(0,'.')
from common import *
import numpy as np
from mathutils.kdtree import KDTree
body,hair=load(); hair.hide_render=True
bpy.ops.wm.obj_import(filepath=r"D:/Unity Project/RailwayRenaissance/Library/HairV2/fit_unity.obj",forward_axis='NEGATIVE_Z',up_axis='Y')
fit=[o for o in bpy.data.objects if o.type=="MESH" and o not in (body,hair)][-1]
kd=KDTree(len(hair.data.vertices)); 
for v in hair.data.vertices: kd.insert(hair.matrix_world@v.co,v.index)
kd.balance(); d=[]
for v in fit.data.vertices: d.append(kd.find(fit.matrix_world@v.co)[2])
d=np.array(d); print("CMP maxdist_mm",d.max()*1000,"p99",np.percentile(d,99)*1000,"frac>0.1mm",(d>1e-4).mean())
print("VG",[g.name for g in hair.vertex_groups][:10],len(hair.vertex_groups),"shapekeys",hair.data.shape_keys)
