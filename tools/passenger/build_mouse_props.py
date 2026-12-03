"""Mouse props for the cab / car-2 mouse corner, modelled in Blender: mouse door (moulded arch surround, panelled leaf on a hinge empty, brass knob, hinges,
paw plaque, coir doormat), woven mouse nest, signal flags. Unity (Car2CounterBuild / CabMouseBuild) instantiates the FBX and maps materials by object-name keyword.
Local frame (Unity frame): x across, y up (floor = 0), z outward from the wall (+z = into the room). Door: opening centred at x = 0, 20 x 28 cm.
Run: blender --background --python tools/passenger/build_mouse_props.py
"""
import math
import random
import bpy
import bmesh
from pathlib import Path

ROOT_DIR = Path(__file__).resolve().parents[2]
OUT_DIR = ROOT_DIR / 'Assets/Models/Cab/Mouse'
OUT_DIR.mkdir(parents=True, exist_ok=True)


def T(p):
    return (-p[0], -p[2], p[1])


class Scene:
    def __init__(self, name):
        bpy.ops.wm.read_factory_settings(use_empty=True)
        self.root = bpy.data.objects.new(name, None)
        bpy.context.collection.objects.link(self.root)
        self.mat = {}

    def material(self, name):
        if name not in self.mat:
            m = bpy.data.materials.new(name)
            m.diffuse_color = (.6, .6, .6, 1)
            self.mat[name] = m
        return self.mat[name]

    def empty(self, name, loc, parent=None):
        e = bpy.data.objects.new(name, None)
        bpy.context.collection.objects.link(e)
        e.parent = parent or self.root
        e.location = T(loc)
        return e

    def export(self, fname):
        bpy.ops.object.select_all(action='SELECT')
        bpy.context.view_layer.objects.active = self.root
        bpy.ops.export_scene.fbx(filepath=str(OUT_DIR / fname), use_selection=True,
                                 axis_forward='-Z', axis_up='Y', apply_unit_scale=True,
                                 apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                                 object_types={'EMPTY', 'MESH'}, mesh_smooth_type='FACE', path_mode='COPY',
                                 embed_textures=False, use_mesh_modifiers=True)


