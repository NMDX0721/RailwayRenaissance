"""E0.4-B1 renders (Blender Workbench, textured skin + eye texture + original FBX hair). NOT Unity: no toon shader, no blend-shape-normal import setting.
Reads baseline E02B / step1 / step2 blends; writes tiles to Library/HairV2/E04B/tiles/<view>_<state>_<pct>.png"""
import sys,os; sys.path.insert(0,"D:/Unity Project/RailwayRenaissance/Library/HairV2")
import bpy
from mathutils import Vector
from common import setup_render,shoot
R="D:/Unity Project/RailwayRenaissance"; BL=R+"/Library/HairV2"; TD=BL+"/E04B/tiles"; os.makedirs(TD,exist_ok=True)
STATES=[("base",BL+"/E02B/Suiyue_E02B.blend"),("step1",BL+"/E04B/Suiyue_E04B1_step1.blend"),("step2",BL+"/E04B/Suiyue_E04B1_step2.blend")]
VIEWS={ # name:(target,scale,yaw,hair)
 "eyeL":(Vector((0.045,-0.06,1.565)),0.10,0,False),"eyeR":(Vector((-0.045,-0.06,1.565)),0.10,0,False),"eyeL45":(Vector((0.05,-0.06,1.565)),0.10,45,False),
 "eyeL_hair":(Vector((0.045,-0.06,1.565)),0.12,0,True),"face_hair":(Vector((0,-0.04,1.56)),0.30,0,True),"conv":(Vector((0,-0.04,1.50)),0.60,0,True)}
def tex_mat(name,path):
    m=bpy.data.materials.new(name); m.use_nodes=True; nt=m.node_tree; bs=nt.nodes["Principled BSDF"]
    t=nt.nodes.new("ShaderNodeTexImage"); t.image=bpy.data.images.load(path); nt.links.new(t.outputs["Color"],bs.inputs["Base Color"]); nt.nodes.active=t; return m
for sname,path in STATES:
    bpy.ops.wm.open_mainfile(filepath=path)
    ob=bpy.data.objects["Suiyue_Body"]; me=ob.data; KB=me.shape_keys.key_blocks; hair=bpy.data.objects["Suiyue_Hair"]
    me.materials.clear(); me.materials.append(tex_mat("skin_tmp",R+"/Assets/Models/Characters/Suiyue/Textures/Suiyue_Meshy_Body_Albedo.png")); me.materials.append(tex_mat("eye_tmp",BL+"/E04B/eye_comp.png"))
    for o in list(bpy.data.objects):
        if o.type=="CAMERA": bpy.data.objects.remove(o)
    cam=setup_render(480,480); bpy.context.scene.display.shading.color_type="TEXTURE"
    for vn,(T,sc,yaw,hh) in VIEWS.items():
        hair.hide_render=not hh
        for t in (0,25,50,75,100):
            for k in KB:
                if k.name!="Basis": k.value=0
            KB["Blink"].value=t/100.0
            shoot(cam,T,sc,yaw,0,f"{TD}/{vn}_{sname}_{t}.png")
    print("R done",sname,len(me.materials))
