"""Gangway link parts between two cars (bellows pleat ring, tread plate, octagonal bridge plate), modelled in Blender.
Runtime (Assets/Scripts/Cab/GangwayLink.cs) places N copies of Bellows_Ring between the two door frames and bends them along the gap.
Local frame of every part: x across, y up (floor = 0), z along the link (0 .. length). Exported as Unity-frame FBX (same axis trick as build_rear_door.py).
Objects: Bellows_Ring (one pleat, pitch PITCH), Bridge_Tread (unit-length steel tread plate, origin at z=0), Bridge_Brown / Bridge_Yellow (octagon, centred at origin).
Run: blender --background --python tools/passenger/build_gangway_link.py
"""
import math
import bpy
import bmesh
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OUT_DIR = ROOT / 'Assets/Models/Cab/Passenger'
bpy.ops.wm.read_factory_settings(use_empty=True)

PITCH = .10
HX, HY, CY, R = .52, 1.04, 1.06, .17          # inner tunnel half width / half height / centre height / corner radius
AMP = .055                                     # pleat depth

MATS = {'Door_Dark': ((.03, .035, .045), 0.0, .55), 'Door_Steel': ((.72, .73, .74), 1.0, .30),
        'Door_Brown': ((.42, .30, .18), 0.0, .70), 'Door_Yellow': ((.95, .74, .04), 0.0, .50)}
bl_mats = {}
for name, (rgb, m, r) in MATS.items():
    mt = bpy.data.materials.new(name)
    mt.use_nodes = True
    b = mt.node_tree.nodes.get('Principled BSDF')
    b.inputs['Base Color'].default_value = (*rgb, 1)
    b.inputs['Metallic'].default_value = m
    b.inputs['Roughness'].default_value = r
    bl_mats[name] = mt

root = bpy.data.objects.new('Gangway_Link_Parts', None)
bpy.context.collection.objects.link(root)


def T(p):
    return (-p[0], -p[2], p[1])


def rrect_loop(cx, cy, hx, hy, r, n=8):
    pts = []
    for (sx, sy, a0) in ((1, 1, 0), (-1, 1, math.pi / 2), (-1, -1, math.pi), (1, -1, 3 * math.pi / 2)):
        for k in range(n + 1):
            a = a0 + k / n * math.pi / 2
            pts.append((cx + sx * (hx - r) + r * math.cos(a), cy + sy * (hy - r) + r * math.sin(a)))
    return pts


class Part:
    def __init__(self, name, mat):
        self.name, self.mat = name, mat
        self.bm = bmesh.new()

    def box(self, c, size, bevel=0.0):
        res = bmesh.ops.create_cube(self.bm, size=1.0)
        vs = res['verts']
        for v in vs:
            v.co = (v.co.x * size[0] + c[0], v.co.y * size[1] + c[1], v.co.z * size[2] + c[2])
        if bevel > 0:
            edges = list({e for v in vs for e in v.link_edges})
            bmesh.ops.bevel(self.bm, geom=edges, offset=min(bevel, min(size) * .45), segments=2, affect='EDGES')

    def prism_y(self, pts_xz, y0, y1):
        a = [self.bm.verts.new((x, y0, z)) for x, z in pts_xz]
        b = [self.bm.verts.new((x, y1, z)) for x, z in pts_xz]
        n = len(pts_xz)
        for i in range(n):
            j = (i + 1) % n
            self.bm.faces.new((a[i], a[j], b[j], b[i]))
        self.bm.faces.new(a)
        self.bm.faces.new(list(reversed(b)))

    def finish(self, double=False):
        for v in self.bm.verts:
            v.co = T(v.co)
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)
        if double:
            geom = list(self.bm.faces)
            dup = bmesh.ops.duplicate(self.bm, geom=geom)
            nf = [f for f in dup['geom'] if isinstance(f, bmesh.types.BMFace)]
            bmesh.ops.reverse_faces(self.bm, faces=nf)
        mesh = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(mesh)
        self.bm.free()
        mesh.materials.append(bl_mats[self.mat])
        for p in mesh.polygons:
            p.use_smooth = True
        ob = bpy.data.objects.new(self.name, mesh)
        bpy.context.collection.objects.link(ob)
        ob.parent = root
        mod = ob.modifiers.new('es', 'EDGE_SPLIT')
        mod.split_angle = math.radians(50)
        return sum(len(p.vertices) - 2 for p in mesh.polygons)


def octagon(cx, cz, hx, hz, ch):
    return [(cx - hx + ch, cz - hz), (cx + hx - ch, cz - hz), (cx + hx, cz - hz + ch), (cx + hx, cz + hz - ch),
            (cx + hx - ch, cz + hz), (cx - hx + ch, cz + hz), (cx - hx, cz + hz - ch), (cx - hx, cz - hz + ch)]


tri = 0
# one pleat of the bellows: open tube whose radial offset follows a triangular wave along z (valley - peak - valley)
ring = Part('Bellows_Ring', 'Door_Dark')
S = 8
loops = []
for k in range(S + 1):
    t = k / S
    d = AMP * (1 - abs(2 * t - 1))
    base = rrect_loop(0, CY, HX + d, HY + d, R + d)
    loops.append([ring.bm.verts.new((x, y, t * PITCH)) for (x, y) in base])
n = len(loops[0])
for k in range(S):
    for i in range(n):
        j = (i + 1) % n
        ring.bm.faces.new((loops[k][i], loops[k][j], loops[k + 1][j], loops[k + 1][i]))
