import sys; sys.path.insert(0,"D:/Unity Project/RailwayRenaissance/Library/HairV2")
from e221_common import *
from earlib import get_ear
import json,math
from mathutils.kdtree import KDTree
OUT_="D:/Unity Project/RailwayRenaissance/Library/HairV2/"
def load():
    bpy.ops.wm.open_mainfile(filepath=OUT_+"wide/HairV2_V222.blend")
    g=bpy.data.objects; body,hair,v21,capold=g["Suiyue_Body"],g["Suiyue_Hair"],g["Hair_V21"],g["HairCap_V22"]
    capw=g["HairCap_V222_t28"]; capw.name="CapWide"; g["HairCap_V222_t60"].hide_render=True
    with bpy.data.libraries.load(OUT_+"narrow/HairV2_V222.blend") as (src,dst): dst.objects=["HairCap_V222_t28"]
    capn=dst.objects[0]; capn.name="CapNarrow"; bpy.context.scene.collection.objects.link(capn)
    for o in bpy.data.objects:
        if o.type=="MESH" and o not in (body,hair,v21,capold,capw,capn): o.hide_render=True
    hair.hide_render=True
    return body,hair,v21,capold,capw,capn
def paint(o,c,alpha=1.0):
    m=bpy.data.materials.new("p_"+o.name); m.diffuse_color=(c[0],c[1],c[2],alpha); o.data.materials.clear(); o.data.materials.append(m)
def zone_color(f,ex,ear,wide_ok,TR=0.50,TY=0.33):
    if not ex: return (.62,.62,.64,1)
    if ear or not wide_ok: return (.25,.75,.3,1)
    return (.88,.15,.15,1) if f>=TR else ((.95,.8,.1,1) if f>=TY else (.25,.75,.3,1))
