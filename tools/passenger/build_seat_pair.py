"""Saloon seat pair (aisle seat + window seat) for the +X side of the car, built properly instead of from boxes:
sculpted bolstered cushion, channelled back cushion, winged headrest cloth, curved enamel back shell, tubular frame,
HPL armrests on posts, stowed tray with latch/hinges/mesh pocket, aisle grab handle.

Authoring frame ("Unity frame"): x across the car (+x = window side of the +X row), y up, z along the car, seats face -z.
Origin = floor, car centre line, row reference z=0. Converted to Blender (x,-z,y) at the end, so with the ATO FBX export
axes (-Z forward, Y up) the model lands in Unity unchanged. The -X row uses the same mesh with scale.x = -1.
One Blender object per Unity renderer; names carry a __N suffix that the Unity placer strips.
Run: blender --background --python tools/passenger/build_seat_pair.py [-- --render]
"""
import math
import os
import sys
import bpy
import bmesh
from pathlib import Path
from mathutils import Matrix, Vector

ROOT = Path(__file__).resolve().parents[2]
OUT_DIR = ROOT / 'Assets/Models/Cab/Passenger'
OUT_DIR.mkdir(parents=True, exist_ok=True)
RENDER = '--render' in sys.argv
bpy.ops.wm.read_factory_settings(use_empty=True)

MAT_DEF = {
    'Seat_Fabric': ((.10, .30, .28), 0.0, .9),
    'Seat_Headrest': ((.80, .77, .68), 0.0, .9),
    'Seat_Shell': ((.30, .34, .31), 0.0, .5),
    'Seat_Steel': ((.55, .56, .55), .9, .4),
    'Seat_Bracket': ((.035, .036, .04), .3, .4),
    'Seat_Wood': ((.25, .15, .095), 0.0, .4),
    'Tray_Body': ((.46, .46, .43), 0.0, .4),
    'Tray_Label': ((.70, .70, .66), 0.0, .3),
    'Tray_Net': ((.06, .06, .06), 0.0, .3),
    'Tray_Info': ((.95, .95, .92), 0.0, .35),
    'Tray_Brand': ((.75, .15, .15), 0.0, .35),
    'Seat_Sticker': ((.9, .8, .3), 0.0, .35),
    'Head_Print': ((.95, .95, .92), 0.0, .9),
    'Mag_A': ((.2, .3, .5), 0.0, .45),
    'Mag_B': ((.9, .8, .3), 0.0, .45),
}


class Obj:
    def __init__(self, name, mats):
        self.name, self.mats, self.bm = name, mats, bmesh.new()


OBJS = []


def new(name, mats):
    o = Obj(name, mats)
    OBJS.append(o)
    return o


def cheb(n, uniform=False):
    return [(-1 + 2 * i / n) if uniform else -math.cos(math.pi * i / n) for i in range(n + 1)]


def _post(o, nv, nf, mat, tilt):
    bm = o.bm
    bm.verts.ensure_lookup_table()
    bm.faces.ensure_lookup_table()
    mi = o.mats.index(mat)
    for f in bm.faces[nf:]:
        f.material_index = mi
        f.smooth = True
    if tilt:
        ang, piv = tilt
        m = Matrix.Rotation(math.radians(ang), 3, 'X')
        for v in bm.verts[nv:]:
            v.co = piv + m @ (v.co - piv)


def soft_box(o, mat, center, size, r, div=(8, 6, 8), uni=(False, False, False), deform=None, rot=0, tilt=None):
    bm = o.bm
    nv, nf = len(bm.verts), len(bm.faces)
    h = [s / 2 for s in size]
    r = min(r, h[0] * .98, h[1] * .98, h[2] * .98)
    ax = [[hh * c for c in cheb(n, u)] for hh, n, u in zip(h, div, uni)]
    cache = {}

    def V(i, j, k):
        if (i, j, k) not in cache:
            cache[(i, j, k)] = bm.verts.new((ax[0][i], ax[1][j], ax[2][k]))
        return cache[(i, j, k)]

    nx, ny, nz = div
    for i in (0, nx):
        for j in range(ny):
            for k in range(nz):
                q = [V(i, j, k), V(i, j + 1, k), V(i, j + 1, k + 1), V(i, j, k + 1)]
                bm.faces.new(q)
    for j in (0, ny):
        for i in range(nx):
            for k in range(nz):
                q = [V(i, j, k), V(i + 1, j, k), V(i + 1, j, k + 1), V(i, j, k + 1)]
                bm.faces.new(q)
    for k in (0, nz):
        for i in range(nx):
            for j in range(ny):
                q = [V(i, j, k), V(i + 1, j, k), V(i + 1, j + 1, k), V(i, j + 1, k)]
                bm.faces.new(q)
    core = [c - r for c in h]
    rm = Matrix.Rotation(math.radians(rot), 3, 'X') if rot else None
    for v in cache.values():
        p = v.co.copy()
        q = Vector([max(-core[a], min(core[a], p[a])) for a in range(3)])
        d = p - q
        if d.length > 1e-9:
            p = q + d * (r / d.length)
        if deform:
            p = Vector(deform(p))
        if rm:
            p = rm @ p
        v.co = p + Vector(center)
    bm.faces.ensure_lookup_table()
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[nf:])
    _post(o, nv, nf, mat, tilt)


