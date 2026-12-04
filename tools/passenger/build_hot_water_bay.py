"""Corridor-side service pillar on the washroom partition: a convex curved wall panel (large radius, flush with the partition at both ends) that carries
the hot-water boiler (steel bezel, drip tray, spout, red/green buttons, status LEDs), a recessed-look extinguisher cabinet with two cylinders, a steel
name plate (the text is added in Unity), a small bulging corner basin and a louvred vent. This makes the corridor wall bend around the washroom
instead of being a flat box face (reference: Shinkansen end service walls, JR 485 boiler unit).
Authoring frame = Unity car frame, absolute car coordinates; converted to Blender (-x,-z,y) on export (the ATO FBX import mirrors x).
Run: blender --background --python tools/passenger/build_hot_water_bay.py
"""
import math
import bpy
import bmesh
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OUT_DIR = ROOT / 'Assets/Models/Cab/Passenger'
bpy.ops.wm.read_factory_settings(use_empty=True)

PX = .39                      # partition corridor face
ZA, ZB = 18.34, 19.12        # pillar runs from the end of the sliding door to the rear end wall
ZM = (ZA + ZB) / 2
SAG = .105
Y0, YCUT, Y1 = .02, 1.06, 2.34


def surf_x(z):
    """Tangent-continuous bulge: sin^2 profile, zero slope at both ends so the pillar melts into the plane partition with no crease."""
    t = max(0.0, min(1.0, (z - ZA) / (ZB - ZA)))
    return PX - SAG * math.sin(math.pi * t) ** 2


MATS = {'Bay_Liner': ((.66, .62, .52), 0, .8), 'Bay_Cream': ((.82, .78, .68), 0, .8), 'Bay_Steel': ((.72, .73, .74), 1.0, .30),
        'Bay_Dark': ((.03, .035, .04), 0, .35), 'Bay_Ext_Red': ((.62, .06, .05), 0, .45), 'Bay_Ext_Green': ((.10, .45, .22), 0, .45),
        'Bay_Button_Red': ((.80, .08, .06), 0, .4), 'Bay_Button_Green': ((.10, .55, .28), 0, .4), 'Bay_Led_Amber': ((1, .62, .15), 0, .3),
        'Bay_Porcelain': ((.88, .88, .86), 0, .65)}
bl_mats = {}
for name, (rgb, m, r) in MATS.items():
    mt = bpy.data.materials.new(name)
    mt.use_nodes = True
    b = mt.node_tree.nodes.get('Principled BSDF')
    b.inputs['Base Color'].default_value = (*rgb, 1)
    b.inputs['Metallic'].default_value = m
    b.inputs['Roughness'].default_value = r
    bl_mats[name] = mt

root = bpy.data.objects.new('Hot_Water_Bay', None)
bpy.context.collection.objects.link(root)


def T(p):
    return (-p[0], -p[2], p[1])