class Part:
    """One mesh object (one material); geometry is written in Unity-frame coordinates, relative to `origin` (a point in the same frame)."""

    def __init__(self, sc, name, matname, parent=None, origin=(0, 0, 0), smooth=True):
        name = name if '__' in name else name + '__' + matname
        self.sc, self.name, self.matname, self.parent, self.origin, self.smooth = sc, name, matname, parent, origin, smooth
        self.bm = bmesh.new()

    def box(self, c, size, bevel=0.0, rot=None):
        res = bmesh.ops.create_cube(self.bm, size=1.0)
        vs = res['verts']
        for v in vs:
            x, y, z = v.co.x * size[0], v.co.y * size[1], v.co.z * size[2]
            if rot is not None:
                x, y, z = rot(x, y, z)
            v.co = (x + c[0], y + c[1], z + c[2])
        if bevel > 0:
            edges = list({e for v in vs for e in v.link_edges})
            bmesh.ops.bevel(self.bm, geom=edges, offset=min(bevel, min(size) * .45), segments=2, affect='EDGES')

    def sphere(self, c, r, scale=(1, 1, 1), seg=10, ring=7, rot=None):
        res = bmesh.ops.create_uvsphere(self.bm, u_segments=seg, v_segments=ring, radius=1.0)
        for v in res['verts']:
            x, y, z = v.co.x * r * scale[0], v.co.y * r * scale[1], v.co.z * r * scale[2]
            if rot is not None:
                x, y, z = rot(x, y, z)
            v.co = (x + c[0], y + c[1], z + c[2])

    def lathe(self, prof, c=(0, 0, 0), seg=24, xf=None, cap_open=False):
        """surface of revolution about the y axis: prof = [(radius, y), ...] bottom to top (radius 0 closes the pole). xf(x,y,z) maps local points (axis tilt etc.)."""
        rings = []
        for (r, y) in prof:
            if r <= 1e-6:
                p = (0.0, y, 0.0)
                if xf: p = xf(*p)
                rings.append([self.bm.verts.new((p[0] + c[0], p[1] + c[1], p[2] + c[2]))])
            else:
                ring = []
                for k in range(seg):
                    a = 2 * math.pi * k / seg
                    p = (r * math.cos(a), y, r * math.sin(a))
                    if xf: p = xf(*p)
                    ring.append(self.bm.verts.new((p[0] + c[0], p[1] + c[1], p[2] + c[2])))
                rings.append(ring)
        for i in range(len(rings) - 1):
            A, B = rings[i], rings[i + 1]
            for k in range(seg):
                j = (k + 1) % seg
                try:
                    if len(A) == 1:
                        self.bm.faces.new((A[0], B[j], B[k]))
                    elif len(B) == 1:
                        self.bm.faces.new((A[k], A[j], B[0]))
                    else:
                        self.bm.faces.new((A[k], A[j], B[j], B[k]))
                except ValueError:
                    pass
        if not cap_open:
            for ring in (rings[0], rings[-1]):
                if len(ring) > 2:
                    try:
                        self.bm.faces.new(ring)
                    except ValueError:
                        pass

    def tube(self, pts, r0, r1=None, sides=6):
        r1 = r0 if r1 is None else r1
        rings = []
        n = len(pts)
        for i, p in enumerate(pts):
            a = pts[max(i - 1, 0)]
            b = pts[min(i + 1, n - 1)]
            t = (b[0] - a[0], b[1] - a[1], b[2] - a[2])
            L = math.sqrt(t[0] ** 2 + t[1] ** 2 + t[2] ** 2) or 1.0
            t = (t[0] / L, t[1] / L, t[2] / L)
            up = (0, 1, 0) if abs(t[1]) < .9 else (1, 0, 0)
            nx = (t[1] * up[2] - t[2] * up[1], t[2] * up[0] - t[0] * up[2], t[0] * up[1] - t[1] * up[0])
            Ln = math.sqrt(sum(c * c for c in nx)) or 1.0
            nx = (nx[0] / Ln, nx[1] / Ln, nx[2] / Ln)
            ny = (t[1] * nx[2] - t[2] * nx[1], t[2] * nx[0] - t[0] * nx[2], t[0] * nx[1] - t[1] * nx[0])
            rr = r0 + (r1 - r0) * i / max(n - 1, 1)
            ring = []
            for k in range(sides):
                a2 = 2 * math.pi * k / sides
                ring.append(self.bm.verts.new((p[0] + rr * (math.cos(a2) * nx[0] + math.sin(a2) * ny[0]),
                                               p[1] + rr * (math.cos(a2) * nx[1] + math.sin(a2) * ny[1]),
                                               p[2] + rr * (math.cos(a2) * nx[2] + math.sin(a2) * ny[2]))))
            rings.append(ring)
        for i in range(n - 1):
            for k in range(sides):
                j = (k + 1) % sides
                self.bm.faces.new((rings[i][k], rings[i][j], rings[i + 1][j], rings[i + 1][k]))
        self.bm.faces.new(rings[0])
        self.bm.faces.new(list(reversed(rings[-1])))

    def solid_xy(self, pts, z0, z1):
        """convex outline in xy extruded along z."""
        a = [self.bm.verts.new((x, y, z0)) for x, y in pts]
        b = [self.bm.verts.new((x, y, z1)) for x, y in pts]
        n = len(pts)
        for i in range(n):
            j = (i + 1) % n
            self.bm.faces.new((a[i], a[j], b[j], b[i]))
        self.bm.faces.new(a)
        self.bm.faces.new(list(reversed(b)))

    def ring_xy(self, lo, li, z0, z1):
        """band between an outer loop and an inner loop (open at the bottom, same point count), extruded z0..z1."""
        a0 = [self.bm.verts.new((x, y, z0)) for x, y in lo]
        a1 = [self.bm.verts.new((x, y, z1)) for x, y in lo]
        b0 = [self.bm.verts.new((x, y, z0)) for x, y in li]
        b1 = [self.bm.verts.new((x, y, z1)) for x, y in li]
        for k in range(len(lo) - 1):
            j = k + 1
            self.bm.faces.new((a0[k], a0[j], a1[j], a1[k]))
            self.bm.faces.new((a1[k], a1[j], b1[j], b1[k]))
            self.bm.faces.new((b1[k], b1[j], b0[j], b0[k]))
        # close the two bottom ends
        self.bm.faces.new((a0[0], a1[0], b1[0], b0[0]))
        self.bm.faces.new((a1[-1], a0[-1], b0[-1], b1[-1]))

    def sheet(self, grid, double=True):
        """grid[i][j] -> vertex positions (rows i, cols j) as one surface."""
        vs = [[self.bm.verts.new(p) for p in row] for row in grid]
        for i in range(len(vs) - 1):
            for j in range(len(vs[0]) - 1):
                try:
                    self.bm.faces.new((vs[i][j], vs[i][j + 1], vs[i + 1][j + 1], vs[i + 1][j]))
                except ValueError:
                    pass
        return vs

    def sweep_arch(self, path, prof, centre_y):
        """sweep a 2D moulding profile [(d outward, z), ...] along an arch outline path [(x, y), ...] (smooth, rounded surround)."""
        n = len(path)
        rows = []
        for (d, z) in prof:
            row = []
            for i, p in enumerate(path):
                a = path[max(i - 1, 0)]
                b = path[min(i + 1, n - 1)]
                tx, ty = b[0] - a[0], b[1] - a[1]
                L = math.hypot(tx, ty) or 1.0
                nx, ny = ty / L, -tx / L
                if nx * p[0] + ny * (p[1] - centre_y) < 0:
                    nx, ny = -nx, -ny
                row.append(self.bm.verts.new((p[0] + nx * d, p[1] + ny * d, z)))
            rows.append(row)
        for r in range(len(rows) - 1):
            for i in range(n - 1):
                self.bm.faces.new((rows[r][i], rows[r][i + 1], rows[r + 1][i + 1], rows[r + 1][i]))

    def bevel_all(self, off, seg=2):
        bmesh.ops.bevel(self.bm, geom=list(self.bm.edges), offset=off, segments=seg, affect='EDGES')

    def finish(self, double=False, split=50):
        o = self.origin
        for v in self.bm.verts:
            c = v.co
            v.co = T((c.x + o[0], c.y + o[1], c.z + o[2]))
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)
        if double:
            geom = list(self.bm.faces)
            dup = bmesh.ops.duplicate(self.bm, geom=geom)
            nf = [f for f in dup['geom'] if isinstance(f, bmesh.types.BMFace)]
            bmesh.ops.reverse_faces(self.bm, faces=nf)
        mesh = bpy.data.meshes.new(self.name)
        self.bm.to_mesh(mesh)
        self.bm.free()
        mesh.materials.append(self.sc.material(self.matname))
        for p in mesh.polygons:
            p.use_smooth = self.smooth
        ob = bpy.data.objects.new(self.name, mesh)
        bpy.context.collection.objects.link(ob)
        ob.parent = self.parent or self.sc.root
        if split:
            mod = ob.modifiers.new('es', 'EDGE_SPLIT')
            mod.split_angle = math.radians(split)
        return ob


