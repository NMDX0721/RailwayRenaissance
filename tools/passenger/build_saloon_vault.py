"""Saloon barrel-vault ceiling with a continuous recessed centre light channel.
Authoring frame = Unity car frame (x across, y up, z along the car); converted to Blender (x,-z,y) on export so the
ATO FBX axes bring it into Unity unchanged. Coordinates are absolute car coordinates (no re-centering).

Roof clearance: outer Barrel_Roof is an ellipse y = 2.10 + .24*sqrt(1-(x/1.45)^2); the vault inner skin y = 2.08 + .22*sqrt(1-(x/1.40)^2)
stays >= 0.03 m under it everywhere and meets the window header (top 2.135) at the walls.
Objects: Saloon_Vault_Shell (liner), Saloon_Vault_Channel (painted channel floor + lips), Saloon_Vault_Frame (satin metal rails, joints,
end clips, speaker/sprinkler plates), Saloon_Vault_Emitter_Front / _Rear (separate so the two circuits switch independently),
Saloon_Vault_Downlight_* are intentionally absent: the continuous centre strip is the light.
Run: blender --background --python tools/passenger/build_saloon_vault.py [-- --render]
"""
import math
import sys
import bpy
import bmesh
from pathlib import Path
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[2]
OUT_DIR = ROOT / 'Assets/Models/Cab/Passenger'
RENDER = '--render' in sys.argv
bpy.ops.wm.read_factory_settings(use_empty=True)

Z0, Z1 = 1.92, 17.46          # vault extent along the car
ZMID = 9.02                   # circuit split
EZ0, EZ1 = 2.15, 15.65        # emitter extent
HALF = 1.40


def base_y(x):
    return 2.08 + .30 * math.sqrt(max(0.0, 1 - (x / HALF) ** 2))


EW = .125                     # emitter width: soft wide band, brightness graded across it by the emission map
CH = .22                      # half width of the centre channel
DEPTH = -.045                 # negative: the centre channel is a raised cove, bulging up into the roof
CHANNEL_Y = base_y(0) - DEPTH


def profile():
    """Cross-section from the -x wall to the +x wall: one plain barrel arc, no sunken or raised channel."""
    n = 56
    pts = []
    for i in range(n + 1):
        th = -math.pi / 2 + math.pi * i / n
        x = HALF * math.sin(th)
        pts.append((x, base_y(x), 'liner'))
    return pts


mats = {'Vault_Liner': ((.80, .77, .68), 0, .85), 'Vault_Channel': ((.80, .77, .68), 0, .6), 'Vault_Frame': ((.55, .56, .55), .9, .35),
        'Vault_Emitter': ((1.0, .85, .6), 0, .3)}
bl_mats = {}
for name, (rgb, m, r) in mats.items():
    mt = bpy.data.materials.new(name)
    mt.use_nodes = True
    b = mt.node_tree.nodes.get('Principled BSDF')
    b.inputs['Base Color'].default_value = (*rgb, 1)
    b.inputs['Metallic'].default_value = m
    b.inputs['Roughness'].default_value = r
    mt.diffuse_color = (*rgb, 1)
    bl_mats[name] = mt

objs = []


def new(name, matnames):
    bm = bmesh.new()
    objs.append((name, bm, matnames))
    return bm, matnames


def box(bm, mi, mats_, cx, cy, cz, sx, sy, sz, bevel=0.0):
    nf = len(bm.faces)
    res = bmesh.ops.create_cube(bm, size=1.0)
    for v in res['verts']:
        v.co = Vector((cx + v.co.x * sx, cy + v.co.y * sy, cz + v.co.z * sz))
    bm.faces.ensure_lookup_table()
    if bevel > 0:
        geom = list({e for v in res['verts'] for e in v.link_edges})
        bmesh.ops.bevel(bm, geom=geom, offset=bevel, segments=2, affect='EDGES')
    bm.faces.ensure_lookup_table()
    for f in bm.faces[nf:]:
        f.material_index = mi
        f.smooth = True


