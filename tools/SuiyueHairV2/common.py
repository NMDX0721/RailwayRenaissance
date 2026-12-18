import bpy,bmesh,math
from mathutils import Vector
FBX=r"D:/Unity Project/RailwayRenaissance/Assets/Models/Characters/Suiyue/Suiyue_Meshy_Base.fbx"
def load():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=FBX,use_anim=False)
    return bpy.data.objects["Suiyue_Body"],bpy.data.objects["Suiyue_Hair"]
def setup_render(w=1200,h=900):
    sc=bpy.context.scene; sc.render.engine="BLENDER_WORKBENCH"; sc.render.resolution_x=w; sc.render.resolution_y=h
    sh=sc.display.shading; sh.light="STUDIO"; sh.color_type="MATERIAL"; sh.show_backface_culling=False
    sc.view_settings.view_transform="Standard"
    sc.world=bpy.data.worlds.new("w"); sc.world.color=(.78,.8,.84)
    cam=bpy.data.objects.new("c",bpy.data.cameras.new("c")); sc.collection.objects.link(cam); sc.camera=cam
    cam.data.type="ORTHO"; return cam
def shoot(cam,T,scale,yaw,pitch,path):
    cam.data.ortho_scale=scale; r=math.radians(yaw); p=math.radians(pitch)
    d=Vector((math.sin(r)*math.cos(p),-math.cos(r)*math.cos(p),math.sin(p)))
    cam.location=T+d*.6; cam.rotation_euler=(T-cam.location).normalized().to_track_quat('-Z','Y').to_euler()
    bpy.context.scene.render.filepath=path; bpy.ops.render.render(write_still=True)