def arch_loop(w, h, y0=0.0, nside=2, narc=14):
    """open arch outline: right foot -> up the right side -> semicircular head -> down the left side to the left foot."""
    r = w * .5
    yb = y0 + h - r
    pts = [(r, y0 + (yb - y0) * i / nside) for i in range(nside + 1)]
    for k in range(1, narc):
        a = k / narc * math.pi
        pts.append((r * math.cos(a), yb + r * math.sin(a)))
    pts += [(-r, yb - (yb - y0) * i / nside) for i in range(nside + 1)]
    return pts


def shifted(pts, dx):
    return [(x + dx, y) for x, y in pts]


# ------------------------------------------------------------------------------------------------ door
def build_door():
    sc = Scene('Mouse_Door_Parts')
    W, H = .20, .28
    # --- moulded surround: one smooth rounded bead-and-cove moulding swept round the arch (no stepped boxes)
    fr = Part(sc, 'Door_Frame_Wood', 'wood')
    hole = arch_loop(W, H, 0.0, 3, 20)
    prof = [(0.0, .003), (.003, .010), (.008, .017), (.015, .023), (.024, .026), (.033, .024), (.040, .018), (.044, .0125), (.050, .0105), (.056, .0075), (.061, .004), (.064, .0015)]
    prof = [(d * .72, z * .85) for (d, z) in prof]
    fr.sweep_arch(hole, prof, H - W * .5)
    fr.sphere((0, H + .038, .027), .018, (1.15, 1.0, .62), 12, 8)                      # rounded keystone boss
    for sx in (-1, 1):
        fr.sphere((sx * (W * .5 + .040), .016, .018), .017, (1.0, .95, .85), 10, 7)    # soft plinth knobs
    fr.sphere((0, .006, .050), .020, (4.2, .22, 2.1), 12, 6) if False else None
    fr.finish(split=0)

    dk = Part(sc, 'Door_Dark_Back', 'dark')
    dk.solid_xy(arch_loop(W, H) + [(-W * .5, 0), ][:0], .002, .004) if False else None
    pts = arch_loop(W, H)
    dk.solid_xy(pts, .002, .004)
    dk.finish(split=50)

    # --- leaf: origin = hinge pin. Leaf extends -x from the hinge, hinge sits on the +x side of the opening.
    hinge_pos = (W * .5 - .008, 0.0, .016)
    hg = None
    LW = W - .016
    lp = arch_loop(LW, H - .004, 0.0, 2, 12)
    lp = shifted(lp, -LW * .5)            # hinge side at x = 0, free side at x = -LW
    lf = Part(sc, 'Door_Leaf_Wood', 'leaf', origin=hinge_pos)
    lf.solid_xy(lp, 0.0, .011)
    # raised panels (two stacked) and a rail line, lower panel rectangular, upper panel arched
    pw = LW - .040
    up_pts = shifted(arch_loop(pw, H * .52, H * .44, 2, 10), -LW * .5)
    lf.solid_xy(up_pts, .011, .0145)
    lo_pts = shifted([(pw * .5, .026), (-pw * .5, .026), (-pw * .5, H * .38), (pw * .5, H * .38)], -LW * .5)
    lf.solid_xy(lo_pts, .011, .0145)
    lf.box((-LW * .5, H * .405, .0125), (LW - .016, .010, .004), bevel=.001)       # rail between the panels
    for k in range(3):
        lf.box((-LW * .5 + (k - 1) * pw * .30, .008, .0128), (.002, .020, .003))    # plank gaps near the foot
    lf.finish(split=35)
    kn = Part(sc, 'Door_Knob_Brass', 'brass', origin=hinge_pos)
    kn.sphere((-LW + .032, .105, .026), .0095, (1, 1, 1), 12, 8)
    kn.box((-LW + .032, .105, .0150), (.028, .028, .004), bevel=.0012)            # little escutcheon
    kn.finish(split=60)
    hn = Part(sc, 'Door_Hinge_Metal', 'metal', origin=hinge_pos)
    for y in (.045, .205):
        hn.box((-.020, y, .0135), (.040, .011, .0030), bevel=.0008)              # strap on the leaf
        hn.box((.0, y, .0075), (.009, .016, .009), bevel=.002)                  # knuckle
    hn.finish(split=45)

    # --- paw plaque above the arch
    py = H + .085
    pl = Part(sc, 'Door_Plaque_Wood', 'wood')
    pl.box((0, py, .010), (.112, .048, .012), bevel=.003)
    pl.finish(split=40)
    paw = Part(sc, 'Door_Paw_Dark', 'dark')
    zf = .0175
    paw.sphere((0, py - .007, zf), .0085, (1.0, .85, .25), 10, 6)
    for dx in (-.0165, -.0055, .0055, .0165):
        paw.sphere((dx, py + .0075 + (0.0035 if abs(dx) < .01 else 0), zf), .0042, (1, 1.2, .25), 8, 5)
    for dx in (-.04, .04):
        paw.sphere((dx, py + (.011 if dx < 0 else -.011), zf), .0028, (1, 1, .3), 6, 4)  # two nail-head studs
    paw.finish(split=60)

    # --- coir doormat (centred, floor level, extends in +z in front of the door)
    mt = Part(sc, 'Door_Mat_Coir', 'coir')
    mt.box((0, .004, .050), (.240, .008, .092), bevel=.003)
    mt.finish(split=40)
    ms = Part(sc, 'Door_Mat_Stripe', 'stripe')
    for z in (.020, .034, .066, .080):
        ms.box((0, .0085, z), (.200, .002, .005))
    ms.finish(split=60)
    mf = Part(sc, 'Door_Mat_Fringe', 'coir')
    rnd = random.Random(5)
    for k in range(26):
        x = -.115 + k * .0092
        mf.box((x, .0035, .0975 + rnd.random() * .004), (.0035, .005, .012 + rnd.random() * .006), rot=None)
    mf.finish(split=60)
    sc.export('MouseDoor.fbx')
    bpy.ops.wm.save_as_mainfile(filepath=str(ROOT_DIR / 'tools/passenger/MouseProps_Door.blend'))


