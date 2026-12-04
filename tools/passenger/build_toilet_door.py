"""Washroom sliding door leaf and the door-header sign plate, modelled in Blender (replaces the flat boxes, bars and plain pink plate built in code).
Authoring frame = Unity car frame (x across, y up, z along the car), absolute car coordinates; converted to Blender (-x,-z,y) on export
(the ATO FBX import mirrors x, so the car frame comes out unchanged).
Door leaf: x .392-.428 (passage face at the low-x side), z 17.60-18.32, y .02-2.00.
Objects named Door_* move with the door; Sign_* stay on the partition above it.
  Door_Leaf (blue, bevelled edges, shallow recessed upper panel), Door_Steel (kick plate, window bezel, pull bar and posts, edge nosing),
  Door_Glass (frosted oval light), Door_Dark (occupancy indicator housing), Sign_Plate (dark plate), Sign_Steel (bezel).
Run: blender --background --python tools/passenger/build_toilet_door.py
"""
import math
import bpy
import bmesh
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
OUT_DIR = ROOT / 'Assets/Models/Cab/Passenger'
bpy.ops.wm.read_factory_settings(use_empty=True)

PX = .41
DZ0, DZ1 = 17.60, 18.32
DC = (DZ0 + DZ1) / 2
FACE = PX - .018              # passage-side face of the leaf

MATS = {'Door_Blue': ((.06, .16, .44), 0.15, .38), 'Door_Steel': ((.72, .73, .74), 1.0, .30), 'Door_Glass': ((.74, .82, .84), 0.0, .15),
        'Door_Dark': ((.03, .035, .045), 0.0, .35), 'Sign_Plate': ((.035, .045, .075), 0.0, .40), 'Sign_Steel': ((.72, .73, .74), 1.0, .30), 'Sign_Face': ((1, 1, 1), 0.0, .35)}
bl_mats = {}
for name, (rgb, m, r) in MATS.items():
    mt = bpy.data.materials.new(name)
    mt.use_nodes = True
    b = mt.node_tree.nodes.get('Principled BSDF')
    b.inputs['Base Color'].default_value = (*rgb, 1)
    b.inputs['Metallic'].default_value = m
    b.inputs['Roughness'].default_value = r
    bl_mats[name] = mt

root = bpy.data.objects.new('Toilet_Door_Parts', None)
bpy.context.collection.objects.link(root)


def T(p):
    return (-p[0], -p[2], p[1])


class Part:
    def __init__(self, name, mat):
        self.name, self.mat = name, mat
        self.bm = bmesh.new()

    def box(self, c, size, bevel=.004, seg=2):
        res = bmesh.ops.create_cube(self.bm, size=1.0)
        vs = res['verts']
        for v in vs:
            v.co = (v.co.x * size[0] + c[0], v.co.y * size[1] + c[1], v.co.z * size[2] + c[2])   # Unity coords for now
        if bevel > 0:
            edges = list({e for v in vs for e in v.link_edges})
            bmesh.ops.bevel(self.bm, geom=edges, offset=min(bevel, min(size) * .45), segments=seg, affect='EDGES')

    def prism_oval(self, cx, cy, cz, rz, ry, x0, x1, n=48):
        """Oval prism: ellipse in the (z,y) plane, extruded from x0 to x1."""
        a = [self.bm.verts.new((x0, cy + ry * math.sin(2 * math.pi * i / n), cz + rz * math.cos(2 * math.pi * i / n))) for i in range(n)]
        b = [self.bm.verts.new((x1, cy + ry * math.sin(2 * math.pi * i / n), cz + rz * math.cos(2 * math.pi * i / n))) for i in range(n)]
        for i in range(n):
            j = (i + 1) % n
            self.bm.faces.new((a[i], a[j], b[j], b[i]))
        self.bm.faces.new(a)
        self.bm.faces.new(list(reversed(b)))

    def ring_oval(self, cx, cy, cz, rz0, ry0, rz1, ry1, x0, x1, n=56):
        """Oval annulus prism: outer (rz1,ry1) and inner (rz0,ry0) ellipses in the (z,y) plane, from x0 (front) to x1."""
        def ring(rz, ry, x):
            return [self.bm.verts.new((x, cy + ry * math.sin(2 * math.pi * i / n), cz + rz * math.cos(2 * math.pi * i / n))) for i in range(n)]
        of, ob, inf, inb = ring(rz1, ry1, x0), ring(rz1, ry1, x1), ring(rz0, ry0, x0), ring(rz0, ry0, x1)
        for i in range(n):
            j = (i + 1) % n
            self.bm.faces.new((of[i], of[j], inf[j], inf[i]))      # front annulus
            self.bm.faces.new((ob[j], ob[i], ob[i] if False else inb[i], inb[j]))   # back annulus
            self.bm.faces.new((of[j], of[i], ob[i], ob[j]))        # outer wall
            self.bm.faces.new((inf[i], inf[j], inb[j], inb[i]))    # inner wall

    def cylinder_x(self, x0, x1, cy, cz, r, n=20):
        a = [self.bm.verts.new((x0, cy + r * math.sin(2 * math.pi * i / n), cz + r * math.cos(2 * math.pi * i / n))) for i in range(n)]
        b = [self.bm.verts.new((x1, cy + r * math.sin(2 * math.pi * i / n), cz + r * math.cos(2 * math.pi * i / n))) for i in range(n)]
        for i in range(n):
            j = (i + 1) % n
            self.bm.faces.new((a[i], a[j], b[j], b[i]))
        self.bm.faces.new(a)
        self.bm.faces.new(list(reversed(b)))

    def cylinder_y(self, cx, cy0, cy1, cz, r, n=20):
        a = [self.bm.verts.new((cx + r * math.cos(2 * math.pi * i / n), cy0, cz + r * math.sin(2 * math.pi * i / n))) for i in range(n)]
        b = [self.bm.verts.new((cx + r * math.cos(2 * math.pi * i / n), cy1, cz + r * math.sin(2 * math.pi * i / n))) for i in range(n)]
        for i in range(n):
            j = (i + 1) % n
            self.bm.faces.new((a[i], b[i], b[j], a[j]))
        self.bm.faces.new(list(reversed(a)))
        self.bm.faces.new(b)

    def finish(self):
        for v in self.bm.verts:
            v.co = T(v.co)
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)
        # mirrored axis conversion flips winding; recalc above fixes outward direction only for closed shells, which all of these are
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