def tube(o, mat, a, b, rad, seg=12, tilt=None):
    a, b = Vector(a), Vector(b)
    d = b - a
    bm = o.bm
    nv, nf = len(bm.verts), len(bm.faces)
    res = bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=seg, radius1=rad, radius2=rad, depth=d.length)
    dn = d.normalized()
    rot = Matrix.Rotation(math.pi, 3, 'X') if dn.z < -.9999 else Vector((0, 0, 1)).rotation_difference(dn).to_matrix()
    for v in res['verts']:
        v.co = rot @ v.co + (a + b) / 2
    _post(o, nv, nf, mat, tilt)


def ball(o, mat, c, rad, tilt=None):
    bm = o.bm
    nv, nf = len(bm.verts), len(bm.faces)
    res = bmesh.ops.create_uvsphere(bm, u_segments=10, v_segments=6, radius=rad)
    for v in res['verts']:
        v.co += Vector(c)
    _post(o, nv, nf, mat, tilt)


def polytube(o, mat, pts, rad, tilt=None):
    for a, b in zip(pts[:-1], pts[1:]):
        tube(o, mat, a, b, rad, 10, tilt)
    for p in pts[1:-1]:
        ball(o, mat, p, rad, tilt)


def gauss(x, c, w):
    return math.exp(-((x - c) / w) ** 2)


# ---------------------------------------------------------------- shaping functions
def cushion_deform(p):
    x, y, z = p
    top = max(0.0, y / .0525)
    dish = .020 * gauss(x, 0, .15) * gauss(z, -.02, .17)
    bolster = .013 * min(1.0, (abs(x) / .225) ** 2)
    channel = .0055 * (gauss(x, .075, .010) + gauss(x, -.075, .010))
    y += top * (-dish + bolster - channel)
    if z < -.15:                              # waterfall front edge
        y -= .014 * ((-z - .15) / .09) ** 2 * (.4 + .6 * top)
    return x, y, z


def backpad_deform(p):
    x, y, z = p
    front = max(0.0, -z / .035)               # weights the passenger-facing side (-z)
    z -= .016 * gauss(y, -.04, .13) * front   # lumbar bulge
    z -= .020 * min(1.0, (abs(x) / .215) ** 3) * front  # side bolsters
    z += .0085 * (gauss(x, .072, .009) + gauss(x, -.072, .009)) * front  # vertical channels
    z += .005 * (gauss(y, .14, .008) + gauss(y, -.17, .008)) * front * (1 - .6 * gauss(x, 0, .01))  # cross seams
    return x, y, z


def shell_deform(p):
    x, y, z = p
    z -= .024 * (x / .235) ** 2               # edges curl toward the passenger
    x *= 1 - .05 * max(0.0, y / .33)          # tapers toward the top
    return x, y, z


def head_deform(p):
    x, y, z = p
    z -= .022 * (x / .20) ** 2               # side wings
    y += -.008 * (x / .20) ** 2 * (y / .075)
    return x, y, z


