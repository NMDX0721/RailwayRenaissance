import sys, math, bpy
from mathutils import Vector
a=sys.argv[sys.argv.index("--")+1:]; fbx,pre=a[0],a[1]; poses=a[2].split(",") if len(a)>2 else ["rest","A"]
views=a[3].split(",") if len(a)>3 else ["side","q45","front","up"]
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=fbx,use_anim=False)
b=bpy.data.objects["Suiyue_Body"]
for o in bpy.data.objects:
    if o.type=="MESH" and o is not b: o.hide_render=True
sc=bpy.context.scene; sc.render.engine="BLENDER_WORKBENCH"; sc.render.resolution_x=700; sc.render.resolution_y=560
sh=sc.display.shading; sh.light="STUDIO"; sh.color_type="SINGLE"; sh.single_color=(.72,.72,.72); sh.show_cavity=False
cam=bpy.data.objects.new("c",bpy.data.cameras.new("c")); sc.collection.objects.link(cam); sc.camera=cam
cam.data.type="ORTHO"; cam.data.ortho_scale=.075
T=Vector((0,-.075,1.485))
V={"side":(90,0),"q45":(45,0),"front":(0,0),"up":(0,-25)}
for pose in poses:
    for k in b.data.shape_keys.key_blocks: k.value=0
    if pose!="rest":
        n,w=(pose.split(":")+[".8"])[:2]; b.data.shape_keys.key_blocks["Mouth_"+n].value=float(w)
    for v in views:
        yaw,pit=V[v]; yr,pr=math.radians(yaw),math.radians(pit)
        d=Vector((math.sin(yr)*math.cos(pr),-math.cos(yr)*math.cos(pr),math.sin(pr)))
        cam.location=T+d*.5; cam.rotation_euler=(-d).to_track_quat('-Z','Y').to_euler()
        sc.render.filepath=f"{pre}_{pose.replace(':','_')}_{v}.png"; bpy.ops.render.render(write_still=True)
