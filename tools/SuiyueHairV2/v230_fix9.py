"""EarLab E0.2-B: remove the shared lip offset from the 9 remaining non-mouth keys (experiment copy only).
Input: E0.2-A experiment blend (Blink keys already fixed) via BLEND, original FBX via FBXP (hash/vertex check only), OUTD.
Offset field C/O is re-derived from the blend itself (9 keys identical & non-zero in head region). Basis, topology, UV, skin, Mouth_*, Blink* untouched."""
import sys,os,json,hashlib; sys.path.insert(0,"D:/Unity Project/RailwayRenaissance/Library/HairV2")
import numpy as np, bpy
from mathutils import Vector
BLEND=os.environ["BLEND"]; FBXP=os.environ["FBXP"]; OUTD=os.environ["OUTD"]; os.makedirs(OUTD,exist_ok=True)
EXPECT=os.environ.get("EXPECT_SHA","a2a0fcefb6a5e9051ee27291081dcb82bbbd0a7148cfccfce3be7ac0293554b1")
sha=hashlib.sha256(open(FBXP,"rb").read()).hexdigest(); assert sha==EXPECT,"FBX changed (mouth session?) - re-derive baseline, do not reuse patch"
bpy.ops.wm.open_mainfile(filepath=BLEND)
ob=bpy.data.objects["Suiyue_Body"]; me=ob.data; n=len(me.vertices); KB=me.shape_keys.key_blocks; assert n==232351
Mw=np.array(ob.matrix_world)[:3,:3]; T=np.array(ob.matrix_world)[:3,3]
def arr(k):
    a=np.empty(n*3,np.float32); k.data.foreach_get("co",a); return a.reshape(n,3).copy()
keys=[k.name for k in KB]; base={k:arr(KB[k]) for k in keys}   # E0.2-A baseline
B=base["Basis"]; W=B@Mw.T+T; D={k:base[k]-B for k in keys[1:]}
NINE=["Knee_Flex_Left","Knee_Flex_Right","Eye_Smile","Eye_Wide","Brow_Up","Brow_Angry","Brow_Sad","Middle_Web_Left","Middle_Web_Right"]
BL=["Blink","Blink_L","Blink_R"]; MOUTH=[k for k in keys if k.startswith("Mouth_")]
ref=D["Knee_Flex_Left"]; ident=np.ones(n,bool)
for k in NINE[1:]: ident&=(np.abs(D[k]-ref).max(axis=1)<1e-7)
C=ident&(np.linalg.norm(ref,axis=1)>2e-7)&(W[:,2]>1.30); O=np.zeros((n,3),np.float32); O[C]=ref[C]
rep=dict(fbx_sha256=sha,verts=n,field_verts=int(C.sum()),field_max_mm=round(float(np.linalg.norm(O,axis=1).max()*1000),3))
lip=np.where((np.linalg.norm(D["Mouth_A"],axis=1)*1000>1.0)&(W[:,2]<1.52)&(W[:,2]>1.44))[0]
bbox=(W[:,0]>-0.04)&(W[:,0]<0.04)&(W[:,1]>-0.09)&(W[:,1]<-0.055)&(W[:,2]>1.465)&(W[:,2]<1.50)
def mm(d,idx): return np.linalg.norm(d[idx],axis=1)*1000
def st(d,idx): m=mm(d,idx); return dict(mean=round(float(m.mean()),4),p99=round(float(np.percentile(m,99)),4),max=round(float(m.max()),4))
# original (pre-A) deltas for the "before" column = baseline + O on C (Blink keys: add O back)
orig={k:D[k] for k in NINE}
for k in BL: orig[k]=D[k]+O
# ---- baseline stats (before E0.2-B) per key: lip band + whole offset field
rep["before"]={k:dict(lip=st(D[k],lip),field=st(D[k],np.where(C)[0])) for k in NINE}
# ---- apply
new={}
for k in NINE:
    a=base[k].copy(); a[C]-=O[C]; new[k]=a; KB[k].data.foreach_set("co",a.ravel())
me.update()
Dn={k:new[k]-B for k in NINE}
rep["after"]={k:dict(lip=st(Dn[k],lip),field=st(Dn[k],np.where(C)[0])) for k in NINE}
# non-target verts: identical bitwise, and per key legit remainder stats
rep["per_key"]={}
for k in NINE:
    chg=np.abs(new[k]-base[k]).max(axis=1)>0; out=~C
    legit=np.linalg.norm(Dn[k],axis=1)*1000
    rep["per_key"][k]=dict(changed_verts=int(chg.sum()),changed_outside_field=int((chg&out).sum()),
        nonzero_verts_outside_field_unchanged=int(((np.linalg.norm(base[k]-B,axis=1)>2e-7)&out).sum()),
        legit_nonzero_verts_total=int((legit>2e-4).sum()),legit_max_mm=round(float(legit.max()),3),
        residual_in_bbox_mm_max=round(float(legit[bbox&~C].max()) if (bbox&~C).any() else 0,4),
        in_bbox_outside_field_nonzero=int((bbox&~C&(legit>2e-4)).sum()))