class Part:
    def __init__(self, name, mat, closed=True):
        self.name, self.mat, self.closed = name, mat, closed
        self.bm = bmesh.new()

    def box(self, c, size, bevel=.004, seg=2):
        res = bmesh.ops.create_cube(self.bm, size=1.0)
        vs = res['verts']
        for v in vs:
            v.co = (v.co.x * size[0] + c[0], v.co.y * size[1] + c[1], v.co.z * size[2] + c[2])
        if bevel > 0:
            edges = list({e for v in vs for e in v.link_edges})
            bmesh.ops.bevel(self.bm, geom=edges, offset=min(bevel, min(size) * .45), segments=seg, affect='EDGES')

    def cyl_x(self, x0, x1, cy, cz, r, n=20):
        a = [self.bm.verts.new((x0, cy + r * math.sin(2 * math.pi * i / n), cz + r * math.cos(2 * math.pi * i / n))) for i in range(n)]
        b = [self.bm.verts.new((x1, cy + r * math.sin(2 * math.pi * i / n), cz + r * math.cos(2 * math.pi * i / n))) for i in range(n)]
        for i in range(n):
            j = (i + 1) % n
            self.bm.faces.new((a[i], a[j], b[j], b[i]))
        self.bm.faces.new(a)
        self.bm.faces.new(list(reversed(b)))

    def cyl_y(self, cx, y0, y1, cz, rx, rz=None, n=24):
        rz = rx if rz is None else rz
        a = [self.bm.verts.new((cx + rx * math.cos(2 * math.pi * i / n), y0, cz + rz * math.sin(2 * math.pi * i / n))) for i in range(n)]
        b = [self.bm.verts.new((cx + rx * math.cos(2 * math.pi * i / n), y1, cz + rz * math.sin(2 * math.pi * i / n))) for i in range(n)]
        for i in range(n):
            j = (i + 1) % n
            self.bm.faces.new((a[i], b[i], b[j], a[j]))
        self.bm.faces.new(list(reversed(a)))
        self.bm.faces.new(b)

    def oval_x(self, cy, cz, rz, ry, x0, x1, n=40):
        a = [self.bm.verts.new((x0, cy + ry * math.sin(2 * math.pi * i / n), cz + rz * math.cos(2 * math.pi * i / n))) for i in range(n)]
        b = [self.bm.verts.new((x1, cy + ry * math.sin(2 * math.pi * i / n), cz + rz * math.cos(2 * math.pi * i / n))) for i in range(n)]
        for i in range(n):
            j = (i + 1) % n
            self.bm.faces.new((a[i], a[j], b[j], b[i]))
        self.bm.faces.new(a)
        self.bm.faces.new(list(reversed(b)))

    def ellipsoid(self, c, r):
        res = bmesh.ops.create_uvsphere(self.bm, u_segments=28, v_segments=14, radius=1.0)
        for v in res['verts']:
            v.co = (v.co.x * r[0] + c[0], v.co.y * r[1] + c[1], v.co.z * r[2] + c[2])

    def strip(self, rows):
        vs = [[self.bm.verts.new(p) for p in row] for row in rows]
        vb = [[self.bm.verts.new(p) for p in row] for row in rows]
        for i in range(len(rows) - 1):
            for j in range(len(rows[0]) - 1):
                self.bm.faces.new((vs[i][j], vs[i + 1][j], vs[i + 1][j + 1], vs[i][j + 1]))
                self.bm.faces.new((vb[i][j + 1], vb[i + 1][j + 1], vb[i + 1][j], vb[i][j]))

    def quad(self, a, b, c, d):
        v1 = [self.bm.verts.new(p) for p in (a, b, c, d)]
        v2 = [self.bm.verts.new(p) for p in (a, b, c, d)]
        self.bm.faces.new(v1)
        self.bm.faces.new(list(reversed(v2)))

    def finish(self):
        for v in self.bm.verts:
            v.co = T(v.co)
        if self.closed:
            bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)   # the axis mirror flips winding; closed shells are re-oriented outward
        self.bm.normal_update()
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
        mod.split_angle = math.radians(40)
        return sum(len(p.vertices) - 2 for p in mesh.polygons)


tri = 0
N = 32


def wall(part, y0, y1, c0=0, c1=N):
    rows = []
    for i in range(c0, c1 + 1):
        z = ZA + (ZB - ZA) * i / N
        x = surf_x(z)
        yt = y1 if y1 < 2.2 else 2.08 + .30 * math.sqrt(max(0.0, 1 - (x / 1.40) ** 2)) + .004   # top follows the vault so no slit/ledge shows under the roof
        rows.append([(x, y0, z), (x, yt, z)])
    part.strip(rows)


DZ = (ZB - ZA) / N
NI0, NI1 = 0, 0                       # niche opening cells (z index)
ZN0, ZN1 = ZA + NI0 * DZ, ZA + NI1 * DZ
YN0, YN1 = .80, 1.04
BI0, BI1 = 11, 21                        # boiler niche cells (z index): the unit is sunk into the pillar, front at the pillar surface
BZ0, BZ1 = ZA + BI0 * DZ, ZA + BI1 * DZ
YB0, YB1 = .96, 1.64
pl = Part('Bay_Pillar_Liner', 'Bay_Liner', closed=False)
for (ya, yb) in ((Y0, YN0), (YN0, YB0), (YB0, YN1), (YN1, YCUT)):
    for i in range(N):
        if ya >= YN0 and yb <= YN1 and NI0 <= i < NI1:
            continue
        if ya >= YB0 and BI0 <= i < BI1:
            continue
        za, zb = ZA + DZ * i, ZA + DZ * (i + 1)
        pl.quad((surf_x(za), ya, za), (surf_x(za), yb, za), (surf_x(zb), yb, zb), (surf_x(zb), ya, zb))
tri += pl.finish()
pc = Part('Bay_Pillar_Cream', 'Bay_Cream', closed=False)
for (c0, c1, yl) in ((0, BI0, YCUT), (BI0, BI1, YB1), (BI1, N, YCUT)):
    wall(pc, yl, Y1, c0, c1)
tri += pc.finish()

# ---- hot-water boiler: stainless wall unit with framed dispensing alcove, cup grille tray, display and ringed buttons
ZB2 = (BZ0 + BZ1) / 2
CW = BZ1 - BZ0                             # unit width (z) = niche opening
YB = (YB0 + YB1) / 2
XBK = PX - .004                            # niche back (partition face)
FX = .300                                  # unit front face: level with the pillar surface where it is deepest, no longer standing out
xs = FX
BD = XBK - (FX - .002)
st = Part('Bay_Steel', 'Bay_Steel')
st.box(((XBK + FX - .002) / 2, YB, ZB2), (BD, .62, CW), bevel=.012, seg=4)                       # body, sunk into the pillar
st.box(((XBK + FX - .002) / 2 - .004, YB + .320, ZB2), (BD + .008, .022, CW), bevel=.006)        # cap
st.box(((XBK + FX - .002) / 2 - .004, YB - .320, ZB2), (BD + .008, .022, CW), bevel=.006)        # base
# alcove frame
AY, AH = YB - .075, .26
for (dy, sy, dz, sz) in ((AH / 2 + .008, .016, 0, CW - .05), (-AH / 2 - .008, .016, 0, CW - .05), (0, AH + .032, -(CW - .05) / 2, .016), (0, AH + .032, (CW - .05) / 2, .016)):
    st.box((FX - .003, AY + dy, ZB2 + dz), (.010, sy, sz), bevel=.003)