# ---------------------------------------------------------------- the pair
SEATS = (.60, 1.075)
ROW_Z = 0.0
# Each seat swivels on its own pedestal (Shinkansen style). Fixed per seat: Passenger_Seat_Base (round floor plate, bolts, column, black bracket with hinge/screws, ribbed foot pedal).
# Swivel per seat (the Unity placer parents everything with the same seat index under Seat_Swivel): turntable, pan support bars, release handle, cushion, back, headrest cover, tray, armrests.
AD = -1                                                   # toward the aisle (centre line) for the +X row
tl0 = (8, Vector((SEATS[0], .86, 0)))
for si, sx in enumerate(SEATS):
    base = new('Passenger_Seat_Base__%d' % si, ['Seat_Steel', 'Seat_Bracket'])
    tube(base, 'Seat_Steel', (sx, 0, 0), (sx, .022, 0), .135, 24)
    for k in range(4):
        a_ = k * math.pi / 2 + math.pi / 4
        ball(base, 'Seat_Steel', (sx + math.cos(a_) * .105, .028, math.sin(a_) * .105), .012)
    tube(base, 'Seat_Steel', (sx, .02, 0), (sx, .085, 0), .060, 20)                  # collar
    tube(base, 'Seat_Steel', (sx, .08, 0), (sx, .376, 0), .042, 20)                  # column
    soft_box(base, 'Seat_Bracket', (sx + AD * .075, .115, 0), (.075, .085, .15), .008, (4, 4, 6))
    for dz in (-.05, .05):
        for dy in (.095, .14):
            ball(base, 'Seat_Steel', (sx + AD * .114, dy, dz), .007)
    tube(base, 'Seat_Steel', (sx + AD * .105, .08, -.075), (sx + AD * .105, .08, .075), .009, 10)   # hinge pin
    soft_box(base, 'Seat_Steel', (sx + AD * .175, .088, 0), (.12, .016, .12), .004, (4, 2, 4))      # foot pedal
    for r_ in range(5):
        soft_box(base, 'Seat_Bracket', (sx + AD * (.135 + r_ * .022), .0975, 0), (.008, .005, .105), .002, (2, 2, 3))
    fr = new('Passenger_Seat_Frame__%d' % si, ['Seat_Steel'])
    tube(fr, 'Seat_Steel', (sx, .374, 0), (sx, .396, 0), .115, 24)                  # turntable
    for dx in (-.17, .17):
        soft_box(fr, 'Seat_Steel', (sx + dx, .393, -.01), (.04, .028, .36), .01, (3, 3, 8))   # pan support bars
    tube(fr, 'Seat_Steel', (sx + AD * .2, .383, -.20), (sx + AD * .2, .383, -.02), .009, 10)  # release handle under the pan, aisle side
    for hz in (-.20, -.04):
        tube(fr, 'Seat_Steel', (sx + AD * .2, .383, hz), (sx + AD * .2, .396, hz), .006, 8)
    if si == 0:                                       # aisle grab handle: bolted to the back shell below the headrest, clear of the tray top
        for gx in (.46, .74):
            tube(fr, 'Seat_Steel', (gx, 1.04, .25), (gx, 1.04, .318), .008, 12, tl0)
        tube(fr, 'Seat_Steel', (.46, 1.04, .318), (.74, 1.04, .318), .010, 12, tl0)

