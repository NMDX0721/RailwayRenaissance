# Export the proxies only (skinned to Head, Mouth_A shape key) to an isolated experimental FBX.
# usage: blender -b --factory-startup -P c1_export.py -- Assets/Experimental/OralC1/Oral_C1_Proxies.fbx expected.json
import sys, os, json, numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import c1_common as C, c1_scene as S, c1_proxy as P
import bpy
from mathutils import Vector

a = sys.argv[sys.argv.index('--') + 1:]
fbx, expj = os.path.abspath(a[0]), os.path.abspath(a[1])
assert 'Experimental' in fbx.replace(os.sep, '/').split('/'), 'export only into an Experimental folder'
os.makedirs(os.path.dirname(fbx), exist_ok=True)
sc = S.Scene()
parts = P.build(sc)
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
made, expected = [], {}
for name, p in parts.items():
    oname = 'Oral_C1_' + name[2:]
    me = bpy.data.meshes.new(oname)
    me.from_pydata([tuple(v) for v in p['V0']], [], [tuple(int(i) for i in t) for t in p['T']])
    me.update()
    for poly in me.polygons:
        poly.use_smooth = True
    uvl = me.uv_layers.new(name='UVMap')
    for l in me.loops:
        uvl.data[l.index].uv = tuple(p['uv'][l.vertex_index])
    col = me.color_attributes.new('Color', 'BYTE_COLOR', 'CORNER')
    for d in col.data:
        d.color = (0.0, 0.0, 0.0, 1.0)
    ob = bpy.data.objects.new(oname, me)
    bpy.context.scene.collection.objects.link(ob)
    ob.parent = arm
    ob.matrix_parent_inverse = arm.matrix_world.inverted()
    vg = ob.vertex_groups.new(name='mixamorig:Head')
    vg.add(list(range(len(me.vertices))), 1.0, 'REPLACE')
    ob.modifiers.new('Armature', 'ARMATURE').object = arm
    if np.abs(p['V1'] - p['V0']).max() > 1e-7:
        ob.shape_key_add(name='Basis', from_mix=False)
        k = ob.shape_key_add(name='Mouth_A', from_mix=False)
        for i, v in enumerate(p['V1']):
            k.data[i].co = Vector(v)
    made.append(ob)
    expected[oname] = {}
    for lv in C.LEVELS:
        V = p['V0'] + (p['V1'] - p['V0']) * lv / 100
        U = np.stack([-V[:, 0], V[:, 2], -V[:, 1]], 1)           # Unity axes
        expected[oname][str(lv)] = [U.min(0).round(6).tolist(), U.max(0).round(6).tolist()]
bpy.ops.object.select_all(action='DESELECT')
arm.hide_set(False)
arm.select_set(True)
for o in made:
    o.select_set(True)
bpy.ops.export_scene.fbx(filepath=fbx, use_selection=True, object_types={'ARMATURE', 'MESH'}, use_mesh_modifiers=False,
                         mesh_smooth_type='FACE', use_tspace=True, add_leaf_bones=False, bake_anim=False, path_mode='STRIP')
json.dump(expected, open(expj, 'w'), indent=1)
print('EXPORT', fbx, os.path.getsize(fbx), [o.name for o in made])
