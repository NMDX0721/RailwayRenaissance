"""Rear gangway door (end of the car, beyond the pantry/washroom passage): arched-top double leaf in the washroom door language.
Authoring frame = Unity car frame (absolute car coordinates), converted to Blender (-x,-z,y) on export, same as build_toilet_door.py.
Door opening x -.50..+.50, y 0..2.10 (closed above by the vault liner). Frame front face z 19.140 (flush with the vestibule liners),
leaf face z 19.185, leaf back z 19.235 (the old blue slab sat at 19.18..19.24).
  Door_Frame (cream surround with rounded top corners), Door_Steel (nosing ring, kick plates, window bezel, recessed handles, ribbed sill), Door_Header, Door_Orange, bellows + bridge plate behind,
  Door_Blue (leaf), Door_Glass (two oval lights), (single leaf, white).
Run: blender --background --python tools/passenger/build_rear_door.py
"""
import math
import bpy
import bmesh
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OUT_DIR = ROOT / 'Assets/Models/Cab/Passenger'
bpy.ops.wm.read_factory_settings(use_empty=True)

ZF, ZL0, ZL1 = 19.140, 19.185, 19.235
HX, TOP = .50, 2.10
IX, ITOP = .45, 2.02
RO, RI = .30, .09

MATS = {'Door_Blue': ((.06, .16, .44), 0.15, .38), 'Door_Steel': ((.72, .73, .74), 1.0, .30), 'Door_Glass': ((.10, .13, .15), 0.0, .70),
        'Door_Dark': ((.03, .035, .045), 0.0, .35), 'Door_Frame': ((.9, .8, .6), 0.0, .35),
        'Door_Orange': ((.95, .34, .05), 0.0, .45), 'Door_Brown': ((.42, .30, .18), 0.0, .70), 'Door_Yellow': ((.95, .74, .04), 0.0, .50)}
bl_mats = {}
for name, (rgb, m, r) in MATS.items():
    mt = bpy.data.materials.new(name)
    mt.use_nodes = True
    b = mt.node_tree.nodes.get('Principled BSDF')
    b.inputs['Base Color'].default_value = (*rgb, 1)
    b.inputs['Metallic'].default_value = m
    b.inputs['Roughness'].default_value = r
    bl_mats[name] = mt

root = bpy.data.objects.new('Rear_Door_Parts', None)
bpy.context.collection.objects.link(root)


def T(p):
    return (-p[0], -p[2], p[1])


def outline(hx, y0, y1, rt, n=10):
    """Closed outline (x, y): flat bottom, rounded top corners of radius rt."""
    pts = [(-hx, y0), (hx, y0)]
    for i in range(n + 1):
        a = i / n * math.pi / 2
        pts.append((hx - rt + rt * math.cos(a), y1 - rt + rt * math.sin(a)))
    for i in range(n + 1):
        a = math.pi / 2 + i / n * math.pi / 2
        pts.append((-hx + rt + rt * math.cos(a), y1 - rt + rt * math.sin(a)))
    return pts


def oval(cx, cy, rx, ry, n=48):
    return [(cx + rx * math.cos(2 * math.pi * i / n), cy + ry * math.sin(2 * math.pi * i / n)) for i in range(n)]


def sup(cx, cy, hx, hy, n=3.2, m=56):
    """Superellipse outline (rounded oval with nearly straight sides), like the tall rounded porthole of the Shinkansen end doors."""
    pts = []
    for i in range(m):
        a = 2 * math.pi * i / m
        c, sn = math.cos(a), math.sin(a)
        pts.append((cx + hx * math.copysign(abs(c) ** (2 / n), c), cy + hy * math.copysign(abs(sn) ** (2 / n), sn)))
    return pts


def octagon(cx, cz, hx, hz, ch):
    return [(cx - hx + ch, cz - hz), (cx + hx - ch, cz - hz), (cx + hx, cz - hz + ch), (cx + hx, cz + hz - ch),
            (cx + hx - ch, cz + hz), (cx - hx + ch, cz + hz), (cx - hx, cz + hz - ch), (cx - hx, cz - hz + ch)]


