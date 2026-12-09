import sys,os
import numpy as np, bpy
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=os.environ["FBXP"],use_anim=False)
me=bpy.data.objects["Suiyue_Body"].data; n=len(me.vertices); KB=me.shape_keys.key_blocks
def arr(k):
    a=np.empty(n*3,np.float32); k.data.foreach_get("co",a); return a.reshape(n,3)
B=arr(KB[0]); d=(arr(KB["Knee_Flex_Left"])-B)*1000; m=np.linalg.norm(d,axis=1)
face=B[:,2]*0  # local coords differ; use mesh-local z via world matrix
Bw=np.array(bpy.data.objects["Suiyue_Body"].matrix_world); W=B@Bw[:3,:3].T+Bw[:3,3]
f=(W[:,2]>1.30)
print("SCAN",os.environ["TAG"],"verts",n,"knee_delta_in_head: n>0.05mm",int((m[f]>0.05).sum()),"max",round(float(m[f].max()),3))
