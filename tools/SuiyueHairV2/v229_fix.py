"""EarLab E0.2-A: remove the shared lip offset from Blink / Blink_L / Blink_R only (experiment copy, original FBX untouched).
Usage: FBXP=<fbx> OUTD=<dir> blender -b -P v229_fix.py   (offset field is re-derived from the FBX itself: verts where the 9 non-mouth,
non-blink keys carry an identical non-zero delta; Basis and every other key are left bit-identical)."""
import sys,os,json,hashlib,subprocess; sys.path.insert(0,"D:/Unity Project/RailwayRenaissance/Library/HairV2")
import numpy as np, bpy
from mathutils import Vector
FBXP=os.environ["FBXP"]; OUTD=os.environ["OUTD"]; os.makedirs(OUTD,exist_ok=True)
sha=hashlib.sha256(open(FBXP,"rb").read()).hexdigest()
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=FBXP,use_anim=False)
ob=bpy.data.objects["Suiyue_Body"]; me=ob.data; n=len(me.vertices); KB=me.shape_keys.key_blocks
Mw=np.array(ob.matrix_world)[:3,:3]; T=np.array(ob.matrix_world)[:3,3]
def arr(k):
    a=np.empty(n*3,np.float32); k.data.foreach_get("co",a); return a.reshape(n,3).copy()
keys=[k.name for k in KB]; orig={k:arr(KB[k]) for k in keys}
B=orig["Basis"]; W=B@Mw.T+T
Dl={k:orig[k]-B for k in keys[1:]}                       # local deltas
SHARED=["Knee_Flex_Left","Knee_Flex_Right","Eye_Smile","Eye_Wide","Brow_Up","Brow_Angry","Brow_Sad","Middle_Web_Left","Middle_Web_Right"]
ref=Dl["Knee_Flex_Left"]; ident=np.ones(n,bool)
for k in SHARED[1:]: ident&=(np.abs(Dl[k]-ref).max(axis=1)<1e-7)
C=ident&(np.linalg.norm(ref,axis=1)>2e-7)&(W[:,2]>1.30)
O=np.zeros((n,3),np.float32); O[C]=ref[C]
Ow=O@Mw.T
rep={"fbx":FBXP,"sha256":sha,"git_last_commit_for_file":subprocess.run(["git","-C","D:/Unity Project/RailwayRenaissance","log","-1","--format=%h","--","Assets/Models/Characters/Suiyue/Suiyue_Meshy_Base.fbx"],capture_output=True,text=True).stdout.strip(),
 "repo_head":subprocess.run(["git","-C","D:/Unity Project/RailwayRenaissance","rev-parse","--short","HEAD"],capture_output=True,text=True).stdout.strip(),
 "verts":n,"faces":len(me.polygons),"shape_keys":len(keys)}
mo=np.linalg.norm(O,axis=1)*1000
rep["offset_field"]=dict(verts=int(C.sum()),max_mm=round(float(mo.max()),3),mean_mm=round(float(mo[C].mean()),3),world_abs_max_xyz_mm=[round(float(np.abs(Ow[:,i]).max()*1000),3) for i in range(3)],
  bbox_world=[[round(float(c),3) for c in W[C].min(0)],[round(float(c),3) for c in W[C].max(0)]],
  knee_head_nonzero=int(((np.linalg.norm(ref,axis=1)>2e-7)&(W[:,2]>1.30)).sum()),identical_in_all_9=int((ident&(W[:,2]>1.30)&(np.linalg.norm(ref,axis=1)>2e-7)).sum()))
# overlap with eyelid region (E0 eye box) & does blink move C verts by more than O?
eye=(W[:,2]>1.545)&(W[:,2]<1.64)&(W[:,1]>-0.085)&(W[:,1]<-0.035)&(np.abs(W[:,0])>0.015)&(np.abs(W[:,0])<0.075)
rep["offset_field"]["verts_in_eye_box"]=int((C&eye).sum())
Blink3=["Blink","Blink_L","Blink_R"]
leg={k:np.linalg.norm(Dl[k][C]-O[C],axis=1)*1000 for k in Blink3}
rep["legit_remainder_on_C_after_subtract_mm"]={k:dict(max=round(float(v.max()),4),mean=round(float(v.mean()),4),verts_gt0p05=int((v>0.05).sum())) for k,v in leg.items()}
# --- stats helpers
lip=np.where((np.linalg.norm(Dl["Mouth_A"],axis=1)*1000>1.0)&(W[:,2]<1.52)&(W[:,2]>1.44))[0]
def lipstat(d):
    m=np.linalg.norm(d[lip],axis=1)*1000; return dict(mean=round(float(m.mean()),4),p99=round(float(np.percentile(m,99)),4),max=round(float(m.max()),4))
def resid(dB,dL,dR):
    r=np.linalg.norm(dB-dL-dR,axis=1)*1000; return dict(max_mm=round(float(r.max()),4),gt0p01=int((r>0.01).sum()),gt0p1=int((r>0.1).sum()),argmax=int(r.argmax()))
