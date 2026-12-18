import sys, bpy, numpy as np
src=sys.argv[sys.argv.index("--")+1]
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=src, use_anim=False)
b=bpy.data.objects["Suiyue_Body"]; Mw=b.matrix_world; me=b.data; kb=me.shape_keys.key_blocks
uv=me.uv_layers.active.data
lipv=set()
for p in me.polygons:
    u=uv[p.loop_start].uv; px,py=u.x*4096,(1-u.y)*4096
    if 2176<=px<=2368 and 1760<=py<=1840: lipv.update(p.vertices)
R=np.array([tuple(Mw@kb["Basis"].data[i].co) for i in lipv]); idx=list(lipv)
up=[(i,r) for i,r in zip(idx,R) if abs(r[0])<.012 and r[2]>1.4885 and r[1]<-.0775]
print("UPPERLIP verts",len(up))
for k in ("Mouth_A","Mouth_O","Mouth_I","Mouth_E","Mouth_U"):
    d=np.array([np.array(tuple(Mw@kb[k].data[i].co))-r for i,r in up])
    print("KEY",k,"mean dy %.2f dz %.2f mm | max forward %.2f | min forward %.2f"%(d[:,1].mean()*1e3,d[:,2].mean()*1e3,-d[:,1].min()*1e3,-d[:,1].max()*1e3))
# rim row only: lowest z in upper lip per column