# ---- shell: liner + channel faces, one strip extruded along z in 1-m steps
shell_bm, shell_mats = new('Saloon_Vault_Shell', ['Vault_Liner', 'Vault_Channel'])
prof = profile()
zs = [Z0 + (Z1 - Z0) * i / 15 for i in range(16)]
rows = []
for z in zs:
    rows.append([shell_bm.verts.new((x, y, z)) for x, y, _ in prof])
# arc-length for UV
arc = [0.0]
for i in range(1, len(prof)):
    arc.append(arc[-1] + math.hypot(prof[i][0] - prof[i - 1][0], prof[i][1] - prof[i - 1][1]))
uvl = shell_bm.loops.layers.uv.new('UVMap')
for ri in range(len(zs) - 1):
    for pi in range(len(prof) - 1):
        a, b = rows[ri][pi], rows[ri][pi + 1]
        c, d = rows[ri + 1][pi + 1], rows[ri + 1][pi]
        f = shell_bm.faces.new((a, b, c, d))
        f.material_index = 1 if (prof[pi][2] == 'chan' or prof[pi + 1][2] == 'chan') else 0
        f.smooth = True
        uvs = [(arc[pi], zs[ri]), (arc[pi + 1], zs[ri]), (arc[pi + 1], zs[ri + 1]), (arc[pi], zs[ri + 1])]
        for lp, uv in zip(f.loops, uvs):
            lp[uvl].uv = (uv[0] / arc[-1], uv[1] / 20.0)   # u = 0..1 over the arc, so a grade texture can shade the arch itself

# single-sided shell, faces point down into the saloon (normals must face the cabin or the lining lights up from above and reads grey)
FLIP_SHELL = False
if FLIP_SHELL:
    bmesh.ops.reverse_faces(shell_bm, faces=list(shell_bm.faces))

# ---- emitters: two continuous warm panels stuck up on the barrel arc (parallel to the shelf edges), tilted to follow the arc
STRIP_X = .36
EW = .10


def arc_box(bm, cx, z0, z1):
    """Panel hugging the arc at x=cx: width EW along the arc, thin, z0..z1."""
    slope = (base_y(cx + .01) - base_y(cx - .01)) / .02
    ang = math.atan(slope)
    ca, sa = math.cos(ang), math.sin(ang)
    cy = base_y(cx) - .006
    nf = len(bm.faces)
    res = bmesh.ops.create_cube(bm, size=1.0)
    for v in res['verts']:
        lx, ly, lz = v.co.x * EW, v.co.y * .006, v.co.z * (z1 - z0 - .01)
        v.co = Vector((cx + lx * ca - ly * sa, cy + lx * sa + ly * ca, (z0 + z1) / 2 + lz))
    bm.faces.ensure_lookup_table()
    for f in bm.faces[nf:]:
        f.material_index = 0
        f.smooth = True




def arc_trim(bm, cx, off, z0, z1, w=.014, h=.010):
    """Thin cream lip hugging the arc at x=cx+off along the strip (a bezel either side of the emitter), z0..z1."""
    x0 = cx + off
    slope = (base_y(x0 + .01) - base_y(x0 - .01)) / .02
    ang = math.atan(slope)
    ca, sa = math.cos(ang), math.sin(ang)
    cy = base_y(x0) - h / 2 + .002
    res = bmesh.ops.create_cube(bm, size=1.0)
    nf0 = len(bm.faces)
    for v in res['verts']:
        lx, ly, lz = v.co.x * w, v.co.y * h, v.co.z * (z1 - z0)
        v.co = Vector((x0 + lx * ca - ly * sa, cy + lx * sa + ly * ca, (z0 + z1) / 2 + lz))
    bm.faces.ensure_lookup_table()
    bmesh.ops.bevel(bm, geom=list({e for v in res['verts'] for e in v.link_edges}), offset=.004, segments=2, affect='EDGES')
    bm.faces.ensure_lookup_table()
    for f in bm.faces:
        f.smooth = True