class Part:
    def __init__(self, name, mat):
        self.name, self.mat = name, mat
        self.bm = bmesh.new()

    def box(self, c, size, bevel=.004, seg=2):
        res = bmesh.ops.create_cube(self.bm, size=1.0)
        vs = res['verts']
        for v in vs:
            v.co = (v.co.x * size[0] + c[0], v.co.y * size[1] + c[1], v.co.z * size[2] + c[2])
        if bevel > 0:
            edges = list({e for v in vs for e in v.link_edges})
            bmesh.ops.bevel(self.bm, geom=edges, offset=min(bevel, min(size) * .45), segments=seg, affect='EDGES')

    def prism(self, pts, z0, z1):
        a = [self.bm.verts.new((x, y, z0)) for x, y in pts]
        b = [self.bm.verts.new((x, y, z1)) for x, y in pts]
        n = len(pts)
        for i in range(n):
            j = (i + 1) % n
            self.bm.faces.new((a[i], a[j], b[j], b[i]))
        self.bm.faces.new(a)
        self.bm.faces.new(list(reversed(b)))

    def ring(self, outer, inner, z0, z1):
        """Annulus prism between two outlines with the same point count / order."""
        n = len(outer)
        oa = [self.bm.verts.new((x, y, z0)) for x, y in outer]
        ob = [self.bm.verts.new((x, y, z1)) for x, y in outer]
        ia = [self.bm.verts.new((x, y, z0)) for x, y in inner]
        ib = [self.bm.verts.new((x, y, z1)) for x, y in inner]
        for i in range(n):
            j = (i + 1) % n
            self.bm.faces.new((oa[i], oa[j], ia[j], ia[i]))
            self.bm.faces.new((ob[j], ob[i], ib[i], ib[j]))
            self.bm.faces.new((oa[j], oa[i], ob[i], ob[j]))
            self.bm.faces.new((ia[i], ia[j], ib[j], ib[i]))

    def prism_y(self, pts_xz, y0, y1):
        a = [self.bm.verts.new((x, y0, z)) for x, z in pts_xz]
        b = [self.bm.verts.new((x, y1, z)) for x, z in pts_xz]
        n = len(pts_xz)
        for i in range(n):
            j = (i + 1) % n
            self.bm.faces.new((a[i], a[j], b[j], b[i]))
        self.bm.faces.new(a)
        self.bm.faces.new(list(reversed(b)))

    def cyl_y(self, cx, y0, y1, cz, r, n=20):
        a = [self.bm.verts.new((cx + r * math.cos(2 * math.pi * i / n), y0, cz + r * math.sin(2 * math.pi * i / n))) for i in range(n)]
        b = [self.bm.verts.new((cx + r * math.cos(2 * math.pi * i / n), y1, cz + r * math.sin(2 * math.pi * i / n))) for i in range(n)]
        for i in range(n):
            j = (i + 1) % n
            self.bm.faces.new((a[i], b[i], b[j], a[j]))
        self.bm.faces.new(list(reversed(a)))
        self.bm.faces.new(b)

    def cyl_z(self, cx, cy, z0, z1, r, n=16):
        a = [self.bm.verts.new((cx + r * math.cos(2 * math.pi * i / n), cy + r * math.sin(2 * math.pi * i / n), z0)) for i in range(n)]
        b = [self.bm.verts.new((cx + r * math.cos(2 * math.pi * i / n), cy + r * math.sin(2 * math.pi * i / n), z1)) for i in range(n)]
        for i in range(n):
            j = (i + 1) % n
            self.bm.faces.new((a[i], a[j], b[j], b[i]))
        self.bm.faces.new(a)
        self.bm.faces.new(list(reversed(b)))

    def finish(self):
        for v in self.bm.verts:
            v.co = T(v.co)
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)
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
        mod.split_angle = math.radians(35)
        return sum(len(p.vertices) - 2 for p in mesh.polygons)