# ---- integrity
cur={k:arr(KB[k]) for k in keys}
rep["integrity"]=dict(basis_identical=bool(np.array_equal(cur["Basis"],base["Basis"])),
  blink_unchanged_vs_E02A=all(np.array_equal(cur[k],base[k]) for k in BL),
  mouth_unchanged=all(np.array_equal(cur[k],base[k]) for k in MOUTH),
  changed_keys=[k for k in keys if not np.array_equal(cur[k],base[k])],
  mesh_vertices_identical=bool(np.array_equal(np.array([tuple(v.co) for v in me.vertices],np.float32),B)),
  blink_vs_LR_resid_max_mm=round(float(np.linalg.norm(Dn_b:=(cur["Blink"]-B)-(cur["Blink_L"]-B)-(cur["Blink_R"]-B),axis=1).max()*1000),5),
  n_polys=len(me.polygons),n_loops=len(me.loops),vertex_groups=len(ob.vertex_groups))
# ---- combos: sum of weighted deltas in lip band  (original / E0.2-A baseline / E0.2-B)
newD={**{k:D[k] for k in keys[1:]},**Dn}
COMBOS={"Blink+Eye_Smile":{"Blink":1,"Eye_Smile":1},"Blink+Brow_Up":{"Blink":1,"Brow_Up":1},"Blink+Brow_Angry":{"Blink":1,"Brow_Angry":1},"Blink+Brow_Sad":{"Blink":1,"Brow_Sad":1},
  "BlinkL+BlinkR+Eye_Wide":{"Blink_L":1,"Blink_R":1,"Eye_Wide":1},"Eye_Smile+Brow_Up+Eye_Wide":{"Eye_Smile":1,"Brow_Up":1,"Eye_Wide":1}}
origD={**{k:D[k] for k in keys[1:]},**orig}
def comb(ws,src): return sum(w*src[k] for k,w in ws.items())
rep["combos_lip_band_mm"]={}
for name,ws in COMBOS.items():
    rep["combos_lip_band_mm"][name]={t:st(comb(ws,s),lip) for t,s in (("original_FBX",origD),("after_E02A",D),("after_E02B",newD))}
    rep["combos_lip_band_mm"][name]["field_max_after_E02B"]=st(comb(ws,newD),np.where(C)[0])["max"]
# ---- renders
from common import setup_render,shoot
for o in bpy.data.objects:
    if o.type=="MESH" and o is not ob: o.hide_render=True
sc=bpy.context.scene
for o in list(bpy.data.objects):
    if o.type=="CAMERA": bpy.data.objects.remove(o)
cam=setup_render(700,700)
VIEWS={"mouth":(0,Vector((0,-0.07,1.47)),0.09),"face":(0,Vector((0,-0.06,1.54)),0.2)}
SHOTS={"Eye_Smile":{"Eye_Smile":1},"Brow_Up":{"Brow_Up":1},"Eye_Wide":{"Eye_Wide":1},"Blink+Eye_Smile":{"Blink_L":1,"Blink_R":1,"Eye_Smile":1},"Blink+Brow_Up":{"Blink_L":1,"Blink_R":1,"Brow_Up":1},"BlinkLR+Eye_Wide":{"Blink_L":1,"Blink_R":1,"Eye_Wide":1}}
def setw(ws):
    for k in KB:
        if k.name!="Basis": k.value=0
    for k,w in ws.items(): KB[k].value=w
def render(tag):
    for s,ws in SHOTS.items():
        setw(ws)
        for vn,(y,Tc,sz) in VIEWS.items(): shoot(cam,Tc,sz,y,0,f"{OUTD}/{tag}_{s}_{vn}.png")
    setw({})
# before state = baseline values
for k in NINE: KB[k].data.foreach_set("co",base[k].ravel())
me.update(); render("before")
for k in NINE: KB[k].data.foreach_set("co",new[k].ravel())
me.update(); render("after")
setw({})
# final state integrity again after render toggling
rep["integrity"]["final_changed_keys_vs_E02A"]=[k for k in keys if not np.array_equal(arr(KB[k]),base[k])]
np.savez_compressed(f"{OUTD}/shared_offset_patch_9keys.npz",indices=np.where(C)[0].astype(np.int32),offset_local=O[C],base_fbx_sha256=sha,verts=n,keys=np.array(NINE+BL))
json.dump(rep,open(f"{OUTD}/e02b_report.json","w"),indent=1,default=float)
bpy.ops.wm.save_as_mainfile(filepath=f"{OUTD}/Suiyue_E02B.blend")
print("F",json.dumps(rep,default=float))