for si, sx in enumerate(SEATS):
    tl = (8, Vector((sx, .86, 0)))
    cu = new('Passenger_Seat_Cushion__%d' % si, ['Seat_Fabric'])
    soft_box(cu, 'Seat_Fabric', (sx, .475, -.015), (.46, .105, .47), .034, (24, 5, 20), (True, False, True), cushion_deform, rot=-3)
    bp = new('Passenger_Back_Cushion__%d' % si, ['Seat_Fabric'])
    soft_box(bp, 'Seat_Fabric', (sx, .865, .183), (.43, .58, .07), .026, (22, 20, 4), (True, True, False), backpad_deform, tilt=tl)
    hr = new('Passenger_Headrest__%d' % si, ['Seat_Headrest'])
    soft_box(hr, 'Seat_Headrest', (sx, 1.168, .243), (.40, .15, .072), .026, (18, 8, 6), (True, False, False), head_deform, tilt=tl)
    # printed disposable headrest cloth: copies of the headrest's own front/top/upper-back faces pushed out along the normals,
    # so it follows the soft form exactly and wraps over the top (white cloth, printed panel on the front)
    hp = new('Passenger_Headrest_Print__%d' % si, ['Head_Print', 'Seat_Headrest'])
    hb = hr.bm
    hb.normal_update()
    hb.faces.ensure_lookup_table()
    cy = 1.168 + (.86 - 1.168) * (1 - math.cos(math.radians(8))) * 0     # centre height reference
    vmap = {}
    for f in hb.faces:                                  # closed slip cover: every face above the hem line, so no ledges or gaps
        n, c = f.normal, f.calc_center_median()
        if c.y < 1.168 - .05:
            continue
        for v in f.verts:
            if v.index not in vmap:
                vmap[v.index] = hp.bm.verts.new(v.co + v.normal * .0045)
        nf_ = hp.bm.faces.new([vmap[v.index] for v in f.verts])
        panel = n.z < -.40 and abs(c.x - sx) < .165 and c.y < 1.168 + .068
        nf_.material_index = 0 if panel else 1
        nf_.smooth = True
    sh = new('Passenger_Seat_Shell__%d' % si, ['Seat_Shell', 'Seat_Steel'])
    soft_box(sh, 'Seat_Shell', (sx, .415, -.005), (.47, .05, .50), .022, (6, 3, 8), rot=-3)
    soft_box(sh, 'Seat_Shell', (sx, .86, .236), (.47, .66, .058), .026, (10, 12, 4), deform=shell_deform, tilt=tl)
    soft_box(sh, 'Seat_Shell', (sx, .843, .2715), (.37, .29, .012), .005, (4, 4, 2), tilt=tl)    # tray backing plate
    tube(sh, 'Seat_Steel', (sx, .395, .16), (sx, .60, .225), .014, 10)                            # lower back stay
    # stowed tray
    tr = new('Passenger_Closed_Tray__%d' % si, ['Tray_Body', 'Tray_Label', 'Seat_Steel', 'Tray_Net', 'Tray_Info', 'Tray_Brand', 'Seat_Sticker', 'Mag_A', 'Mag_B'])
    soft_box(tr, 'Tray_Body', (sx, .84, .290), (.34, .26, .018), .0075, (5, 6, 2), tilt=tl)
    soft_box(tr, 'Tray_Body', (sx, .952, .2995), (.30, .012, .004), .0018, (3, 2, 2), tilt=tl)
    soft_box(tr, 'Tray_Label', (sx, .805, .2998), (.22, .129, .0016), .0007, (3, 3, 2), tilt=tl)
    soft_box(tr, 'Tray_Info', (sx, .915, .2998), (.28, .062, .0016), .0007, (3, 2, 2), tilt=tl)
    soft_box(tr, 'Tray_Brand', (sx, .725, .2998), (.18, .026, .0016), .0006, (3, 2, 2), tilt=tl)
    # magazine + folded brochure standing in the net pocket (behind the net bars, tops lean out above the pocket rim)
    soft_box(tr, 'Mag_A', (sx - .06, .658, .2845), (.10, .12, .004), .0012, (3, 3, 2), tilt=(8 + 5, Vector((sx, .86, 0))))
    soft_box(tr, 'Mag_B', (sx + .065, .654, .2875), (.07, .11, .004), .0012, (3, 3, 2), tilt=(8 - 4, Vector((sx, .86, 0))))
    if si == 1:                                       # upper-back sticker; the grab handle occupies the other seat
        soft_box(tr, 'Seat_Sticker', (sx, 1.03, .2698), (.21, .088, .004), .0012, (3, 2, 2), tilt=tl)
    soft_box(tr, 'Seat_Steel', (sx, .958, .304), (.05, .016, .010), .004, (3, 3, 2), tilt=tl)
    for dx in (-.12, .12):
        tube(tr, 'Seat_Steel', (sx + dx - .025, .712, .297), (sx + dx + .025, .712, .297), .0075, 10, tl)
        soft_box(tr, 'Seat_Steel', (sx + dx, .722, .291), (.05, .022, .010), .003, (3, 3, 2), tilt=tl)
    pz, pw, ph = .645, .30, .105
    for z in (pz + ph / 2, pz - ph / 2):
        soft_box(tr, 'Seat_Steel', (sx, z, .295), (pw, .008, .012), .003, (5, 2, 2), tilt=tl)
    for x in (-pw / 2, pw / 2):
        soft_box(tr, 'Seat_Steel', (sx + x, pz, .295), (.008, ph + .008, .012), .003, (2, 5, 2), tilt=tl)
    for i in range(1, 8):
        soft_box(tr, 'Tray_Net', (sx - pw / 2 + i * pw / 8, pz, .298), (.0024, ph, .004), .0008, (1, 2, 1), tilt=tl)
    for j in range(1, 4):
        soft_box(tr, 'Tray_Net', (sx, pz - ph / 2 + j * ph / 4, .298), (pw, .0024, .004), .0008, (2, 1, 1), tilt=tl)

for ai, ax_ in enumerate((.35, .85, 1.315)):
    ar = new('Passenger_Armrest__%d' % ai, ['Seat_Wood', 'Seat_Steel'])
    soft_box(ar, 'Seat_Wood', (ax_, .70, .015), (.044, .042, .36), .019, (4, 4, 14))
    soft_box(ar, 'Seat_Steel', (ax_, .672, .06), (.034, .016, .10), .006, (3, 2, 4))
    tube(ar, 'Seat_Steel', (ax_, .395, .06), (ax_, .672, .06), .012, 10)
    soft_box(ar, 'Seat_Steel', (ax_, .7225, -.115), (.022, .006, .04), .0025, (2, 1, 3))      # recline release button on the arm tip

