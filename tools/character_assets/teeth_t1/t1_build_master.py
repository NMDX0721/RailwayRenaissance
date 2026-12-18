# R8-T1 master builder. usage: blender -b --factory-startup -P t1_build_master.py -- out_master.blend
# Creates an editable master: one object per tooth (local tooth frame, origin at the cervix, matrix_world = placement), one object per gum.
import bpy, sys, os, math, numpy as np
from mathutils import Matrix, Vector
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import t1_geom as G
OUT = sys.argv[sys.argv.index("--") + 1]
TOOTH_MASK = (0.0, 1.0, 0.0, 1.0)   # R=faceMask, G=hairMask in RRAnimeToon -> teeth/gum use an explicit mask, never the default white
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
def coll(name, parent=None):
    c = bpy.data.collections.new(name); (parent or sc.collection).children.link(c); return c
root = coll("T1_Master"); cl = {k: coll(k, root) for k in ("Teeth_Upper", "Teeth_Lower", "Gum_Upper", "Gum_Lower")}
mats = {n: bpy.data.materials.new(n) for n in ("Suiyue_Teeth_T1", "Suiyue_Gum_T1")}
def mk_mesh(name, V, faces, uvs, mat):
    me = bpy.data.meshes.new(name)
    me.from_pydata([tuple(v) for v in V], [], [tuple(f) for f in faces]); me.update()
    uv = me.uv_layers.new(name="UVMap")
    li = 0
    for f, fu in zip(faces, uvs):
        for q in range(len(f)): uv.data[li].uv = fu[q]; li += 1
    ca = me.color_attributes.new("Color", "BYTE_COLOR", "CORNER")
    for d in ca.data: d.color = TOOTH_MASK
    me.materials.append(mat)
    for p in me.polygons: p.use_smooth = True
    return me
stats = {}
for jaw in "UL":
    lay = G.layout(jaw)
    tot = 0
    for t in lay:
        geo = G.build_tooth(jaw, t['name'], t['W'], t['D'], t['H'], t['A'], t['n'], t['sg'])
        fdi = ("1" if t['side'] > 0 else "2") if jaw == "U" else ("4" if t['side'] > 0 else "3")
        nm = f"Tooth_{fdi}{t['name']}"
        me = mk_mesh(nm, geo['V'], geo['faces'], geo['uvs'], mats["Suiyue_Teeth_T1"])
        ob = bpy.data.objects.new(nm, me); cl["Teeth_Upper" if jaw == "U" else "Teeth_Lower"].objects.link(ob)
        M = Matrix.Identity(4)
        for r in range(3):
            for c in range(3): M[r][c] = t['R'][r][c]
            M[r][3] = t['org'][r]
        ob.matrix_world = M
        ob["tooth_class"] = t['name']; ob["local_x_is_distal"] = t['sg'] > 0; ob["crown_W_mm"] = t['W']; ob["crown_D_mm"] = t['D']; ob["crown_H_mm"] = t['H']
        tot += sum(len(p.vertices) - 2 for p in me.polygons)
    stats[jaw] = tot
    g = G.build_gum(jaw, lay)
    gme = mk_mesh(f"Gum_{'Upper' if jaw=='U' else 'Lower'}", g['V'], g['faces'], g['uvs'], mats["Suiyue_Gum_T1"])
    gob = bpy.data.objects.new(gme.name, gme); cl["Gum_Upper" if jaw == "U" else "Gum_Lower"].objects.link(gob)
    stats["G" + jaw] = sum(len(p.vertices) - 2 for p in gme.polygons)
root["spec"] = "R8-T1 master: crowns + short root stubs (below cervix), gums; roots/pulp/alveolar bone can be added later in each tooth's local frame"
bpy.ops.wm.save_as_mainfile(filepath=OUT)
print("T1 tris", stats)