uvl = ring.bm.loops.layers.uv.new('UVMap')   # v runs valley -> crest -> valley along the pleat, so a grade texture can shade it
for f in ring.bm.faces:
    for lp in f.loops:
        zz = lp.vert.co.z / PITCH
        lp[uvl].uv = (0.5, max(0.0, min(1.0, zz)))
# the floor segment of the tunnel is left out: the tread plates are the floor (the lowest pleat crests used to cut through them as stripes, then as a sawtooth)
for v in ring.bm.verts:   # the lower corner arcs run straight down instead: the side walls end vertically on the floor, so every pleat bottom is a level line (the tilted arc ends read as a sawtooth)
    if v.co.y < CY - HY + R + .001:
        dd = AMP * (1 - abs(2 * v.co.z / PITCH - 1))
        tp = max(0.0, min(1.0, (v.co.y - (CY - HY)) / R)); tp = tp * tp * (3 - 2 * tp)   # the pleat bulge fades out towards the floor: every pleat meets the floor on the same straight line
        v.co.x = (HX + dd * tp) if v.co.x > 0 else -(HX + dd * tp)
        v.co.y = max(v.co.y, .0)
low = [f for f in ring.bm.faces if sum(v.co.y for v in f.verts) / len(f.verts) < .09 and max(v.co.y for v in f.verts) < .12]
bmesh.ops.delete(ring.bm, geom=low, context='FACES')
for v in ring.bm.verts:
    v.co.y = max(v.co.y, .0)
tri += ring.finish(double=True)

# steel kerb on each side of every ring where the pleats meet the floor: the bellows bottom edge ends behind a straight metal bar (as on the real cars, where the fabric is tucked under the bridge-plate frame)
kerb = Part('Bellows_Kerb', 'Door_Steel')
for sgn in (-1, 1):
    kerb.box((sgn * (HX + .012), .036, PITCH / 2), (.085, .072, PITCH + .02), bevel=0.0)
tri += kerb.finish()


# steel mounting frame where the bellows meets each door frame: flat flange band with an inner lip and bolt heads; placed at both end frames by the Unity builder
fr = Part('Bridge_Frame', 'Door_Steel')
FO = (HX + AMP + .075, HY + AMP + .075, R + AMP + .075)       # flange outer
FI = (HX + AMP + .012, HY + AMP + .012, R + AMP + .012)       # flange inner (hidden behind the first pleat)
LIP = (HX + AMP + .012, HY + AMP + .012, R + AMP + .012)
def band(part, o, i, z0, z1):
    lo = rrect_loop(0, CY, o[0], o[1], o[2]); li = rrect_loop(0, CY, i[0], i[1], i[2])
    a0 = [part.bm.verts.new((x, y, z0)) for x, y in lo]; a1 = [part.bm.verts.new((x, y, z1)) for x, y in lo]
    b1 = [part.bm.verts.new((x, y, z1)) for x, y in li]; b0 = [part.bm.verts.new((x, y, z0)) for x, y in li]
    n = len(lo)
    for k in range(n):
        j = (k + 1) % n
        part.bm.faces.new((a0[k], a0[j], a1[j], a1[k]))      # outer wall
        part.bm.faces.new((a1[k], a1[j], b1[j], b1[k]))      # front face
        part.bm.faces.new((b1[k], b1[j], b0[j], b0[k]))      # inner wall
band(fr, FO, FI, -.012, .026)
for v in fr.bm.verts:   # flange stops at the floor plane (its lower edge hung ~7 cm below it)
    v.co.y = max(v.co.y, -.005)
bolts = Part('Bridge_Bolts', 'Door_Steel')   # separate part: its own lighter material so the heads read against the flange
for (bx, by) in [(-.50, 2.18), (-.17, 2.18), (.17, 2.18), (.50, 2.18), (-.50, -.015 + .02), (-.17, .02), (.17, .02), (.50, .02)] + [(sx * (HX + AMP + .045), yy) for sx in (-1, 1) for yy in (.35, .75, 1.15, 1.55, 1.9)]:
    bolts.box((bx, by, .034), (.036, .036, .020), bevel=.007)
tri += bolts.finish()
tri += fr.finish(double=True)

tread = Part('Bridge_Tread', 'Door_Steel')
tread.box((0, .012, .5), (.96, .024, 1.0), bevel=.004)
for k in range(20):
    tread.box((0, .0255, .025 + k * .05), (.90, .003, .012))
tri += tread.finish()

br = Part('Bridge_Brown', 'Door_Brown')
br.prism_y(octagon(0, 0, .32, .23, .10), .024, .034)
tri += br.finish()
ye = Part('Bridge_Yellow', 'Door_Yellow')
ye.prism_y(octagon(0, 0, .345, .255, .11), .0235, .0325)
tri += ye.finish()

bpy.ops.object.select_all(action='SELECT')
bpy.context.view_layer.objects.active = root
bpy.ops.export_scene.fbx(filepath=str(OUT_DIR / 'GangwayLink.fbx'), use_selection=True,
                         axis_forward='-Z', axis_up='Y', apply_unit_scale=True,
                         apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                         object_types={'EMPTY', 'MESH'}, mesh_smooth_type='FACE', path_mode='COPY',
                         embed_textures=False, use_mesh_modifiers=True)
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT / 'tools/passenger/GangwayLink.blend'))
print('GANGWAYLINK_OK tris=%d' % tri)