before=dict(lip={k:lipstat(Dl[k]) for k in Blink3},lip_L_plus_R=lipstat(Dl["Blink_L"]+Dl["Blink_R"]),resid=resid(Dl["Blink"],Dl["Blink_L"],Dl["Blink_R"]))
# --- renders BEFORE
from common import setup_render,shoot
for o in bpy.data.objects:
    if o.type=="MESH" and o is not ob: o.hide_render=True
mt=bpy.data.materials.new("g"); mt.diffuse_color=(.82,.82,.84,1); me.materials.clear(); me.materials.append(mt)
sc=bpy.context.scene; cam=setup_render(700,700)
VIEWS={"eyeF":(0,Vector((0,-0.06,1.565)),0.17),"eyeL":(-60,Vector((-0.045,-0.07,1.565)),0.12),"mouth":(0,Vector((0,-0.07,1.47)),0.09),"mouth45":(45,Vector((0,-0.07,1.47)),0.09)}
def render(tag):
    for w in (0.0,0.5,1.0):
        KB["Blink_L"].value=w; KB["Blink_R"].value=w
        for vn,(y,Tc,s) in VIEWS.items(): shoot(cam,Tc,s,y,0,f"{OUTD}/{tag}_{vn}_w{int(w*100)}.png")
    KB["Blink_L"].value=0; KB["Blink_R"].value=0
render("before")
# --- APPLY (only 3 keys, only C verts)
new={}
for k in Blink3:
    a=orig[k].copy(); a[C]-=O[C]; new[k]=a; KB[k].data.foreach_set("co",a.ravel()); 
me.update()
Dn={k:new[k]-B for k in Blink3}
after=dict(lip={k:lipstat(Dn[k]) for k in Blink3},lip_L_plus_R=lipstat(Dn["Blink_L"]+Dn["Blink_R"]),resid=resid(Dn["Blink"],Dn["Blink_L"],Dn["Blink_R"]))
# remaining residual location
r=np.linalg.norm(Dn["Blink"]-Dn["Blink_L"]-Dn["Blink_R"],axis=1)*1000
after["resid_locations_top"]=[dict(i=int(i),world=[round(float(c),4) for c in W[i]],mm=round(float(r[i]),4)) for i in np.argsort(-r)[:5]]
rep["before"]=before; rep["after"]=after
render("after")
# --- integrity
chg=[]; ok={}
for k in keys:
    cur=arr(KB[k]); same=np.array_equal(cur,orig[k]); ok[k]=same
    if not same: chg.append((k,int((np.abs(cur-orig[k]).max(axis=1)>0).sum()),round(float(np.abs(cur-orig[k]).max()*1000),4)))
rep["integrity"]=dict(keys_unchanged=[k for k,v in ok.items() if v],keys_changed=chg,basis_identical=ok["Basis"],
  mesh_vertices_identical=bool(np.array_equal(np.array([tuple(v.co) for v in me.vertices],np.float32),B)),
  changed_verts_subset_of_C=bool(all(((np.abs(arr(KB[k])-orig[k]).max(axis=1)>0)<=C).all() for k in Blink3)),
  mouth_keys_unchanged=all(ok[k] for k in keys if k.startswith("Mouth_")))
h=lambda a: hashlib.sha1(np.ascontiguousarray(a).tobytes()).hexdigest()[:12]
loops=np.empty(len(me.loops),np.int32); me.loops.foreach_get("vertex_index",loops); ps=np.empty(len(me.polygons),np.int32); me.polygons.foreach_get("loop_start",ps)
uvh=[]; 
for uv in me.uv_layers:
    u=np.empty(len(me.loops)*2,np.float32); uv.data.foreach_get("uv",u); uvh.append((uv.name,h(u)))
vg=[]; 
for g in ob.vertex_groups: vg.append(g.name)
wsum=0.0; wcnt=0
wl=[]
for v in me.vertices:
    for g in v.groups: wl.append((v.index,g.group,round(g.weight,6)))
rep["integrity"]["topology_hash"]=dict(loops=h(loops),poly_starts=h(ps),n_edges=len(me.edges),n_polys=len(me.polygons),n_loops=len(me.loops))
rep["integrity"]["uv_hash"]=uvh; rep["integrity"]["vertex_groups"]=len(vg); rep["integrity"]["skin_weight_hash"]=hashlib.sha1(str(wl).encode()).hexdigest()[:12]; rep["integrity"]["objects"]=[o.name+":"+o.type for o in bpy.data.objects]
rep["integrity"]["fbx_file_sha256_unchanged"]=hashlib.sha256(open(FBXP,"rb").read()).hexdigest()==sha
rep["other_keys_with_same_shared_offset"]=SHARED
# --- save experiment assets
np.savez_compressed(f"{OUTD}/blink_offset_patch.npz",indices=np.where(C)[0].astype(np.int32),offset_local=O[C],base_sha256=sha,verts=n)
json.dump(rep,open(f"{OUTD}/e02a_report.json","w"),indent=1,default=float)
bpy.ops.wm.save_as_mainfile(filepath=f"{OUTD}/Suiyue_E02A.blend")
print("F",json.dumps({k:rep[k] for k in ("offset_field","legit_remainder_on_C_after_subtract_mm","before","after","integrity")},default=float))
