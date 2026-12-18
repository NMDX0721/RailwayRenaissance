"""The player's tablet (HyperOS Pad) held in the 3D world: one FBX the runtime picks up from Resources.
Objects are named '<Label>__<materialKey>'; HeldTablet.cs maps each key to a runtime material.
The screen glass is its own object so the runtime can find it and draw the tablet's interface.

Landscape 3:2 glass inspired by the Pad 9 Pro Max proportions:
glass 281.1 x 187.4 mm, body 296.2 x 203.1 x 5.67 mm, aluminium unibody with rounded corners,
front camera centred in the top bezel, rear camera and flash at the upper right of the landscape back,
independent power and volume keys, machined ports and rear keyboard contacts.
Blender frame: x along the long edge, z up along the short edge, the screen faces -y. The runtime reads the glass
normal and edges from the mesh, so the export axes do not matter to it.

Run: blender --background --python tools/tablet/build_tablet.py
"""
import math
from pathlib import Path

import bpy
from mathutils import Vector

ROOT_DIR = Path(__file__).resolve().parents[2]
OUT = ROOT_DIR / 'Assets/Resources/Models/Tablet'
OUT.mkdir(parents=True, exist_ok=True)

GLASS_W, GLASS_H = 0.2811, 0.1874
BODY_W, BODY_H, BODY_T = 0.2962, 0.2031, 0.00567
CORNER = 0.0105
GLASS_CORNER = 0.0042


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


def rounded_outline(width, height, radius, segments=12):
    """Counter-clockwise X/Z outline as seen from the front of the tablet."""
    half_w, half_h = width / 2, height / 2
    for corner, (cx, cz) in enumerate((
        (half_w - radius, half_h - radius), (-half_w + radius, half_h - radius),
        (-half_w + radius, -half_h + radius), (half_w - radius, -half_h + radius),
    )):
        for step in range(segments + 1):
            angle = (corner + step / segments) * math.pi / 2
            yield cx + math.cos(angle) * radius, cz + math.sin(angle) * radius


def mesh_object(name, key, vertices, faces):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(vertices, [], faces)
    mesh.update()
    ob = bpy.data.objects.new(name + '__' + key, mesh)
    bpy.context.scene.collection.objects.link(ob)
    mesh.materials.append(bpy.data.materials[key])
    return ob


def rounded_slab(name, key, w, h, t, radius, y, bevel=0.00035):
    """Build inset front/back faces and round shoulders without beveling a triangulated cap."""
    bevel = min(bevel, t * 0.45)
    rings = []
    for step in range(5):
        angle = step * math.pi / 8
        rings.append((y - t / 2 + bevel * (1 - math.cos(angle)), bevel * (1 - math.sin(angle))))
    for step in reversed(range(5)):
        angle = step * math.pi / 8
        rings.append((y + t / 2 - bevel * (1 - math.cos(angle)), bevel * (1 - math.sin(angle))))

    points = []
    for depth, inset in rings:
        points.extend((x, depth, z) for x, z in rounded_outline(w - 2 * inset, h - 2 * inset, radius - inset))
    ring_size = len(points) // len(rings)
    faces = [tuple(range(ring_size))]
    for ring in range(len(rings) - 1):
        for i in range(ring_size):
            j = (i + 1) % ring_size
            faces.append((ring * ring_size + i, (ring + 1) * ring_size + i,
                          (ring + 1) * ring_size + j, ring * ring_size + j))
    faces.append(tuple(reversed(range(len(points) - ring_size, len(points)))))
    ob = mesh_object(name, key, points, faces)
    for poly in ob.data.polygons[1:-1]:
        poly.use_smooth = True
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


