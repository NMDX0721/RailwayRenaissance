import sys,os,json; sys.path.insert(0,"D:/Unity Project/RailwayRenaissance/Library/HairV2")
import numpy as np, bpy
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=os.environ["FBXP"],use_anim=False)
body=bpy.data.objects["Suiyue_Body"]; me=body.data; n=len(me.vertices); KB=me.shape_keys.key_blocks
def arr(kb):
    a=np.empty(n*3,np.float32); kb.data.foreach_get("co",a); return a.reshape(n,3)
B=arr(KB[0]); Bw=np.array(body.matrix_world); Wp=(B@Bw[:3,:3].T)+Bw[:3,3]
D={k.name:(arr(k)-B)@Bw[:3,:3].T for k in KB[1:]}
lip=np.where((np.linalg.norm(D["Mouth_A"],axis=1)*1000>1.0)&(Wp[:,2]<1.52)&(Wp[:,2]>1.44))[0]
print("E01B lipregion verts",len(lip),"z/y range",[round(float(c),3) for c in Wp[lip].min(0)],[round(float(c),3) for c in Wp[lip].max(0)])
out={}
for k,d in D.items():
    m=np.linalg.norm(d[lip],axis=1)*1000; allm=np.linalg.norm(d,axis=1)*1000
    out[k]=dict(lip_mean=round(float(m.mean()),3),lip_p99=round(float(np.percentile(m,99)),3),lip_max=round(float(m.max()),3),total_moving=int((allm>0.05).sum()))
for k,v in out.items(): print("E01B",k,v)
# are non-mouth offsets identical across keys?
nm=[k for k in D if not k.startswith("Mouth")  and not k.startswith("Blink")]
ref=D[nm[0]][lip]; print("E01B identical-to-first (max diff mm) for non-mouth keys:",{k:round(float(np.abs(D[k][lip]-ref).max()*1000),4) for k in nm})