st.box((FX - .022, AY - AH / 2 + .02, ZB2), (.030, .014, CW - .09), bevel=.004)          # cup tray
for k in range(7):
    st.box((FX - .024, AY - AH / 2 + .0285, ZB2 - .072 + k * .024), (.026, .004, .012), bevel=.0012)   # tray bars
st.cyl_y(FX - .012, AY + AH / 2 - .020, AY + AH / 2 - .008, ZB2, .014, .014, n=18)       # spout collar
st.cyl_y(FX - .012, AY + AH / 2 - .062, AY + AH / 2 - .020, ZB2, .0075, .0075, n=16)     # spout
# display frame
DY = YB + .205
for (dy, sy, dz, sz) in ((.056, .010, 0, CW - .05), (-.056, .010, 0, CW - .05), (0, .112, -(CW - .05) / 2, .010), (0, .112, (CW - .05) / 2, .010)):
    st.box((FX - .002, DY + dy, ZB2 + dz), (.006, sy, sz), bevel=.002)
for zz in (-.06, .06):
    st.cyl_x(FX, FX - .010, YB + .268, ZB2 + zz, .0185, n=24)                            # button rings
tri += st.finish()

xv = surf_x(ZM)
dk = Part('Bay_Dark', 'Bay_Dark')
dk.box((FX + .001, AY, ZB2), (.006, AH, CW - .07), bevel=.003)                           # dispensing alcove
dk.box((FX + .001, DY, ZB2), (.005, .10, CW - .07), bevel=.003)                          # display panel
tri += dk.finish()
bgp = Part('Bay_Button_Green', 'Bay_Button_Green')
bgp.cyl_x(FX, FX - .0105, YB + .268, ZB2 - .06, .0145, n=20)
tri += bgp.finish()
brp = Part('Bay_Button_Red', 'Bay_Button_Red')
brp.cyl_x(FX, FX - .0105, YB + .268, ZB2 + .06, .0145, n=20)
tri += brp.finish()
lap = Part('Bay_Led_Amber', 'Bay_Led_Amber')
for k in range(3):
    lap.box((FX - .0015, DY - .036, ZB2 - .05 + k * .05), (.004, .012, .012), bevel=.001)
tri += lap.finish()

# (the recessed wash basin that used to sit under the boiler is gone: it duplicated the boiler's drinking-water function and clashed with its frame)
# steel rim: four flat bands laid on the curved pillar surface (no floating bars)
RW, RO = .016, .002
rim = Part('Bay_Rim', 'Bay_Steel', closed=False)
KZ = 14
for (ya, yb) in ((YB1, YB1 + RW), (YB0 - RW, YB0)):                     # boiler opening frame
    for k in range(KZ):
        za = BZ0 - RW + (BZ1 - BZ0 + 2 * RW) * k / KZ; zb = BZ0 - RW + (BZ1 - BZ0 + 2 * RW) * (k + 1) / KZ
        rim.quad((surf_x(za) - RO, ya, za), (surf_x(za) - RO, yb, za), (surf_x(zb) - RO, yb, zb), (surf_x(zb) - RO, ya, zb))
for (za, zb) in ((BZ0 - RW, BZ0), (BZ1, BZ1 + RW)):
    for k in range(KZ // 4):
        z0_, z1_ = za + (zb - za) * k / (KZ // 4), za + (zb - za) * (k + 1) / (KZ // 4)
        rim.quad((surf_x(z0_) - RO, YB0 - RW, z0_), (surf_x(z0_) - RO, YB1 + RW, z0_), (surf_x(z1_) - RO, YB1 + RW, z1_), (surf_x(z1_) - RO, YB0 - RW, z1_))
tri += rim.finish()

bpy.ops.object.select_all(action='SELECT')
bpy.context.view_layer.objects.active = root
bpy.ops.export_scene.fbx(filepath=str(OUT_DIR / 'HotWaterBay.fbx'), use_selection=True,
                         axis_forward='-Z', axis_up='Y', apply_unit_scale=True,
                         apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                         object_types={'EMPTY', 'MESH'}, mesh_smooth_type='FACE', path_mode='COPY',
                         embed_textures=False, use_mesh_modifiers=True)
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT / 'tools/passenger/HotWaterBay.blend'))
print('BAY_OK tris=%d xs=%.3f' % (tri, xs))