def camera_module(prefix, x, z, surface_y, side, outer_radius, glass_radius, depth, trim='camera_trim'):
    """Annular lip and convex optical cover, with the cover sitting below the lip."""
    steps = 32
    profile = ((outer_radius, 0.0), (outer_radius, depth * .78),
               (outer_radius - depth * .24, depth), (glass_radius, depth),
               (glass_radius, depth * .48))
    points = [(x + radius * math.cos(i * math.tau / steps), surface_y + side * offset,
               z + radius * math.sin(i * math.tau / steps))
              for radius, offset in profile for i in range(steps)]
    faces = []
    for ring in range(len(profile) - 1):
        for i in range(steps):
            j = (i + 1) % steps
            face = (ring * steps + i, (ring + 1) * steps + i,
                    (ring + 1) * steps + j, ring * steps + j)
            faces.append(face if side > 0 else tuple(reversed(face)))
    mesh_object(prefix + 'Ring', trim, points, faces)

    bpy.ops.mesh.primitive_uv_sphere_add(segments=32, ring_count=12,
        location=(x, surface_y + side * depth * .48, z))
    cover = bpy.context.active_object
    cover.name = prefix + '__optical_glass'
    cover.scale = (glass_radius, depth * .40, glass_radius)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    cover.data.materials.append(bpy.data.materials['optical_glass'])
    for polygon in cover.data.polygons:
        polygon.use_smooth = True


def rear_ring(name, key, x, z, surface_y, profile):
    """Closed revolved cross-section around a rear-facing optical element."""
    steps = 48
    points = [(x + radius * math.cos(i * math.tau / steps), surface_y + depth,
               z + radius * math.sin(i * math.tau / steps))
              for radius, depth in profile for i in range(steps)]
    faces = []
    for ring in range(len(profile)):
        start, end = ring * steps, (ring + 1) % len(profile) * steps
        for i in range(steps):
            j = (i + 1) % steps
            faces.append((start + i, end + i, end + j, start + j))
    obj = mesh_object(name, key, points, faces)
    for poly in obj.data.polygons:
        poly.use_smooth = True
    return obj


def rear_optic(name, key, x, y, z, radius, height, segments=48, smooth=True):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=segments, ring_count=12, location=(x, y, z))
    obj = bpy.context.active_object
    obj.name = name + '__' + key
    obj.scale = (radius, height, radius)
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    obj.data.materials.append(bpy.data.materials[key])
    for poly in obj.data.polygons:
        poly.use_smooth = smooth
    return obj


def rear_mark(name, label, x, y, z, width, finish):
    bpy.ops.object.text_add(location=(x, y, z), rotation=(math.pi / 2, 0, math.pi))
    mark = bpy.context.active_object
    mark.data.body = label
    mark.data.align_x = 'CENTER'
    mark.data.align_y = 'CENTER'
    mark.data.size = 0.004
    mark.data.space_character = 1.16
    bpy.ops.object.convert(target='MESH')
    bpy.context.view_layer.update()
    scale = width / mark.dimensions.x
    mark.scale = (scale, scale, scale)
    mark.name = name + '__' + finish
    mark.data.materials.append(bpy.data.materials[finish])


def back_wordmark(back_y):
    # The low, dotless letterforms come from the straight-on back reference.
    outlines = (
        [(14, 9), (21, 9), (29, 18), (37, 9), (44, 9), (33, 24), (44, 38),
         (36, 38), (29, 29), (20, 38), (13, 38), (24, 24)],
        [(53, 9), (60, 9), (60, 38), (53, 38)],
        [(71, 11), (76, 9), (88, 9), (94, 12), (97, 18), (97, 30), (94, 36),
         (88, 39), (78, 39), (72, 37), (69, 33), (69, 26), (72, 22), (77, 20),
         (90, 20), (90, 17), (86, 14), (80, 14), (71, 17)],
        [(75, 28), (75, 31), (78, 33), (87, 33), (90, 31), (90, 25), (79, 25)],
        [(111, 11), (116, 9), (124, 9), (130, 11), (134, 17), (134, 31), (130, 37),
         (124, 39), (115, 39), (109, 37), (105, 31), (105, 18), (108, 13)],
        [(111, 20), (111, 29), (115, 33), (123, 33), (128, 29), (128, 20), (124, 15), (115, 15)],
        [(143, 38), (143, 17), (145, 12), (150, 9), (158, 9), (164, 12), (170, 9),
         (179, 9), (183, 12), (186, 17), (186, 39), (179, 39), (179, 19), (175, 15),
         (171, 15), (168, 18), (168, 39), (161, 39), (161, 18), (158, 15), (153, 15),
         (150, 18), (150, 38)],
        [(195, 10), (202, 10), (202, 39), (195, 39)],
    )
    curve = bpy.data.curves.new('BackWordmark', 'CURVE')
    curve.dimensions = '2D'
    curve.fill_mode = 'FRONT'
    scale = .0375 / (202 - 13)
    for outline in outlines:
        spline = curve.splines.new('POLY')
        spline.points.add(len(outline) - 1)
        spline.use_cyclic_u = True
        for point, (x, z) in zip(spline.points, outline):
            point.co = ((x - 107.5) * scale, (24 - z) * scale, 0, 1)
    mark = bpy.data.objects.new('BackWordmark__wordmark_ink', curve)
    bpy.context.scene.collection.objects.link(mark)
    mark.location.y = back_y + .000015
    mark.rotation_euler = (math.pi / 2, 0, math.pi)
    bpy.ops.object.select_all(action='DESELECT')
    bpy.context.view_layer.objects.active = mark
    mark.select_set(True)
    bpy.ops.object.convert(target='MESH')
    mark.data.materials.append(bpy.data.materials['wordmark_ink'])


