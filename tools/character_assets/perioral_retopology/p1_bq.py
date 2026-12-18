import sys,bpy,bmesh,math,numpy as np
bpy.ops.wm.open_mainfile(filepath=sys.argv[sys.argv.index("--")+1])
b=bpy.data.objects["Suiyue_Body"]; me=b.data; Mw=b.matrix_world
bm=bmesh.new(); bm.from_mesh(me); il=bm.verts.layers.int.get("isnew")
new=[f for f in bm.faces if any(v[il]==1 for v in f.verts)]
tri=[f for f in new if len(f.verts)==3]; quad=[f for f in new if len(f.verts)==4]
def minang(f):
    ps=[Mw@v.co for v in f.verts]; a=[]
    for i in range(3):
        u=(ps[i-1]-ps[i]).normalized(); w=(ps[(i+1)%3]-ps[i]).normalized(); a.append(math.degrees(math.acos(max(-1,min(1,u.dot(w))))))
    return min(a)
def aspect(f):
    ls=[e.calc_length() for e in f.edges]; return max(ls)/max(min(ls),1e-9)
ma=np.array([minang(f) for f in tri]); asp=np.array([aspect(f) for f in tri])
print("BQ new faces",len(new),"tris",len(tri),"quads",len(quad))
print("BQ tris min-angle <10deg:",int((ma<10).sum()),"<20deg:",int((ma<20).sum()),"median %.1f"%np.median(ma),"aspect>6:",int((asp>6).sum()),"max aspect %.1f"%asp.max())
qa=[]
for f in quad:
    ps=[Mw@v.co for v in f.verts]; ang=[]
    for i in range(4):
        u=(ps[i-1]-ps[i]).normalized(); w=(ps[(i+1)%4]-ps[i]).normalized(); ang.append(math.degrees(math.acos(max(-1,min(1,u.dot(w))))))
    qa.append(min(ang))
qa=np.array(qa); print("BQ quads min-angle <20:",int((qa<20).sum()),"<45:",int((qa<45).sum()),"median %.1f"%np.median(qa))
dl=bm.verts.layers.deform.active
nv=[v for v in bm.verts if v[il]==1]
print("BQ new verts",len(nv),"without weights",sum(1 for v in nv if len(v[dl])==0))
bad=0
for f in new:
    for l in f.loops:
        u=l[bm.loops.layers.uv.active].uv
        if not (0<=u.x<=1 and 0<=u.y<=1): bad+=1
print("BQ loops with UV outside 0..1",bad)
print("BQ shape keys",len(me.shape_keys.key_blocks))
# max distance between a new vert's rest and the same vert's key coordinates (should be 0 delta)
mx=0
for v in nv[:200]:
    for sl in bm.verts.layers.shape.values():
        mx=max(mx,(v[sl]-v.co).length)
print("BQ new verts key delta max (m)",mx)
# export / reimport check
bpy.ops.export_scene.fbx(filepath=sys.argv[sys.argv.index("--")+1].replace(".blend","_export.fbx"),use_selection=False,add_leaf_bones=False,bake_anim=False,object_types={'MESH','ARMATURE'},mesh_smooth_type='FACE')
print("BQ export ok")
