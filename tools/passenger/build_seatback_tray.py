"""Seat-back tray table (stowed) with latch, hinges and a mesh pocket below it, for the saloon seats.

Frame: origin at the centre of the tray panel, panel face toward Blender -Y (lands on Unity +Z with the FBX
axes used by the ATO kit), up = Blender +Z. Units: metres. One mesh object per material so Unity can map
Tray_Body / Tray_Label / Tray_Metal / Tray_Net onto project materials.
Run: blender --background --python tools/passenger/build_seatback_tray.py
"""
import math
import bpy
import bmesh
from pathlib import Path
from mathutils import Matrix, Vector

ROOT = Path(__file__).resolve().parents[2]
OUT_DIR = ROOT / 'Assets/Models/Cab/Passenger'
OUT_DIR.mkdir(parents=True, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)

W, H, T = 0.34, 0.26, 0.018          # panel size (matches the old box tray so seat spacing stays valid)
meshes = {name: bmesh.new() for name in ('Tray_Body', 'Tray_Label', 'Tray_Metal', 'Tray_Net')}


def box(bm, center, size, bevel=0.0, segments=3):
    res = bmesh.ops.create_cube(bm, size=1.0)
    verts = res['verts']
    bmesh.ops.scale(bm, vec=Vector(size), verts=verts)
    bmesh.ops.translate(bm, vec=Vector(center), verts=verts)
    if bevel > 0:
        edges = {e for v in verts for e in v.link_edges}
        bmesh.ops.bevel(bm, geom=list(edges), offset=bevel, segments=segments, affect='EDGES')


def cylinder_x(bm, center, length, radius, segments=16):
    res = bmesh.ops.create_cone(bm, cap_ends=True, segments=segments, radius1=radius, radius2=radius, depth=length)
    verts = res['verts']
    bmesh.ops.rotate(bm, cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(90), 3, 'Y'), verts=verts)
    bmesh.ops.translate(bm, vec=Vector(center), verts=verts)


OUT = -1.0   # outward direction is -Y

# panel
box(meshes['Tray_Body'], (0, 0, 0), (W, T, H), bevel=0.010)
# raised rim around the printed plate area (a shallow lip along the top edge)
box(meshes['Tray_Body'], (0, OUT * (T / 2 + 0.0015), H / 2 - 0.018), (W - 0.04, 0.003, 0.012), bevel=0.0012, segments=2)
# printed instruction plate, slightly proud of the panel
box(meshes['Tray_Label'], (0, OUT * (T / 2 + 0.0008), -0.005), (0.26, 0.0016, 0.15), bevel=0.0006, segments=1)
# latch and its recess shadow strip
box(meshes['Tray_Metal'], (0, OUT * (T / 2 + 0.005), H / 2 - 0.012), (0.05, 0.010, 0.016), bevel=0.003)
# hinges along the bottom edge
for x in (-0.12, 0.12):
    cylinder_x(meshes['Tray_Metal'], (x, 0.004, -H / 2 + 0.002), 0.05, 0.0075)
    box(meshes['Tray_Metal'], (x, 0.002, -H / 2 + 0.012), (0.05, 0.007, 0.022), bevel=0.002, segments=2)

# mesh pocket below the tray
PZ = -H / 2 - 0.065
PW, PH, PD = 0.30, 0.105, 0.010
for z in (PZ + PH / 2, PZ - PH / 2):
    box(meshes['Tray_Metal'], (0, OUT * 0.003, z), (PW, PD, 0.008), bevel=0.002, segments=2)
for x in (-PW / 2, PW / 2):
    box(meshes['Tray_Metal'], (x, OUT * 0.003, PZ), (0.008, PD, PH + 0.008), bevel=0.002, segments=2)
for i in range(1, 8):
    x = -PW / 2 + i * PW / 8
    box(meshes['Tray_Net'], (x, OUT * 0.004, PZ), (0.0022, 0.003, PH), bevel=0, segments=1)
for j in range(1, 4):
    z = PZ - PH / 2 + j * PH / 4
    box(meshes['Tray_Net'], (0, OUT * 0.004, z), (PW, 0.003, 0.0022), bevel=0, segments=1)

root = bpy.data.objects.new('Seatback_Tray', None)
bpy.context.collection.objects.link(root)
mats = {
    'Tray_Body': (0.46, 0.46, 0.43, 0.0, 0.34),
    'Tray_Label': (0.70, 0.70, 0.66, 0.0, 0.28),
    'Tray_Metal': (0.55, 0.56, 0.55, 0.9, 0.38),
    'Tray_Net': (0.06, 0.06, 0.06, 0.0, 0.25),
}
for name, bm in meshes.items():
    bm.normal_update()
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.parent = root
    r, g, b, metal, rough = mats[name]
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get('Principled BSDF')
    bsdf.inputs['Base Color'].default_value = (r, g, b, 1)
    bsdf.inputs['Metallic'].default_value = metal
    bsdf.inputs['Roughness'].default_value = rough
    mesh.materials.append(mat)
    for poly in mesh.polygons:
        poly.use_smooth = True

bpy.ops.object.select_all(action='DESELECT')
for obj in bpy.data.objects:
    obj.select_set(True)
bpy.ops.export_scene.fbx(filepath=str(OUT_DIR / 'SeatbackTray.fbx'), use_selection=True,
                         axis_forward='-Z', axis_up='Y', apply_unit_scale=True,
                         apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                         object_types={'EMPTY', 'MESH'}, mesh_smooth_type='FACE', path_mode='COPY',
                         embed_textures=False)
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT / 'tools/passenger/SeatbackTray.blend'))
print('SEATBACK_TRAY_OK', {n: len(o.data.polygons) for n, o in bpy.data.objects.items() if o.type == 'MESH'})
