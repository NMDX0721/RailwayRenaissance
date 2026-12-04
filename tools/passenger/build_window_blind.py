"""Roller blind for one saloon window (+X side authoring, absolute car x; origin z=0 at the window centre, y=0 at the blind's top).
Cream pleated cloth, bottom bar with pull tab, top cassette. Reuses the helpers of build_seat_pair.py.
Run: blender --background --python tools/passenger/build_window_blind.py"""
import math
from pathlib import Path
src = Path(__file__).with_name('build_seat_pair.py').read_text(encoding='utf-8')
exec(compile(src.split('# ---------------------------------------------------------------- the pair')[0], 'seat_helpers', 'exec'))
MAT_DEF.update({'Blind_Fabric': ((.78, .72, .58), 0.0, .9), 'Blind_Cassette': ((.66, .64, .55), 0.0, .5)})
X = 1.322   # just inside the inner window frame (frame plane x=1.344)
bl = new('Window_Blind', ['Blind_Fabric', 'Seat_Steel', 'Blind_Cassette'])


def pleat(p):
    x, y, z = p
    return x, y, z + .0022 * math.sin(y / .028 * math.pi)


# window width along z is .925: cloth spans z -0.44..0.44, hangs 0.34 from y=0 down
soft_box(bl, 'Blind_Fabric', (X, -.17, 0), (.008, .34, .88), .0025, (1, 30, 3), (False, True, False), pleat)
soft_box(bl, 'Seat_Steel', (X, -.348, 0), (.016, .016, .90), .006, (2, 2, 4))
soft_box(bl, 'Blind_Fabric', (X - .004, -.372, 0), (.006, .03, .05), .002, (1, 2, 2))
soft_box(bl, 'Blind_Cassette', (X, .012, 0), (.04, .04, .93), .012, (3, 3, 4))
root = bpy.data.objects.new('Window_Blind_Root', None)
bpy.context.collection.objects.link(root)
bl_mats = {}
for name, (rgb, metal, rough) in MAT_DEF.items():
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    m.diffuse_color = (*rgb, 1)
    b = m.node_tree.nodes.get('Principled BSDF')
    b.inputs['Base Color'].default_value = (*rgb, 1)
    b.inputs['Metallic'].default_value = metal
    b.inputs['Roughness'].default_value = rough
    bl_mats[name] = m
for o in OBJS:
    bm = o.bm
    uv = bm.loops.layers.uv.new('UVMap')
    for f in bm.faces:
        n = f.normal
        ax = max(range(3), key=lambda a: abs(n[a]))
        for lp in f.loops:
            p = lp.vert.co
            u_, v_ = (p.z, p.y) if ax == 0 else ((p.x, p.z) if ax == 1 else (p.x, p.y))
            lp[uv].uv = (u_ * 4, v_ * 4)
    for v in bm.verts:
        v.co = Vector((v.co.x, -v.co.z, v.co.y))
    mesh = bpy.data.meshes.new(o.name)
    bm.to_mesh(mesh)
    bm.free()
    for mn in o.mats:
        mesh.materials.append(bl_mats[mn])
    for poly in mesh.polygons:
        poly.use_smooth = True
    ob = bpy.data.objects.new(o.name, mesh)
    bpy.context.collection.objects.link(ob)
    ob.parent = root
    ob.modifiers.new('es', 'EDGE_SPLIT').split_angle = math.radians(38)
bpy.ops.object.select_all(action='SELECT')
bpy.context.view_layer.objects.active = root
bpy.ops.export_scene.fbx(filepath=str(OUT_DIR / 'WindowBlind.fbx'), use_selection=True, axis_forward='-Z', axis_up='Y',
                         apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                         object_types={'EMPTY', 'MESH'}, mesh_smooth_type='FACE', path_mode='COPY', embed_textures=False, use_mesh_modifiers=True)
print('BLIND_OK')