tri = 0
# leaf: bevelled slab, a shallow raised field on the passage face
leaf = Part('Door_Leaf', 'Door_Blue')
leaf.box((PX, 1.01, DC), (.036, 1.98, DZ1 - DZ0), bevel=.007, seg=3)
leaf.box((FACE - .0015, 1.40, DC), (.004, 1.10, DZ1 - DZ0 - .16), bevel=.0015, seg=2)      # raised upper field
leaf.box((FACE - .0015, .64, DC), (.004, .62, DZ1 - DZ0 - .16), bevel=.0015, seg=2)        # raised lower field (above the louvre)
tri += leaf.finish()

steel = Part('Door_Steel', 'Door_Steel')
steel.box((PX - .002, .10, DC), (.044, .16, DZ1 - DZ0 - .04), bevel=.004)                  # kick plate
HZ = DZ1 - .10                                                                              # handle line
steel.box((FACE - .0025, .98, HZ), (.005, .50, .052), bevel=.0022)                          # slim back plate under the pull
for yy in (.80, 1.16):
    steel.cylinder_x(FACE - .0025, FACE - .036, yy, HZ, .0085)                              # round standoffs
steel.cylinder_y(FACE - .036, .74, 1.22, HZ, .0125)                                         # round stainless pull bar
steel.box((PX + .0, 1.01, DZ1 - .004), (.040, 1.98, .010), bevel=.003)                     # leading-edge nosing
steel.box((PX + .0, 1.01, DZ0 + .004), (.040, 1.98, .010), bevel=.003)                     # trailing-edge nosing
# window bezel: a proper oval ring standing proud of the raised field, glass sits behind it
steel.ring_oval(0, 1.52, DC - .06, .108, .262, .130, .284, FACE - .0080, FACE - .0030)
tri += steel.finish()

glass = Part('Door_Glass', 'Door_Glass')
glass.prism_oval(0, 1.52, DC - .06, .112, .266, FACE - .0062, FACE - .0010)
tri += glass.finish()


# header sign: dark plate with a slim steel bezel; the text is added in Unity in front of it
plate = Part('Sign_Plate', 'Sign_Plate')
plate.box((PX - .0205, 2.17, DC), (.008, .13, .40), bevel=.003)
tri += plate.finish()
sb = Part('Sign_Steel', 'Sign_Steel')
sb.box((PX - .0195, 2.17 + .0725, DC), (.014, .015, .43), bevel=.003)
sb.box((PX - .0195, 2.17 - .0725, DC), (.014, .015, .43), bevel=.003)
sb.box((PX - .0195, 2.17, DC - .2075), (.014, .13, .015), bevel=.003)
sb.box((PX - .0195, 2.17, DC + .2075), (.014, .13, .015), bevel=.003)
tri += sb.finish()

# sign face: a textured quad (Toilet_Sign.png, built by build_toilet_sign.py) sitting just in front of the plate
face = Part('Sign_Face', 'Sign_Face')
fx = PX - .0205 - .0042
hz, hy = .19, .055
pts = [(fx, 2.17 - hy, DC + hz, 0, 0), (fx, 2.17 - hy, DC - hz, 1, 0), (fx, 2.17 + hy, DC - hz, 1, 1), (fx, 2.17 + hy, DC + hz, 0, 1)]
vs = [face.bm.verts.new(p[:3]) for p in pts]
f1 = face.bm.faces.new(vs)
uvl = face.bm.loops.layers.uv.new('UVMap')
for lp, p in zip(f1.loops, pts):
    lp[uvl].uv = (p[3], p[4])
tri += face.finish()

bpy.ops.object.select_all(action='SELECT')
bpy.context.view_layer.objects.active = root
bpy.ops.export_scene.fbx(filepath=str(OUT_DIR / 'ToiletDoor.fbx'), use_selection=True,
                         axis_forward='-Z', axis_up='Y', apply_unit_scale=True,
                         apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                         object_types={'EMPTY', 'MESH'}, mesh_smooth_type='FACE', path_mode='COPY',
                         embed_textures=False, use_mesh_modifiers=True)
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT / 'tools/passenger/ToiletDoor.blend'))
print('DOOR_OK tris=%d' % tri)