def flash_prisms(x, y, z):
    vertices, faces = [], []
    for i in range(6):
        angle = math.tau * i / 6
        start = len(vertices)
        for radius, offset, depth in ((.00025, 0, .000158), (.00128, .30, .000136),
                                       (.00143, 0, .000158), (.00128, -.30, .000136)):
            vertices.append((x + radius * math.cos(angle + offset), y + depth,
                             z + radius * math.sin(angle + offset)))
        faces.extend(((start, start + 1, start + 2), (start, start + 2, start + 3)))
    mesh_object('RearFlashPrisms', 'flash_prism', vertices, faces)


def circle_outline(radius, steps=16):
    return [(radius * math.cos(i * math.tau / steps), radius * math.sin(i * math.tau / steps))
            for i in range(steps)]


def hardware_details(body, screen_y):
    """Cut shallow, closed cavities once and batch their dark interior faces together."""
    cutters, cutter_faces = [], []
    liners, liner_faces = [], []

    def recess(origin, right, up, outline, depth):
        origin, right, up = Vector(origin), Vector(right), Vector(up)
        outward = right.cross(up)
        rim = [origin + u * right + v * up for u, v in outline]
        start, count = len(cutters), len(rim)
        cutters.extend(point + outward * offset for offset in (-depth, .0006) for point in rim)
        cutter_faces.append(tuple(reversed(range(start, start + count))))
        cutter_faces.append(tuple(range(start + count, start + 2 * count)))
        for i in range(count):
            j = (i + 1) % count
            cutter_faces.append((start + i, start + j, start + count + j, start + count + i))
        start = len(liners)
        inset = [origin + ((point - origin) * .965) for point in rim]
        liners.extend(point - outward * offset for offset in (depth - .000045, .00024) for point in inset)
        liner_faces.append(tuple(range(start, start + count)))
        for i in range(count):
            j = (i + 1) % count
            liner_faces.append((start + i, start + count + i, start + count + j, start + j))

    edge = BODY_W / 2
    for side in (-1, 1):
        for group in (-.058, .058):
            for i in range(15):
                z = group + (i - 7) * .0022
                recess((edge * side, 0, z), (0, 0, side), (0, -1, 0), circle_outline(.00051), .0010)

    # Recessed USB-C opening and a separate, setback insulator tongue.
    recess((edge, 0, 0), (0, 0, 1), (0, -1, 0),
           list(rounded_outline(.0089, .00285, .00141, 6)), .0035)
    box('UsbTongue', 'camera_insert', (.00255, .00066, .00635),
        (edge - .00188, 0, 0), .00020)
    for z in (-.012, .020):
        recess((-edge, 0, z), (0, 0, -1), (0, -1, 0), circle_outline(.00029), .0009)

    power_z = .0835
    recess((-edge, 0, power_z), (0, 0, -1), (0, -1, 0),
           list(rounded_outline(.0136, .00272, .00130, 6)), .00082)
    box('PowerKey', 'camera_trim', (.00093, .00252, .0128), (-edge + .00004, 0, power_z), .00028)

    rocker_x = -BODY_W / 2 + .053
    top = BODY_H / 2
    recess((rocker_x, 0, top), (1, 0, 0), (0, 1, 0),
           list(rounded_outline(.028, .00285, .0012, 6)), .00072)
    box('VolumeKey', 'aluminium', (.0270, .00255, .00092), (rocker_x, 0, top - .00006), .00027)

    contact_z = BODY_H / 2 - .017
    contact_x = BODY_W / 2 - .0237
    for i in range(3):
        x = contact_x + (i - 1) * .00535
        recess((x, BODY_T / 2, contact_z), (-1, 0, 0), (0, 0, 1), circle_outline(.00155, 24), .00030)
        rear_optic('KeyboardContact' + str(i + 1), 'contact_gold', x,
                   BODY_T / 2 - .00014, contact_z, .00127, .00014, segments=24)

    cutter = mesh_object('ShellRecessCutters', 'gasket', cutters, cutter_faces)
    bpy.context.view_layer.objects.active = body
    modifier = body.modifiers.new('Machined recesses', 'BOOLEAN')
    modifier.operation = 'DIFFERENCE'
    modifier.solver = 'EXACT'
    modifier.object = cutter
    bpy.ops.object.modifier_apply(modifier=modifier.name)
    bpy.data.objects.remove(cutter, do_unlink=True)
    mesh_object('SocketInteriors', 'gasket', liners, liner_faces)
    # The body remains one object. The screen lip sits outside the active UV rectangle.
    inner = list(rounded_outline(GLASS_W + .00010, GLASS_H + .00010, GLASS_CORNER + .00005))
    outer = list(rounded_outline(GLASS_W + .00114, GLASS_H + .00114, GLASS_CORNER + .00057))
    points = [(x, screen_y - .000004, z) for x, z in inner]
    points.extend((x, screen_y + .00009, z) for x, z in outer)
    count = len(inner)
    faces = [(i, count + i, count + (i + 1) % count, (i + 1) % count) for i in range(count)]
    mesh_object('GlassSeal', 'camera_insert', points, faces)


