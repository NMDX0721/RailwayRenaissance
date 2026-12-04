"""Rear corner and washroom shell details, modelled in Blender (replaces the code-built Corner_Arc_*, Front_Wall_Cove, Cell_Round_*, Cell_Cove_* boxes/sweeps).
Authoring frame = Unity car frame (x across, y up, z along the car); converted to Blender (x,-z,y) on export so the ATO FBX axes bring it into Unity unchanged.
Absolute car coordinates (no re-centering). Wall-ceiling junction is a compound "ogee" (S-curve): heading turns from vertical to past-horizontal and
eases back, so the ceiling rolls into the wall with no right angle and no single-radius fillet.
Objects: Rear_Corner_Liner (lower arc wall), Rear_Corner_Cream (upper arc wall), Rear_Corner_Ceiling (front-wall ogee sweep),
Cell_Round_Cream (rounded cell corners and floor rolls), Cell_Cove_Ceiling (cell ogee sweeps).
Run: blender --background --python tools/passenger/build_rear_corner.py
"""
import math
import bpy
import bmesh
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OUT_DIR = ROOT / 'Assets/Models/Cab/Passenger'
bpy.ops.wm.read_factory_settings(use_empty=True)

Z0 = 17.5
ZW = Z0 - .045
CC = (.51, 17.575)            # corner arc centre (x, z)
R = .12
X0, X1, ZF, ZR = .43, 1.35, 17.565, 19.135


def arch(x):
    return 2.08 + .30 * math.sqrt(max(0.0, 1 - (x / 1.40) ** 2))


def smooth(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3 - 2 * t)


def ogee(length, steps=24):
    """(u out from the wall, dy up from the bottom) points; first heading vertical, then rolls over past horizontal, then eases back."""
    pts = [(.003, 0.0)]
    u, y = .003, 0.0
    for i in range(1, steps + 1):
        t = i / steps
        th = math.radians(90 - 98 * smooth(t / .62) + 22 * smooth((t - .62) / .38))
        u += math.cos(th) * length / steps
        y += math.sin(th) * length / steps
        pts.append((u, y))
    return pts


mats = {'Corner_Liner': (.66, .62, .52), 'Corner_Cream': (.82, .78, .68), 'Corner_Ceiling': (.80, .77, .68)}
bl_mats = {}
for name, rgb in mats.items():
    mt = bpy.data.materials.new(name)
    mt.use_nodes = True
    b = mt.node_tree.nodes.get('Principled BSDF')
    b.inputs['Base Color'].default_value = (*rgb, 1)
    b.inputs['Roughness'].default_value = .8
    bl_mats[name] = mt

root = bpy.data.objects.new('Rear_Corner', None)
bpy.context.collection.objects.link(root)


def to_bl(p):
    return (-p[0], -p[2], p[1])   # the ATO FBX import mirrors x for this axis setup; pre-mirror so the car frame comes out unchanged (double-sided parts, so winding is moot)


class Part:
    def __init__(self, name, mat):
        self.name, self.mat = name, mat
        self.bm = bmesh.new()

    def strip(self, rows):
        """rows: list of lists of Unity-space points (all rows same length). Quads between consecutive rows, both sides."""
        vs = [[self.bm.verts.new(to_bl(p)) for p in row] for row in rows]
        vb = [[self.bm.verts.new(to_bl(p)) for p in row] for row in rows]   # separate vertex set for the back face (bmesh refuses duplicate faces)
        for i in range(len(rows) - 1):
            for j in range(len(rows[0]) - 1):
                self.bm.faces.new((vs[i][j], vs[i + 1][j], vs[i + 1][j + 1], vs[i][j + 1]))
                self.bm.faces.new((vb[i][j + 1], vb[i + 1][j + 1], vb[i + 1][j], vb[i][j]))

    def finish(self):
        mesh = bpy.data.meshes.new(self.name)
        self.bm.normal_update()
        self.bm.to_mesh(mesh)
        self.bm.free()
        mesh.materials.append(bl_mats[self.mat])
        for p in mesh.polygons:
            p.use_smooth = True
        ob = bpy.data.objects.new(self.name, mesh)
        bpy.context.collection.objects.link(ob)
        ob.parent = root
        mod = ob.modifiers.new('es', 'EDGE_SPLIT')
        mod.split_angle = math.radians(60)
        return sum(len(p.vertices) - 2 for p in mesh.polygons)


def arc_wall(part, y0, y1, seg=20):
    rows = []
    for i in range(seg + 1):
        a = math.radians(-90 - 90 * i / seg)
        px, pz = CC[0] + R * math.cos(a), CC[1] + R * math.sin(a)
        rows.append([(px, y0, pz), (px, y1, pz)])
    part.strip(rows)


