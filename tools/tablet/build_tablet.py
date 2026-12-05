"""The player's tablet (HyperOS Pad) held in the 3D world: one FBX the runtime picks up from Resources.
Objects are named '<Label>__<materialKey>'; HeldTablet.cs maps the key to a material
(aluminium / bezel_black / glass / lens_black). The glass is its own object so the runtime can find the screen
and put the tablet's interface on it.

Landscape, 16:9 glass so the interface (rendered at the screen's aspect) fills it edge to edge:
glass 240 x 135 mm, 7 mm bezel, body 254 x 149 x 6.2 mm, aluminium unibody with rounded corners,
camera island top-left on the back, power key and volume rocker on the top edge.
Blender frame: x along the long edge, z up along the short edge, the screen faces -y. The runtime reads the glass
normal and edges from the mesh, so the export axes do not matter to it.

Run: blender --background --python tools/tablet/build_tablet.py
"""
import math
from pathlib import Path

import bpy

ROOT_DIR = Path(__file__).resolve().parents[2]
OUT = ROOT_DIR / 'Assets/Resources/Models/Tablet'
OUT.mkdir(parents=True, exist_ok=True)

GLASS_W, GLASS_H = 0.240, 0.135
BEZEL = 0.007
BODY_W, BODY_H, BODY_T = GLASS_W + 2 * BEZEL, GLASS_H + 2 * BEZEL, 0.0062
CORNER = 0.012


def clear():
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.object.delete(use_global=False)
    for block in (bpy.data.meshes, bpy.data.materials):
        for item in list(block):
            if item.users == 0:
                block.remove(item)


def material(key, colour, metallic=0.0, rough=0.5):
    mat = bpy.data.materials.get(key) or bpy.data.materials.new(key)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get('Principled BSDF')
    if bsdf:
        bsdf.inputs['Base Color'].default_value = (*colour, 1.0)
        bsdf.inputs['Metallic'].default_value = metallic
        bsdf.inputs['Roughness'].default_value = rough
    return mat


def rounded_slab(name, key, w, h, t, radius, y, segments=10):
    """A slab w (x) by h (z) by t (y) with its four corners rounded in the x-z plane, centred at (0, y, 0)."""
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0.0, y, 0.0))
    ob = bpy.context.active_object
    ob.name = name + '__' + key
    ob.scale = (w, t, h)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    # round only the four edges that run through the thickness (parallel to y)
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='DESELECT')
    bpy.ops.object.mode_set(mode='OBJECT')
    for e in ob.data.edges:
        a, b = (ob.data.vertices[i].co for i in e.vertices)
        e.select = abs(a.x - b.x) < 1e-6 and abs(a.z - b.z) < 1e-6
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.bevel(offset=radius, segments=segments, affect='EDGES')
    bpy.ops.object.mode_set(mode='OBJECT')
    ob.data.materials.append(bpy.data.materials[key])
    return ob


def soften(ob, width, segments=3):
    """A small chamfer round every remaining sharp edge (the aluminium rim)."""
    mod = ob.modifiers.new('soften', 'BEVEL')
    mod.width = width
    mod.segments = segments
    mod.limit_method = 'ANGLE'
    mod.angle_limit = math.radians(40)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.modifier_apply(modifier=mod.name)


def box(name, key, size, location, bevel=0.0):
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=location)
    ob = bpy.context.active_object
    ob.name = name + '__' + key
    ob.scale = size
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    if bevel > 0:
        soften(ob, bevel, 2)
    ob.data.materials.append(bpy.data.materials[key])
    return ob


def build():
    clear()
    material('aluminium', (0.62, 0.63, 0.66), metallic=0.9, rough=0.32)
    material('bezel_black', (0.015, 0.015, 0.018), rough=0.12)
    material('glass', (0.02, 0.025, 0.03), rough=0.05)
    material('lens_black', (0.01, 0.01, 0.012), metallic=0.3, rough=0.2)

    root = bpy.data.objects.new('HeldTablet', None)
    bpy.context.scene.collection.objects.link(root)

    body = rounded_slab('Body', 'aluminium', BODY_W, BODY_H, BODY_T, CORNER, 0.0)
    soften(body, 0.0012, 3)
    # the front is one sheet of black glass with the display under it; the display is its own face just over it
    front_y = -BODY_T / 2
    bezel = rounded_slab('Bezel', 'bezel_black', BODY_W - 0.0016, BODY_H - 0.0016, 0.0006, CORNER - 0.0008, front_y - 0.0002)
    bpy.ops.mesh.primitive_plane_add(size=1.0, location=(0.0, front_y - 0.00055, 0.0), rotation=(math.radians(90), 0.0, 0.0))
    glass = bpy.context.active_object
    glass.name = 'Screen__glass'
    glass.scale = (GLASS_W, GLASS_H, 1.0)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    # the plane's normal must face out of the front (-y)
    if glass.data.polygons[0].normal.y > 0:
        bpy.ops.object.mode_set(mode='EDIT')
        bpy.ops.mesh.select_all(action='SELECT')
        bpy.ops.mesh.flip_normals()
        bpy.ops.object.mode_set(mode='OBJECT')
    glass.data.materials.append(bpy.data.materials['glass'])
    # UVs: 0..1 across the glass, u along +x, v along +z, so the interface texture lands upright
    uv = glass.data.uv_layers.new(name='UVMap') if not glass.data.uv_layers else glass.data.uv_layers[0]
    for loop in glass.data.loops:
        co = glass.data.vertices[loop.vertex_index].co
        uv.data[loop.index].uv = (co.x / GLASS_W + 0.5, co.z / GLASS_H + 0.5)

    # camera island top-left as seen from the back (top-right from the front)
    back_y = BODY_T / 2
    island = rounded_slab('CameraIsland', 'bezel_black', 0.030, 0.030, 0.0012, 0.008, back_y + 0.0005)
    island.location = (BODY_W / 2 - 0.028, back_y + 0.0005, BODY_H / 2 - 0.028)
    bpy.ops.mesh.primitive_cylinder_add(radius=0.0055, depth=0.0016, vertices=32,
                                        location=(BODY_W / 2 - 0.032, back_y + 0.0012, BODY_H / 2 - 0.024),
                                        rotation=(math.radians(90), 0.0, 0.0))
    lens = bpy.context.active_object
    lens.name = 'Lens__lens_black'
    lens.data.materials.append(bpy.data.materials['lens_black'])

    # keys on the top edge
    box('PowerKey', 'aluminium', (0.016, 0.0028, 0.0012), (-BODY_W / 2 + 0.030, 0.0, BODY_H / 2 + 0.0004), 0.0004)
    box('VolumeKey', 'aluminium', (0.030, 0.0028, 0.0012), (BODY_W / 2 - 0.060, 0.0, BODY_H / 2 + 0.0004), 0.0004)

    for ob in list(bpy.context.scene.objects):
        if ob is not root and ob.type == 'MESH':
            ob.parent = root
            for poly in ob.data.polygons:
                poly.use_smooth = ob.name.startswith('Body') or ob.name.startswith('Lens')

    bpy.ops.object.select_all(action='SELECT')
    bpy.context.view_layer.objects.active = root
    bpy.ops.export_scene.fbx(filepath=str(OUT / 'HeldTablet.fbx'), use_selection=True, axis_forward='-Z', axis_up='Y',
                             apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                             object_types={'EMPTY', 'MESH'}, mesh_smooth_type='FACE', path_mode='COPY',
                             embed_textures=False, use_mesh_modifiers=True)
    print('HELD_TABLET_OK', OUT / 'HeldTablet.fbx')


build()