# ------------------------------------------------------------------------------------------------ nest
def build_nest():
    sc = Scene('Mouse_Nest_Parts')
    rnd = random.Random(11)
    R, HGT = .165, .115
    tw = Part(sc, 'Nest_Twigs', 'twig')
    levels = 6
    for lv in range(levels):
        t = lv / (levels - 1)
        y = .012 + t * HGT * .9
        rad = R * (0.62 + .38 * math.sin(math.pi * (.15 + .8 * t)))          # bulging bowl profile
        for k in range(15):
            a0 = rnd.random() * 2 * math.pi
            span = math.radians(55 + rnd.random() * 70)
            pts = []
            for i in range(9):
                a = a0 + span * i / 8
                rr = rad + (rnd.random() - .5) * .012 + .006 * math.sin(i * 1.7 + k)
                pts.append((rr * math.cos(a), y + (rnd.random() - .5) * .014 + .012 * (i / 8) * (1 if k % 2 else -1), rr * math.sin(a)))
            tw.tube(pts, .0032 + rnd.random() * .0022, .0026 + rnd.random() * .0018, 5)
    tw.finish(split=55)
    sr = Part(sc, 'Nest_Straw', 'straw')
    for k in range(70):                                                      # straws poking out and over the rim
        a = rnd.random() * 2 * math.pi
        t = rnd.random()
        rad = R * (0.75 + .25 * t)
        y = .02 + t * HGT
        L = .05 + rnd.random() * .07
        out = (math.cos(a), 0, math.sin(a))
        tilt = .25 + rnd.random() * .9
        d = (out[0] * math.cos(tilt) * (1 if rnd.random() > .15 else -1), math.sin(tilt) * (1 if rnd.random() > .4 else -.4), out[2] * math.cos(tilt))
        p0 = (rad * math.cos(a), y, rad * math.sin(a))
        p1 = (p0[0] + d[0] * L * .5 + (rnd.random() - .5) * .01, p0[1] + d[1] * L * .5, p0[2] + d[2] * L * .5 + (rnd.random() - .5) * .01)
        p2 = (p0[0] + d[0] * L, p0[1] + d[1] * L * .8, p0[2] + d[2] * L)
        sr.tube([p0, p1, p2], .0016 + rnd.random() * .0008, .0009, 4)
    sr.finish(split=60)
    ln = Part(sc, 'Nest_Lining', 'lining')                                       # concave bed (a real hollow, not a mound): shredded-cloth lining
    ln.lathe([(R * .80, HGT * .93), (R * .76, HGT * .72), (R * .64, .062), (R * .42, .040), (R * .20, .033), (0, .032)], (0, 0, 0), 24, cap_open=True)
    ln.finish(double=True, split=0)
    ps = Part(sc, 'Nest_Paper_Bits', 'paper')
    rp2 = random.Random(23)
    for k in range(16):                                                      # torn paper bits and fluff on the bed
        a2 = rp2.random() * 6.283
        rr2 = rp2.random() * R * .5
        ang = rp2.random() * 6.283
        ps.box((rr2 * math.cos(a2), .040 + rp2.random() * .016, rr2 * math.sin(a2)), (.03 + rp2.random() * .02, .002, .012 + rp2.random() * .01),
               rot=lambda x, y, z, aa=ang: (x * math.cos(aa) - z * math.sin(aa), y, x * math.sin(aa) + z * math.cos(aa)))
    ps.finish(split=0)
    ln2 = Part(sc, 'Nest_Lining_Rim', 'lining')
    ln2.tube([(R * .78 * math.cos(2 * math.pi * i / 24), HGT * .98, R * .78 * math.sin(2 * math.pi * i / 24)) for i in range(25)], .011, .011, 7)
    ln2.finish(split=0)
    for name, mat, count, seed in (('Nest_Cloth_Red', 'cloth_red', 3, 1), ('Nest_Cloth_Blue', 'cloth_blue', 3, 2), ('Nest_Cloth_Linen', 'cloth_linen', 3, 3)):
        cl = Part(sc, name, mat)
        rr = random.Random(seed * 7)
        for k in range(count):
            a = rr.random() * 2 * math.pi
            rad = R * (.35 + rr.random() * .5)
            ang = rr.random() * math.pi
            c, s = math.cos(ang), math.sin(ang)
            grid = []
            L, Wd = .05 + rr.random() * .04, .010 + rr.random() * .006
            base = (rad * math.cos(a), 0.045 + rr.random() * .03, rad * math.sin(a))
            for i in range(7):
                row = []
                for j in range(2):
                    u = (i / 6 - .5) * L
                    v = (j - .5) * Wd
                    row.append((base[0] + u * c - v * s, base[1] + .008 * math.sin(i * 1.1 + k) + (0.006 if i % 2 else 0), base[2] + u * s + v * c))
                grid.append(row)
            cl.sheet(grid)
        cl.finish(double=True, split=0)
    sc.export('MouseNest.fbx')
    bpy.ops.wm.save_as_mainfile(filepath=str(ROOT_DIR / 'tools/passenger/MouseProps_Nest.blend'))