def sweep(part, path, length, taper=None):
    """path: list of (x, z, nx, nz). Ogee profile swept along it, landing under the vault.
    taper: optional list of per-row factors (0..1) that scale the overhang depth, so a hood can die out smoothly into plain wall."""
    rows = []
    for k, (x, z, nx, nz) in enumerate(path):
        f = 1.0 if taper is None else max(.02, taper[k])
        prof = ogee(length * f)
        yt = prof[-1][1]
        yb = arch(x) - .004 - yt
        rows.append([(x + nx * u, yb + dy, z + nz * u) for (u, dy) in prof])
    part.strip(rows)


def fillet(part, a, b, n1, n2, r, seg=10):
    """Concave quarter-round between two faces with unit normals n1, n2 (3-vectors); a, b are the corner line end points."""
    rows = []
    for e in (a, b):
        row = []
        for j in range(seg + 1):
            ph = math.pi / 2 * j / seg
            row.append(tuple(e[k] + r * n1[k] + r * n2[k] - r * (n1[k] * math.cos(ph) + n2[k] * math.sin(ph)) for k in range(3)))
        rows.append(row)
    part.strip(rows)


tri = 0
liner = Part('Rear_Corner_Liner', 'Corner_Liner')
arc_wall(liner, 0.0, 1.06)
tri += liner.finish()
cream = Part('Rear_Corner_Cream', 'Corner_Cream')
arc_wall(cream, 1.06, arch(.4))
tri += cream.finish()

ceil = Part('Rear_Corner_Ceiling', 'Corner_Ceiling')
path = []
for i in range(0, 49):
    path.append((1.45 + (.51 - 1.45) * i / 48, ZW + .002, 0.0, -1.0))
for i in range(1, 21):
    a = math.radians(-90 - 90 * i / 20)
    d = (math.cos(a), math.sin(a))
    path.append((CC[0] + d[0] * (R + .002), CC[1] + d[1] * (R + .002), d[0], d[1]))
# the hood dies out along the last stretch of the front wall and the corner arc, so the corner reads as one smooth arc fading into the partition
cum = [0.0]
for k in range(1, len(path)):
    cum.append(cum[-1] + math.hypot(path[k][0] - path[k - 1][0], path[k][1] - path[k - 1][1]))
s_end = cum[-1]
s_start = next(c for c, p in zip(cum, path) if p[0] <= .95)
taper = [1.0 - smooth((c - s_start) / (s_end - s_start)) for c in cum]
sweep(ceil, path, .34, taper)
tri += ceil.finish()

rv, fy0, fy1 = .07, .012, 2.0
cr = Part('Cell_Round_Cream', 'Corner_Cream')
fillet(cr, (X0, fy0, ZF), (X0, fy1, ZF), (1, 0, 0), (0, 0, 1), rv)
fillet(cr, (X1, fy0, ZF), (X1, fy1, ZF), (-1, 0, 0), (0, 0, 1), rv)
fillet(cr, (X0, fy0, ZR), (X0, fy1, ZR), (1, 0, 0), (0, 0, -1), rv)
fillet(cr, (X1, fy0, ZR), (X1, fy1, ZR), (-1, 0, 0), (0, 0, -1), rv)
fillet(cr, (X0 + rv, fy0, ZF), (X1 - rv, fy0, ZF), (0, 0, 1), (0, 1, 0), .045)
fillet(cr, (X0 + rv, fy0, ZR), (X1 - rv, fy0, ZR), (0, 0, -1), (0, 1, 0), .045)
fillet(cr, (X1, fy0, ZF + rv), (X1, fy0, ZR - rv), (-1, 0, 0), (0, 1, 0), .045)
tri += cr.finish()

cc = Part('Cell_Cove_Ceiling', 'Corner_Ceiling')


def line(xa, za, xb, zb, nx, nz, n=12):
    return [(xa + (xb - xa) * i / n, za + (zb - za) * i / n, nx, nz) for i in range(n + 1)]


for p in (line(X0 + rv, ZF, X1 - rv, ZF, 0, 1), line(X0 + rv, ZR, X1 - rv, ZR, 0, -1),
          line(X0, ZF + rv, X0, ZR - rv, 1, 0), line(X1, ZF + rv, X1, ZR - rv, -1, 0)):
    sweep(cc, p, .22)
tri += cc.finish()

bpy.ops.object.select_all(action='SELECT')
bpy.context.view_layer.objects.active = root
bpy.ops.export_scene.fbx(filepath=str(OUT_DIR / 'RearCorner.fbx'), use_selection=True,
                         axis_forward='-Z', axis_up='Y', apply_unit_scale=True,
                         apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                         object_types={'EMPTY', 'MESH'}, mesh_smooth_type='FACE', path_mode='COPY',
                         embed_textures=False, use_mesh_modifiers=True)
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT / 'tools/passenger/RearCorner.blend'))
print('CORNER_OK tris=%d' % tri)
