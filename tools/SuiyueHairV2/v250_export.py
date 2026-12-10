"""E0.4-B3: export Basis + all shape-key deltas (Blender local units) of the official FBX import (A), E0.2-B (B) and B2-A (C) to raw float32 for the Unity verification. Read-only."""
import sys,os,json,hashlib; sys.path.insert(0,"D:/Unity Project/RailwayRenaissance/Library/HairV2")
import bpy,numpy as np
from common import load,FBX
ROOT="D:/Unity Project/RailwayRenaissance"; OUT=ROOT+"/Library/HairV2/E04D"
assert hashlib.sha256(open(FBX,"rb").read()).hexdigest()=="a2a0fcefb6a5e9051ee27291081dcb82bbbd0a7148cfccfce3be7ac0293554b1"
def grab(ob):
    kb=ob.data.shape_keys.key_blocks; n=len(ob.data.vertices); names=[k.name for k in kb]
    def arr(k):
        a=np.empty(n*3,np.float32); kb[k].data.foreach_get("co",a); return a.reshape(n,3).copy()
    B=arr("Basis"); return names,B,np.stack([arr(k)-B for k in names[1:]]),[k.value for k in kb]
ob,_=load(); nm,B,D,_=grab(ob); res={"A":(nm,B,D)}
for tag,p in (("B","E02B/Suiyue_E02B.blend"),("C","E04C/Suiyue_B2A_t2.blend")):
    bpy.ops.wm.open_mainfile(filepath=f"{ROOT}/Library/HairV2/{p}"); n2,B2,D2,_=grab(bpy.data.objects["Suiyue_Body"]); res[tag]=(n2,B2,D2)
info={}
for t,(n,B_,D_) in res.items():
    assert n==nm and np.array_equal(B_,B); 
    D_.astype("<f4").tofile(f"{OUT}/delta_{t}.bin"); info[t]={k:float(np.abs(D_[i]).max()) for i,k in enumerate(nm[1:])}
B.astype("<f4").tofile(f"{OUT}/basis.bin")
changed={t:[k for i,k in enumerate(nm[1:]) if not np.array_equal(res[t][2][i],D[i])] for t in "BC"}
json.dump(dict(names=nm,nverts=len(B),maxdelta=info,keys_differing_from_official=changed),open(OUT+"/export.json","w"),indent=1)
print("EXPORT",len(B),nm,changed)