# ------------------------------------------------------------------------------------------------ flags
def build_flags():
    sc = Scene('Mouse_Flags_Parts')
    PH = .26
    base = Part(sc, 'Flag_Base_Metal', 'metal')
    base.box((0, .009, 0), (.095, .018, .044), bevel=.004)
    base.box((0, .020, 0), (.060, .004, .028), bevel=.001)
    base.finish(split=45)
    pole = Part(sc, 'Flag_Pole_Metal', 'metal')
    for sx in (-1, 1):
        pole.tube([(sx * .026, .018, 0), (sx * .026, PH * .5, 0), (sx * .026, PH, 0)], .0042, .0032, 8)
        pole.sphere((sx * .026, PH + .004, 0), .0058, (1, 1, 1), 8, 6)       # finial ball
    pole.finish(split=60)
    rp = Part(sc, 'Flag_Red_Pennant', 'flag_red')                             # triangular pennant, fluttering
    cols, rows = 9, 3
    L, Hh = .125, .085
    grid = []
    for i in range(cols):
        u = i / (cols - 1)
        hh = Hh * (1 - u)
        row = []
        for j in range(rows):
            v = j / (rows - 1)
            row.append((-.026 + .0045 + L * u, PH - .012 - Hh + hh * v + .004 * math.sin(u * 5) * 0, .014 * math.sin(u * 5.2 + v * .6) * u))
        grid.append(row)
    rp.sheet(grid)
    rp.finish(double=True, split=0)
    gp = Part(sc, 'Flag_Green_Banner', 'flag_green')                          # rectangular banner lower down
    cols, rows = 8, 5
    L, Hh = .105, .075
    grid = []
    for i in range(cols):
        u = i / (cols - 1)
        row = []
        for j in range(rows):
            v = j / (rows - 1)
            row.append((.026 + .0045 + L * u, PH - .105 - Hh + Hh * v, .012 * math.sin(u * 5.6 + v * .7) * u))
        grid.append(row)
    gp.sheet(grid)
    gp.finish(double=True, split=0)
    # hems and a white stripe on the banner so both read from a distance
    st = Part(sc, 'Flag_Hem_White', 'flag_white')
    for (x0, y0, w, h) in ((.026 + .0045, PH - .105 - .075, .105, .008), (.026 + .0045, PH - .105 - .008, .105, .008)):
        st.box((x0 + w * .5, y0 + h * .5, .0), (w, h, .0016))
    st.finish(split=60)
    sc.export('MouseFlags.fbx')
    bpy.ops.wm.save_as_mainfile(filepath=str(ROOT_DIR / 'tools/passenger/MouseProps_Flags.blend'))


