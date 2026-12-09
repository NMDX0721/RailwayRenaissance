import sys,os,json
import numpy as np, bpy
S=os.environ["S"]
def load(p):
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=p,use_anim=False)
    me=bpy.data.objects["Suiyue_Body"].data; n=len(me.vertices); KB=me.shape_keys.key_blocks
    def arr(k):
        a=np.empty(n*3,np.float32); k.data.foreach_get("co",a); return a.reshape(n,3)
    B=arr(KB[0]); return B,arr(KB["Knee_Flex_Left"])-B,n,bpy.data.objects["Suiyue_Body"].matrix_world
Bbb,Obb,n1,_=load(f"{S}/base_bb072b5d5.fbx"); Ba,Oa,n2,mw=load(f"{S}/base_a294e7163.fbx"); Bh,Oh,n3,_=load(f"{S}/base_head.fbx")
print("H counts",n1,n2,n3)
dB=Bbb-Ba   # old - new, local coords (m)
mask=(np.linalg.norm(Oa,axis=1)>5e-5)
print("H a294: contaminated verts",int(mask.sum()),"max |O|mm",round(float(np.linalg.norm(Oa,axis=1).max()*1000),3))
print("H a294: O == B_bb - B_a294 ? max abs diff mm over all verts",round(float(np.abs(Oa-dB).max()*1000),5),"; over contaminated",round(float(np.abs(Oa-dB)[mask].max()*1000),5))
print("H a294: Basis changed vs bb: verts",int((np.linalg.norm(dB,axis=1)>5e-5).sum()),"; changed but O==0:",int(((np.linalg.norm(dB,axis=1)>5e-5)&~mask).sum()))
# current vs a294 index mapping
m=min(n2,n3); same=np.linalg.norm(Bh[:m]-Ba[:m],axis=1)<1e-7
print("H head vs a294: same-index verts with identical Basis",int(same.sum()),"of",m)
ch=np.linalg.norm(Oh,axis=1)>5e-5
both=same&mask[:m]&ch[:m]
print("H head contaminated",int(ch.sum()),"; a294-contaminated with identical Basis still contaminated:",int(both.sum()),"/",int((same&mask[:m]).sum()),"; max |Oh-Oa| there mm",round(float(np.abs(Oh[:m]-Oa[:m])[both].max()*1000),5) if both.any() else None)
nm=(ch[:m]&~same); print("H head: contaminated verts whose Basis moved since a294 (no reliable index map):",int(nm.sum()),"; contaminated with index>=",m,":",int(ch[m:].sum()))
