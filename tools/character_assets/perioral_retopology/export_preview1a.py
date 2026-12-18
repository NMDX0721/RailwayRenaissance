# R8-Preview.1a: same as export_preview1.py plus the vertex-colour fix (see docs/for-ai/SUIYUE_R8_PREVIEW1.md, root cause).
# usage: blender -b --factory-startup -P export_preview1a.py -- r8A3.blend out.fbx
# Same FBX export recipe as the R7.2 pipeline (rebuild_suiyue_mouth.py): n-gons triangulated, FACE smoothing, tspace, no leaf bones, STRIP paths.
import bpy,bmesh,sys
a=sys.argv[sys.argv.index("--")+1:]; bpy.ops.wm.open_mainfile(filepath=a[0])
for o in bpy.context.scene.objects:
    if o.type=="MESH":
        me=o.data; bm=bmesh.new(); bm.from_mesh(me)
        ng=[f for f in bm.faces if len(f.verts)>3]; print("EXP",o.name,"ngons+quads",len(ng))
        bm.free()
# triangulate n-gons only (>4 verts); quads stay as in R7.2 export (importer triangulates quads consistently)
for o in bpy.context.scene.objects:
    if o.type=="MESH" and o.name=="Suiyue_Body":
        bm=bmesh.new(); bm.from_mesh(o.data); ng=[f for f in bm.faces if len(f.verts)>4]
        bmesh.ops.triangulate(bm,faces=ng,quad_method='BEAUTY',ngon_method='BEAUTY'); print("EXP triangulated",len(ng))
        bm.to_mesh(o.data); bm.free(); o.data.update()

# --- Preview.1a fix: the perioral patch built in Blender carried the default WHITE colour (1,1,1,1) on its corners. In the
# Suiyue_Toon shader vertex colour R = faceMask and G = hairMask, so the patch was shaded as "hair" (hair shadow tint, spec,
# angel ring, body normal strength). The rest of the face is (0,0,0,*). Recolour every white corner (all of them lie inside
# the mouth region, bbox |x|<0.036 m, z 1.468..1.505) to the surrounding skin value (0,0,0,1).
ob=bpy.data.objects["Suiyue_Body"]; me=ob.data; ca=me.color_attributes["Color"]; nfix=0
for l in me.loops:
    c=ca.data[l.index].color
    if c[0]>.99 and c[1]>.99 and c[2]>.99:
        ca.data[l.index].color=(0.0,0.0,0.0,1.0); nfix+=1
me.update(); print("EXP recoloured white corners",nfix)
bpy.ops.object.select_all(action="DESELECT")
for o in bpy.context.scene.objects:
    o.hide_set(False); o.select_set(True)
bpy.ops.export_scene.fbx(filepath=a[1],use_selection=True,object_types={"ARMATURE","MESH"},use_mesh_modifiers=False,mesh_smooth_type="FACE",use_tspace=True,add_leaf_bones=False,bake_anim=False,path_mode="STRIP")
print("EXPORTED")