def rrect(cx, cy, hx, hy, r, n=8):
    pts = []
    for (sx, sy, a0) in ((1, 1, 0), (-1, 1, math.pi / 2), (-1, -1, math.pi), (1, -1, 3 * math.pi / 2)):
        for k in range(n + 1):
            a = a0 + k / n * math.pi / 2
            pts.append((cx + sx * (hx - r) + r * math.cos(a), cy + sy * (hy - r) + r * math.sin(a)))
    return pts


tri = 0
# one single sliding leaf (end/gangway doors are single leaf), pale grey-white like the real ones, small rounded corners
fr = Part('Door_Frame', 'Door_Frame')
fr.ring(outline(HX, 0.0, TOP, .001), outline(IX, 0.02, ITOP, RI), ZF, ZL0)
tri += fr.finish()

leaf = Part('Door_Leaf', 'Door_Blue')
leaf.prism(outline(IX + .004, .02, ITOP + .004, RI + .004), ZL0, ZL1)
tri += leaf.finish()

hd = Part('Door_Header', 'Door_Frame')                                                    # header cover band with a drip lip, as above the real door
hd.box((0, 1.965, ZL0 - .006), (.90, .105, .012), bevel=.004)
hd.box((0, 1.905, ZL0 - .010), (.90, .012, .020), bevel=.004)
tri += hd.finish()

st = Part('Door_Steel', 'Door_Steel')                                                    # static: nosing ring and sill
st.ring(outline(IX + .002, .018, ITOP + .002, RI + .002), outline(IX - .010, .028, ITOP - .010, RI - .010), ZF - .002, ZL0 + .004)   # nosing ring
st.box((0, .011, ZF + .06), (.96, .022, .24), bevel=.003)
for k in range(30):
    st.box((-.435 + k * .030, .0235, ZF + .07), (.012, .003, .13), bevel=0)
tri += st.finish()

ls = Part('Door_LeafSteel', 'Door_Steel')                                                  # moves with the leaf
ls.box((0, .10, ZL0 - .003), (.78, .16, .006), bevel=.003)                              # kick plate
for sx in (-1, 1):                                                                       # recessed vertical grab handles on both door edges
    for yy in (.66, 1.58):
        ls.cyl_z(sx * .405, yy, ZL0 - .004, ZL0 - .034, .0085)
    ls.cyl_y(sx * .405, .62, 1.62, ZL0 - .034, .0125)
ls.ring(rrect(0, 1.50, .125, .340, .11), rrect(0, 1.50, .100, .315, .092), ZL0 - .0110, ZL0 - .0030)   # window bezel: narrow tall stadium slot
tri += ls.finish()

pk = Part('Door_Dark', 'Door_Dark')
for sx in (-1, 1):
    pk.box((sx * .405, 1.12, ZL0 - .002), (.062, 1.12, .006), bevel=.002)              # dark recess pocket behind each handle
tri += pk.finish()

og = Part('Door_Orange', 'Door_Orange')
og.box((0, .0235, ZF - .02), (.90, .003, .014), bevel=0)
tri += og.finish()

gl = Part('Door_Glass', 'Door_Glass')
gl.prism(rrect(0, 1.50, .103, .318, .094), ZL0 - .0100, ZL0 - .0040)
tri += gl.finish()

bpy.ops.object.select_all(action='SELECT')
bpy.context.view_layer.objects.active = root
bpy.ops.export_scene.fbx(filepath=str(OUT_DIR / 'RearDoor.fbx'), use_selection=True,
                         axis_forward='-Z', axis_up='Y', apply_unit_scale=True,
                         apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                         object_types={'EMPTY', 'MESH'}, mesh_smooth_type='FACE', path_mode='COPY',
                         embed_textures=False, use_mesh_modifiers=True)
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT / 'tools/passenger/RearDoor.blend'))
print('REARDOOR_OK tris=%d' % tri)
