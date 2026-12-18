import sys,json; sys.path.insert(0,'.')
from common import *; from diag import diagnose
body,hair=load(); hair.hide_render=True
bpy.ops.wm.obj_import(filepath=r"D:/Unity Project/RailwayRenaissance/Library/HairV2/fit_unity.obj",forward_axis='NEGATIVE_Z',up_axis='Y')
fit=[o for o in bpy.data.objects if o.type=="MESH" and o not in (body,hair)][-1]; fit.name="Hair_Fit"
import numpy as np
for nm,o in (("orig",hair),("fit",fit)):
    P=np.array([(o.matrix_world@v.co)[:] for v in o.data.vertices]); print("BB",nm,P.min(0).round(3),P.max(0).round(3))
R,loops=diagnose(fit,body,"official fit Suiyue_Hair_Fit (Unity mesh, welded by position)")
# weld count: unique positions
P=np.array([(fit.matrix_world@v.co)[:] for v in fit.data.vertices]); print("UNIQUEPOS",len(np.unique(np.round(P/1e-5).astype(np.int64),axis=0)))
print("DIAG",json.dumps(R)); json.dump(R,open("diag_fit.json","w"),indent=1)
