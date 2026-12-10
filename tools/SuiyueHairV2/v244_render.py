"""E0.4-B2 renders. Blender Workbench with FBX slot ids restored (eye-material faces), skin albedo + composited eye texture. NOT Unity. Hair hidden (Unity hair override not reproducible here).
env: VARS=name1,name2 ; KEY=Blink_L|Blink ; VIEWS=eyeL,eyeL45,face ; TS=0,25,50,75,100"""
import sys,os; sys.path.insert(0,"D:/Unity Project/RailwayRenaissance/Library/HairV2")
import bpy,numpy as np
from mathutils import Vector
from common import setup_render,shoot
R="D:/Unity Project/RailwayRenaissance"; BL=R+"/Library/HairV2"; TD=BL+"/E04C/tiles"; os.makedirs(TD,exist_ok=True)
VARS=os.environ.get("VARS","base,B2A_h").split(","); KEY=os.environ.get("KEY","Blink_L"); TS=[int(x) for x in os.environ.get("TS","0,25,50,75,100").split(",")]; VW=os.environ.get("VIEWS","eyeL,eyeL45,face").split(",")
VIEWS={"eyeL":(Vector((0.045,-0.06,1.55)),0.085,0),"eyeL45":(Vector((0.05,-0.06,1.55)),0.085,45),"eyeLside":(Vector((0.05,-0.06,1.55)),0.085,80),"face":(Vector((0,-0.04,1.56)),0.30,0),"conv":(Vector((0,-0.04,1.50)),0.60,0),"eyeLtop":(Vector((0.045,-0.06,1.55)),0.085,0)}
pm=np.load(BL+"/E04C/slot_pm.npz")["pm"]
def tex_mat(name,path):
    m=bpy.data.materials.new(name); m.use_nodes=True; nt=m.node_tree; bs=nt.nodes["Principled BSDF"]
    t=nt.nodes.new("ShaderNodeTexImage"); t.image=bpy.data.images.load(path); nt.links.new(t.outputs["Color"],bs.inputs["Base Color"]); nt.nodes.active=t; return m
for name in VARS:
    path=BL+"/E02B/Suiyue_E02B.blend" if name=="base" else f"{BL}/E04C/Suiyue_{name}.blend"
    bpy.ops.wm.open_mainfile(filepath=path)
    ob=bpy.data.objects["Suiyue_Body"]; me=ob.data; KB=me.shape_keys.key_blocks
    me.polygons.foreach_set("material_index",pm); me.materials.clear()
    me.materials.append(tex_mat("skin_tmp",R+"/Assets/Models/Characters/Suiyue/Textures/Suiyue_Meshy_Body_Albedo.png")); me.materials.append(tex_mat("eye_tmp",BL+"/E04B/eye_comp.png"))
    bpy.data.objects["Suiyue_Hair"].hide_render=True
    for o in list(bpy.data.objects):
        if o.type=="CAMERA": bpy.data.objects.remove(o)
    cam=setup_render(480,480); bpy.context.scene.display.shading.color_type="TEXTURE"
    for vn in VW:
        T,sc,yaw=VIEWS[vn]
        for t in TS:
            for k in KB:
                if k.name!="Basis": k.value=0
            KB[KEY].value=t/100.0
            shoot(cam,T,sc,yaw,0,f"{TD}/{vn}_{name}_{t}.png")
    print("R done",name)