# ---------------------------------------------------------------- convert + build Blender objects
root = bpy.data.objects.new('Seat_Pair', None)
bpy.context.collection.objects.link(root)
bl_mats = {}
for name, (rgb, metal, rough) in MAT_DEF.items():
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes.get('Principled BSDF')
    b.inputs['Base Color'].default_value = (*rgb, 1)
    b.inputs['Metallic'].default_value = metal
    b.inputs['Roughness'].default_value = rough
    m.diffuse_color = (*rgb, 1)
    m.metallic = metal
    m.roughness = rough
    bl_mats[name] = m

tri_total = 0
for o in OBJS:
    bm = o.bm
    uv = bm.loops.layers.uv.new('UVMap')
    for f in bm.faces:
        n = f.normal
        ax = max(range(3), key=lambda a: abs(n[a]))
        for lp in f.loops:
            p = lp.vert.co
            u_, v_ = (p.z, p.y) if ax == 0 else ((p.x, p.z) if ax == 1 else (p.x, p.y))
            lp[uv].uv = (u_ * 4, v_ * 4)   # 4 repeats per metre, same density as the old rounded boxes
    for pm in ('Tray_Label', 'Tray_Info', 'Tray_Brand', 'Seat_Sticker', 'Mag_A', 'Mag_B', 'Head_Print'):   # printed plates: 0..1 UVs across each plate's bounding box
        if pm not in o.mats:
            continue
        li = o.mats.index(pm)
        lf = [f for f in bm.faces if f.material_index == li]
        if not lf:
            continue
        xs = [v.co.x for f in lf for v in f.verts]
        ys = [v.co.y for f in lf for v in f.verts]
        x0, x1, y0, y1 = min(xs), max(xs), min(ys), max(ys)
        for f in lf:
            for lp in f.loops:
                u_ = (lp.vert.co.x - x0) / (x1 - x0)
                lp[uv].uv = (1 - u_ if pm == 'Head_Print' else u_, (lp.vert.co.y - y0) / (y1 - y0))
    for v in bm.verts:
        v.co = Vector((v.co.x, -v.co.z, v.co.y))
    mesh = bpy.data.meshes.new(o.name)
    bm.to_mesh(mesh)
    bm.free()
    for mn in o.mats:
        mesh.materials.append(bl_mats[mn])
    for poly in mesh.polygons:
        poly.use_smooth = True
    ob = bpy.data.objects.new(o.name, mesh)
    bpy.context.collection.objects.link(ob)
    ob.parent = root
    mod = ob.modifiers.new('es', 'EDGE_SPLIT')
    mod.split_angle = math.radians(38)
    tri_total += sum(len(p.vertices) - 2 for p in mesh.polygons)

bpy.ops.object.select_all(action='DESELECT')
for ob in bpy.data.objects:
    ob.select_set(True)
bpy.context.view_layer.objects.active = root
bpy.ops.export_scene.fbx(filepath=str(OUT_DIR / 'SeatPair.fbx'), use_selection=True,
                         axis_forward='-Z', axis_up='Y', apply_unit_scale=True,
                         apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                         object_types={'EMPTY', 'MESH'}, mesh_smooth_type='FACE', path_mode='COPY',
                         embed_textures=False, use_mesh_modifiers=True)
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT / 'tools/passenger/SeatPair.blend'))
print('SEAT_PAIR_OK tris=%d objects=%d' % (tri_total, len(OBJS)))

if RENDER:
    sc = bpy.context.scene
    sc.render.engine = 'BLENDER_WORKBENCH'
    sc.display.shading.light = 'STUDIO'
    sc.display.shading.color_type = 'MATERIAL'
    sc.render.resolution_x, sc.render.resolution_y = 1200, 900
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam'))
    bpy.context.collection.objects.link(cam)
    sc.camera = cam
    sc.world = bpy.data.worlds.new('w')
    sc.world.color = (.35, .36, .4)
    views = {
        'front34': ((-.2, 2.0, 1.4), (.85, 0.0, .6)),     # blender coords: aisle side, looking at passengers' front
        'rear34': ((2.0, -1.8, 1.6), (.85, -.2, .7)),
        'side': ((3.2, 0.0, 1.0), (.85, 0.0, .65)),
    }
    for name, (loc, tgt) in views.items():
        cam.location = loc
        d = Vector(tgt) - Vector(loc)
        cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
        cam.data.lens = 45
        sc.render.filepath = str(ROOT / ('tools/passenger/preview_seat_' + name + '.png'))
        bpy.ops.render.render(write_still=True)