def build():
    clear()
    material('aluminium', (0.55, 0.57, 0.60), metallic=0.88, rough=0.39)
    material('bezel_black', (0.015, 0.015, 0.018), rough=0.12)
    material('glass', (0.02, 0.025, 0.03), rough=0.05)
    material('camera_trim', (0.19, 0.21, 0.22), metallic=.82, rough=.27)
    material('lens_black', (0.018, 0.020, 0.025), metallic=.45, rough=.32)
    material('gasket', (0.026, 0.027, 0.030), rough=.68)
    material('camera_insert', (0.022, 0.024, 0.030), metallic=.24, rough=.28)
    material('optical_glass', (0.016, 0.027, 0.045), metallic=.35, rough=.11)
    material('lens_coating', (0.023, 0.033, 0.033), metallic=.24, rough=.15)
    material('flash_diffuser', (0.70, 0.65, 0.54), rough=.43)
    material('flash_prism', (0.57, 0.49, 0.35), rough=.34)
    material('wordmark_ink', (0.024, 0.028, 0.034), metallic=.08, rough=.65)
    material('camera_mark', (0.029, 0.033, 0.042), metallic=.20, rough=.53)
    material('contact_gold', (.52, .36, .15), metallic=.84, rough=.33)

    root = bpy.data.objects.new('HeldTablet', None)
    bpy.context.scene.collection.objects.link(root)

    body = rounded_slab('Body', 'aluminium', BODY_W, BODY_H, BODY_T, CORNER, 0.0, bevel=0.0008)
    front_y = -BODY_T / 2
    rounded_slab('Bezel', 'bezel_black', BODY_W - 0.0018, BODY_H - 0.0018,
                 0.00055, CORNER - 0.0009, front_y - 0.0002, bevel=0.00016)
    # Round the active glass, with one affine UV mapping over the 3:2 rectangle.
    vertices = [(x, front_y - 0.00052, z) for x, z in rounded_outline(GLASS_W, GLASS_H, GLASS_CORNER)]
    glass = mesh_object('Screen', 'glass', vertices, [tuple(range(len(vertices)))])
    uv = glass.data.uv_layers.new(name='UVMap')
    for loop in glass.data.loops:
        co = glass.data.vertices[loop.vertex_index].co
        uv.data[loop.index].uv = (co.x / GLASS_W + 0.5, co.z / GLASS_H + 0.5)

    camera_module('FrontCamera', 0.0, GLASS_H / 2 + 0.0034, front_y - 0.000475,
                  -1, 0.00148, 0.00102, 0.00020)

    # Landscape rear view reverses X. The lens sits nearest the right edge of the back.
    back_y = BODY_T / 2
    rear_x, rear_z = -BODY_W / 2 + 0.0237, BODY_H / 2 - 0.0223
    front_parts = set(bpy.context.scene.objects)
    foot = rounded_slab('CameraGasket', 'gasket', 0.0278, 0.0268, 0.00016, 0.0067,
                        back_y + 0.000025, bevel=0.00005)
    foot.location.x = rear_x
    foot.location.z = rear_z
    island = rounded_slab('CameraIsland', 'aluminium', 0.028, 0.027, 0.00110, 0.0068,
                          back_y + 0.000625, bevel=0.00025)
    island.location.x = rear_x
    island.location.z = rear_z

    trim_z = rear_z + 0.006
    trim_surface = back_y + 0.00132
    insert = rounded_slab('CameraInsert', 'camera_insert', 0.024, 0.0105, 0.00025, 0.0052,
                           trim_surface - 0.000125, bevel=0.00009)
    insert.location.x = rear_x
    insert.location.z = trim_z
    lens_x = rear_x - 0.0064
    rear_ring('RearCameraBevel', 'camera_trim', lens_x, trim_z, trim_surface,
              ((.00433, -.00005), (.00432, .00004), (.00417, .00017),
               (.00406, .00017), (.00406, -.00005)))
    rear_ring('RearCameraRing', 'lens_black', lens_x, trim_z, trim_surface,
              ((.00415, -.00005), (.00415, .00011), (.00396, .00027), (.00360, .00029),
               (.00319, .00023), (.00258, .000115), (.00230, .00011), (.00230, -.00005)))
    rear_optic('RearCamera', 'optical_glass', lens_x, trim_surface + .000050, trim_z, .00237, .000110)
    rear_optic('RearLensElement', 'lens_coating', lens_x, trim_surface + .000139, trim_z, .00092, .000060)

    flash_x = rear_x + 0.0067
    rear_ring('RearFlashWell', 'lens_black', flash_x, trim_z, trim_surface,
              ((.00370, -.00004), (.00368, .00005), (.00341, .00015), (.00287, .00016),
               (.00221, .00007), (.00183, .00008), (.00183, -.00004)))
    rear_ring('RearFlashLip', 'camera_trim', flash_x, trim_z, trim_surface,
              ((.00207, -.00002), (.00207, .00007), (.00197, .00014), (.00179, .00013),
               (.00179, -.00002)))
    rear_optic('RearFlash', 'flash_diffuser', flash_x, trim_surface + .00004, trim_z,
               .00183, .00012, segments=20, smooth=False)
    flash_prisms(flash_x, trim_surface, trim_z)
    rear_optic('RearSensor', 'lens_black', rear_x, trim_surface, trim_z, .00051, .000055, segments=18)
    for part in bpy.context.scene.objects:
        if part in front_parts:
            continue
        part.location.x = rear_x + (part.location.x - rear_x) * 1.23
        part.location.z = rear_z + (part.location.z - rear_z) * 1.23
        part.scale.x *= 1.23
        part.scale.z *= 1.23
    rear_mark('CameraMark_XRING', 'XRING', rear_x, back_y + .001193, rear_z - .0072, .0124, 'camera_mark')
    back_wordmark(back_y)

    hardware_details(body, front_y - 0.00052)

    for ob in list(bpy.context.scene.objects):
        if ob is not root and ob.type == 'MESH':
            ob.parent = root

    bpy.ops.object.select_all(action='SELECT')
    bpy.context.view_layer.objects.active = root
    bpy.ops.export_scene.fbx(filepath=str(OUT / 'HeldTablet.fbx'), use_selection=True, axis_forward='-Z', axis_up='Y',
                             apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                             object_types={'EMPTY', 'MESH'}, mesh_smooth_type='FACE', path_mode='COPY',
                             embed_textures=False, use_mesh_modifiers=True)
    print('HELD_TABLET_OK', OUT / 'HeldTablet.fbx')


build()