def build_hole():
    """small stand-alone mouse hole (16 cm wide arch, no leaf): rounded moulding, a real recessed tunnel, tiny coir mat. +z = out of the wall, origin on the floor."""
    sc = Scene('Mouse_Hole_Parts')
    W, H = .16, .17
    path = arch_loop(W, H, 0.0, 3, 18)
    fr = Part(sc, 'Hole_Moulding', 'wood')
    prof = [(0.0, .0), (.003, .008), (.008, .013), (.014, .0165), (.022, .0155), (.029, .011), (.034, .006), (.037, .0015)]
    fr.sweep_arch(path, prof, H - W * .5)
    fr.sphere((0, H + .022, .015), .012, (1.1, 1.0, .6), 10, 7)
    fr.finish(split=0)
    cy = H - W * .5
    inner = [(x * .82, cy + (y - cy) * .82 + (0.0 if False else 0.0)) for (x, y) in path]
    inner = [(x, max(y, 0.0)) for (x, y) in inner]
    tn = Part(sc, 'Hole_Tunnel', 'dark')
    tn.ring_xy(path, inner, -.06, .0)
    tn.solid_xy(inner, -.062, -.058)
    tn.finish(double=True, split=0)
    mt = Part(sc, 'Hole_Mat', 'coir')
    mt.box((0, .003, .045), (.15, .006, .07), bevel=.002)
    mt.finish(split=40)
    sc.export('MouseHole.fbx')


def build_backing():
    sc = Scene('Door_Backing_Parts')
    b = Part(sc, 'Door_Backing', 'wood_dark')
    b.solid_xy(arch_loop(.25, .31, 0.0, 2, 14), -1.0, 0.0)
    b.bevel_all(.01, 2)
    b.finish(split=40)
    sc.export('MouseDoorBacking.fbx')


if __name__ == '__main__':
    build_door()
    build_backing()
    build_hole()
    build_nest()
    # signal flags now come from build_mouse_kit.py
    print('MOUSEPROPS_OK')