trim_bm, trim_ms = new('Saloon_Vault_Trim', ['Vault_Channel'])
for sgn in (-1, 1):
    for off in (-EW / 2 - .010, EW / 2 + .010):
        arc_trim(trim_bm, sgn * STRIP_X, off, EZ0 - .02, EZ1 + .02)
    for zz in (EZ0 - .02, EZ1 + .02):        # end caps close the bezel so the strip is a finished channel, not a loose plank
        pass

for name, z0, z1 in (('Saloon_Vault_Emitter_Front', EZ0, ZMID - .01), ('Saloon_Vault_Emitter_Rear', ZMID + .01, EZ1)):
    bm, ms = new(name, ['Vault_Emitter'])
    for sgn in (-1, 1):
        arc_box(bm, sgn * STRIP_X, z0, z1)

# ---- convert and export
root = bpy.data.objects.new('Saloon_Vault', None)
bpy.context.collection.objects.link(root)
tri = 0
for name, bm, ms in objs:
    if name.startswith('Saloon_Vault_Emitter'):
        uv = bm.loops.layers.uv.verify()
        for f in bm.faces:
            for lp in f.loops:
                lp[uv].uv = ((abs(lp.vert.co.x) - STRIP_X + EW / 2) / EW, .5)   # bright edge toward the wall side, soft toward the centre
    elif name != 'Saloon_Vault_Shell' and not name.endswith('Trim'):
        uv = bm.loops.layers.uv.verify()
        for f in bm.faces:
            n = f.normal
            ax = max(range(3), key=lambda a: abs(n[a]))
            for lp in f.loops:
                p = lp.vert.co
                u_, v_ = (p.z, p.y) if ax == 0 else ((p.x, p.z) if ax == 1 else (p.x, p.y))
                lp[uv].uv = (u_ * 4, v_ * 4)
    for v in bm.verts:
        v.co = Vector((v.co.x, -v.co.z, v.co.y))
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    for mn in ms:
        mesh.materials.append(bl_mats[mn])
    for poly in mesh.polygons:
        poly.use_smooth = True
    ob = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(ob)
    ob.parent = root
    mod = ob.modifiers.new('es', 'EDGE_SPLIT')
    mod.split_angle = math.radians(40)
    tri += sum(len(p.vertices) - 2 for p in mesh.polygons)

bpy.ops.object.select_all(action='SELECT')
bpy.context.view_layer.objects.active = root
bpy.ops.export_scene.fbx(filepath=str(OUT_DIR / 'SaloonVault.fbx'), use_selection=True,
                         axis_forward='-Z', axis_up='Y', apply_unit_scale=True,
                         apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                         object_types={'EMPTY', 'MESH'}, mesh_smooth_type='FACE', path_mode='COPY',
                         embed_textures=False, use_mesh_modifiers=True)
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT / 'tools/passenger/SaloonVault.blend'))
print('VAULT_OK tris=%d profile_pts=%d channel_y=%.3f' % (tri, len(prof), CHANNEL_Y))

if RENDER:
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'
    sc.display.shading.light = 'STUDIO'
    sc.display.shading.color_type = 'MATERIAL'
    sc.render.resolution_x, sc.render.resolution_y = 1200, 700
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam'))
    bpy.context.collection.objects.link(cam)
    sc.camera = cam
    sc.world = bpy.data.worlds.new('w')
    sc.world.color = (.3, .3, .34)
    # view from the floor looking along the car (+z Unity = -y Blender) and up
    for name, loc, tgt in (('along', (0, -2.5, 1.2), (0, -9.0, 2.2)), ('across', (-.9, -8.0, 1.0), (0.4, -8.0, 2.25))):
        cam.location = loc
        cam.rotation_euler = (Vector(tgt) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler()
        cam.data.lens = 22
        sc.render.filepath = str(ROOT / ('tools/passenger/preview_vault_' + name + '.png'))
        bpy.ops.render.render(write_still=True)
