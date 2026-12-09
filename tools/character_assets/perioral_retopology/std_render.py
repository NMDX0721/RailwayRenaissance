# usage: blender -b -P std_render.py -- file(.blend|.fbx) outprefix [mode: clay|tex|wire]
import bpy,sys,math,os
from mathutils import Vector
a=sys.argv[sys.argv.index("--")+1:]; f=a[0]; pre=a[1]; mode=a[2] if len(a)>2 else "clay"
if f.endswith(".fbx"):
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=f,use_anim=False)
else: bpy.ops.wm.open_mainfile(filepath=f)
sc=bpy.context.scene
import os
for kv in filter(None,os.environ.get('SK','').split(',')):
    kk,vv=kv.split('='); bpy.data.objects['Suiyue_Body'].data.shape_keys.key_blocks[kk].value=float(vv)
body=bpy.data.objects["Suiyue_Body"]
for o in sc.objects:
    if o.type=="MESH" and o is not body: o.hide_render=True
    if o.type in("LIGHT","CAMERA"): bpy.data.objects.remove(o)
TX="D:/Unity Project/RailwayRenaissance/Assets/Models/Characters/Suiyue/Textures/"
if mode=="real":
    for sl in body.data.materials:
        if sl is None: continue
        sl.use_nodes=True; nt=sl.node_tree; nt.nodes.clear()
        out=nt.nodes.new("ShaderNodeOutputMaterial"); bs=nt.nodes.new("ShaderNodeBsdfPrincipled")
        def img(fn):
            n=nt.nodes.new("ShaderNodeTexImage"); n.image=bpy.data.images.load(TX+fn); return n
        if "Eye" in sl.name:
            b=img("Suiyue_Eye_Base.png"); i=img("Suiyue_Eye_Iris.png"); mx=nt.nodes.new("ShaderNodeMix"); mx.data_type="RGBA"
            nt.links.new(i.outputs["Alpha"],mx.inputs[0]); nt.links.new(b.outputs["Color"],mx.inputs[6]); nt.links.new(i.outputs["Color"],mx.inputs[7]); nt.links.new(mx.outputs[2],bs.inputs["Base Color"])
        else:
            b=img("Suiyue_Meshy_Body_Albedo.png"); nt.links.new(b.outputs["Color"],bs.inputs["Base Color"])
        bs.inputs["Roughness"].default_value=.6; nt.links.new(bs.outputs[0],out.inputs[0])
if mode in("clay","wire","cwire"):
    m=bpy.data.materials.new("clay"); m.use_nodes=True
    b=m.node_tree.nodes["Principled BSDF"]; b.inputs["Base Color"].default_value=(.62,.6,.58,1); b.inputs["Roughness"].default_value=.55
    if mode=="cwire":
        nt=m.node_tree; wf=nt.nodes.new("ShaderNodeWireframe"); wf.use_pixel_size=True; wf.inputs["Size"].default_value=1.1
        em=nt.nodes.new("ShaderNodeBsdfDiffuse"); em.inputs["Color"].default_value=(.02,.02,.03,1)
        mx=nt.nodes.new("ShaderNodeMixShader"); nt.links.new(wf.outputs["Fac"],mx.inputs[0]); nt.links.new(b.outputs[0],mx.inputs[1]); nt.links.new(em.outputs[0],mx.inputs[2])
        nt.links.new(mx.outputs[0],nt.nodes["Material Output"].inputs[0])
    sc.view_layers[0].material_override=m
if mode=="tex":
    m=bpy.data.materials.new("tex"); m.use_nodes=True; nt=m.node_tree
    im=nt.nodes.new("ShaderNodeTexImage"); im.image=bpy.data.images.load("D:/Unity Project/RailwayRenaissance/Assets/Models/Characters/Suiyue/Textures/Suiyue_Meshy_Body_Albedo.png")
    b=nt.nodes["Principled BSDF"]; nt.links.new(im.outputs["Color"],b.inputs["Base Color"]); b.inputs["Roughness"].default_value=.6
    sc.view_layers[0].material_override=m
sc.render.engine="CYCLES"; sc.cycles.samples=24; sc.cycles.use_denoising=False; sc.cycles.device="CPU"
sc.render.resolution_x=sc.render.resolution_y=800
w=bpy.data.worlds.new("w"); w.use_nodes=True; w.node_tree.nodes["Background"].inputs[0].default_value=(.8,.82,.85,1); w.node_tree.nodes["Background"].inputs[1].default_value=.35; sc.world=w
sc.view_settings.view_transform="Standard"
ZC=1.4887; C=Vector((0,-.075,ZC))
def light(name,loc,energy,size):
    l=bpy.data.lights.new(name,"AREA"); l.energy=energy; l.size=size
    o=bpy.data.objects.new(name,l); sc.collection.objects.link(o); o.location=loc
    d=(C-Vector(loc)); o.rotation_euler=d.to_track_quat("-Z","Y").to_euler()
light("key",C+Vector((-.5,-.6,.5)),10,.5); light("fill",C+Vector((.6,-.5,.1)),3.5,.6); light("rim",C+Vector((0,.5,.4)),3,.5)
def shot(name,yaw,pitch,dist,ortho,tx=0,tz=0):
    T=C+Vector((tx,0,tz))
    cam=bpy.data.cameras.new(name); cam.lens=85; cam.clip_start=0.003
    co=bpy.data.objects.new(name,cam); sc.collection.objects.link(co)
    y=math.radians(yaw); p=math.radians(pitch)
    d=Vector((math.sin(y)*math.cos(p),-math.cos(y)*math.cos(p),math.sin(p)))
    co.location=T+d*dist; co.rotation_euler=(T-co.location).to_track_quat("-Z","Y").to_euler()
    sc.camera=co
    sc.render.filepath=f"{pre}_{mode}_{name}.png"; bpy.ops.render.render(write_still=True)
    bpy.data.objects.remove(co)
shots=[("front",0,0,.13,.1),("deg45",45,0,.13,.1),("deg90",90,0,.13,.1),("up20",0,-20,.13,.1),("up45",0,-45,.13,.1),("lowerface",0,0,.30,.3),("fullface",0,0,.9,1),("cornerL",-20,0,.06,.05,-.02,0),("cornerR",20,0,.06,.05,.02,0),("eyes",0,0,.30,.3,0,.075),("eyeL",0,0,.12,.1,-.03,.078),("eyeR",0,0,.12,.1,.03,.078),("noseLow",0,12,.07,.05,0,.012)]
if mode=="wire":
    mod=body.modifiers.new("w","WIREFRAME"); mod.thickness=.0002
only=os.environ.get('SHOTS')
for s in shots:
    if only and s[0] not in only.split(','): continue
    shot(*s)
