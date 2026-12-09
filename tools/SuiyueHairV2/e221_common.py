import sys; sys.path.insert(0,'.')
from common import *
from diag import skin_bvh
import numpy as np
from mathutils.bvhtree import BVHTree
OUT="D:/Unity Project/RailwayRenaissance/Library/HairV2/"
def open_assets():
    bpy.ops.wm.open_mainfile(filepath=OUT+"HairV2_V22.blend")
    g=bpy.data.objects
    return g["Suiyue_Body"],g["Suiyue_Hair"],g["Hair_V21"],g["HairCap_V22"]
def world_bvh(o):
    dg=bpy.context.evaluated_depsgraph_get(); m=o.evaluated_get(dg).to_mesh(); m.transform(o.matrix_world)
    b=bmesh.new(); b.from_mesh(m); bmesh.ops.triangulate(b,faces=b.faces[:]); t=BVHTree.FromBMesh(b); return t,b
