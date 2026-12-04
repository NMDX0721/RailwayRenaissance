"""Rear half of the driver's cab, modelled part by part (reference photos 01/02/04/05/07/08/09 supplied by the user).
Authoring frame = Unity car frame (x across, y up, z along the car, driver faces -z); the rear partition's cab-side face is z=1.87.
Everything is authored in absolute cab coordinates and exported to Assets/Models/Cab/Upgrade/CabRear.fbx as one root with parts named
"<Group>__<Part>" plus "PIVOT__<name>" empties (hinge / lever pivots read by Assets/Editor/CabRear.cs).

Printed faces (label tags, screens, signs) come from the atlas built by tools/cab/build_cab_rear_atlas.py (cab_rear_atlas.json).

Run: blender --background --python tools/cab/build_cab_rear.py
"""
import json
import math
import sys
import bpy
import bmesh
from pathlib import Path
from mathutils import Vector, Matrix

ROOT = Path(__file__).resolve().parents[2]
OUT_DIR = ROOT / 'Assets/Models/Cab/Upgrade'
OUT_DIR.mkdir(parents=True, exist_ok=True)
ATLAS = json.loads((ROOT / 'tools/cab/cab_rear_atlas.json').read_text(encoding='utf-8'))
bpy.ops.wm.read_factory_settings(use_empty=True)

# name: (rgb, metal, rough)   -- Unity side re-creates these (CabRear.cs Materials) and maps them by name
MATS = {
    'CabRear_Cream': ((.84, .78, .60), 0, .55),
    'CabRear_Alu': ((.72, .74, .74), 1, .35),
    'CabRear_Grey': ((.62, .64, .65), 0, .5),
    'CabRear_Black': ((.03, .03, .035), 0, .45),
    'CabRear_Rubber': ((.02, .02, .02), 0, .8),
    'CabRear_Chrome': ((.80, .81, .82), 1, .2),
    'CabRear_Beige': ((.80, .72, .54), 0, .5),
    'CabRear_LampGreen': ((.12, .75, .25), 0, .3),
    'CabRear_LampRed': ((.85, .10, .08), 0, .3),
    'CabRear_LampAmber': ((.95, .62, .10), 0, .3),
    'CabRear_ExtRed': ((.72, .06, .05), 0, .4),
    'CabRear_Wire': ((.10, .10, .11), .6, .5),
    'CabRear_BlindBlue': ((.14, .20, .46), 0, .9),
    'CabRear_DeskGreen': ((.14, .34, .24), 0, .45),
    'CabRear_Clear': ((.80, .90, .92), 0, .1),
    'CabRear_Louver': ((.45, .47, .46), .5, .5),
    'CabRear_Atlas': ((1, 1, 1), 0, .45),
    'CabRear_AtlasGlow': ((1, 1, 1), 0, .3),
    'CabSeat_Moquette': ((.045, .12, .19), 0, .92),
    'CabSeat_Shell': ((.05, .055, .055), 0, .45),
}
bl_mats = {}
for name, (rgb, metal, rough) in MATS.items():
    mt = bpy.data.materials.new(name)
    mt.use_nodes = True
    b = mt.node_tree.nodes.get('Principled BSDF')
    b.inputs['Base Color'].default_value = (*rgb, 1)
    b.inputs['Metallic'].default_value = metal
    b.inputs['Roughness'].default_value = rough
    mt.diffuse_color = (*rgb, 1)
    bl_mats[name] = mt

parts = {}      # name -> (bmesh, [material names])
empties = {}    # name -> Vector (unity coords)


def part(name):
    parts[name] = (bmesh.new(), [])
    return name


def mi(pn, mat):
    ms = parts[pn][1]
    if mat not in ms:
        ms.append(mat)
    return ms.index(mat)


def V(*a):
    return Vector(a)


def _bevel(bm, vs, s, bevel, seg):
    edges = list({e for v in vs for e in v.link_edges})
    out = bmesh.ops.bevel(bm, geom=edges, offset=min(bevel, min(s) * .49), segments=seg, affect='EDGES', profile=.6)
    vs = list({v for v in out['verts']} | {v for v in vs if v.is_valid})
    return vs


def obox(pn, c, size, mat, ex=V(1, 0, 0), ey=V(0, 1, 0), n=V(0, 0, 1), bevel=0, seg=2, atlas=None):
    """Box in an arbitrary orthonormal frame: size=(w along ex, h along ey, t along n), centred on c.
    atlas=name puts that printed face on the +n side (needs bevel=0)."""
    bm = parts[pn][0]
    vs = bmesh.ops.create_cube(bm, size=1.0)['verts']
    s = size
    for v in vs:
        v.co = Vector((v.co.x * s[0], v.co.y * s[1], v.co.z * s[2]))
    if atlas:
        a = ATLAS[atlas]
        uvl = bm.loops.layers.uv.verify()
        for f in {f for v in vs for f in v.link_faces}:
            if all(v.co.z > s[2] / 2 - 1e-6 for v in f.verts):
                for l in f.loops:
                    l[uvl].uv = (a['u0'] + (l.vert.co.x / s[0] + .5) * (a['u1'] - a['u0']), a['v0'] + (l.vert.co.y / s[1] + .5) * (a['v1'] - a['v0']))
    if bevel > 0:
        vs = _bevel(bm, vs, s, bevel, seg)
    c, ex, ey, n = Vector(c), Vector(ex), Vector(ey), Vector(n)
    for v in vs:
        lx, ly, lz = v.co
        v.co = c + ex * lx + ey * ly + n * lz
    idx = mi(pn, mat)
    for f in {f for v in vs if v.is_valid for f in v.link_faces}:
        f.material_index = idx
    if atlas:
        # the printed face uses the atlas material, everything else the plate material
        pass
    return vs


def rbox(pn, c, s, mat, bevel=.0, seg=3, rot=None, pivot=None):
    """Axis-aligned rounded box (optionally rotated about pivot)."""
    bm = parts[pn][0]
    vs = bmesh.ops.create_cube(bm, size=1.0)['verts']
    for v in vs:
        v.co = Vector((v.co.x * s[0], v.co.y * s[1], v.co.z * s[2]))
    if bevel > 0:
        vs = _bevel(bm, vs, s, bevel, seg)
    for v in vs:
        v.co += Vector(c)
    if rot:
        axis, ang = rot
        p = Vector(pivot if pivot is not None else c)
        m = Matrix.Rotation(ang, 3, Vector(axis))
        for v in vs:
            v.co = p + m @ (v.co - p)
    idx = mi(pn, mat)
    for f in {f for v in vs if v.is_valid for f in v.link_faces}:
        f.material_index = idx
    return vs


def printed(pn, atlas, c, ex, ey, n, plate_mat='CabRear_Grey', w=None, h=None, t=.002):
    """Printed face: a 2 mm slab; its +n face carries the atlas region, the rest the plate material."""
    a = ATLAS[atlas]
    w = w or a['w']
    h = h or a['h']
    bm = parts[pn][0]
    vs = bmesh.ops.create_cube(bm, size=1.0)['verts']
    s = (w, h, t)
    for v in vs:
        v.co = Vector((v.co.x * s[0], v.co.y * s[1], v.co.z * s[2]))
    uvl = bm.loops.layers.uv.verify()
    front = mi(pn, 'CabRear_AtlasGlow' if atlas in GLOW else 'CabRear_Atlas')
    back = mi(pn, plate_mat)
    fs = {f for v in vs for f in v.link_faces}
    for f in fs:
        if all(v.co.z > t / 2 - 1e-6 for v in f.verts):
            f.material_index = front
            for l in f.loops:
                l[uvl].uv = (a['u0'] + (l.vert.co.x / w + .5) * (a['u1'] - a['u0']), a['v0'] + (l.vert.co.y / h + .5) * (a['v1'] - a['v0']))
        else:
            f.material_index = back
    c, ex, ey, n = Vector(c), Vector(ex), Vector(ey), Vector(n)
    for v in vs:
        lx, ly, lz = v.co
        v.co = c + ex * lx + ey * ly + n * lz


GLOW = {'atc', 'rearview', 'monA', 'monB', 'digital'}


def cyl(pn, a, b, r, mat, n=20, r2=None, caps=True):
    bm = parts[pn][0]
    a, b = Vector(a), Vector(b)
    d = b - a
    res = bmesh.ops.create_cone(bm, cap_ends=caps, cap_tris=False, segments=n, radius1=r, radius2=(r if r2 is None else r2), depth=d.length)
    vs = res['verts']
    m = Vector((0, 0, 1)).rotation_difference(d.normalized()).to_matrix()
    for v in vs:
        v.co = (a + b) / 2 + m @ v.co
    idx = mi(pn, mat)
    for f in {f for v in vs for f in v.link_faces}:
        f.material_index = idx
    return vs


def sph(pn, c, r, mat, sc=(1, 1, 1), seg=14):
    bm = parts[pn][0]
    vs = bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=max(6, seg // 2), radius=r)['verts']
    for v in vs:
        v.co = Vector((v.co.x * sc[0], v.co.y * sc[1], v.co.z * sc[2])) + Vector(c)
    idx = mi(pn, mat)
    for f in {f for v in vs for f in v.link_faces}:
        f.material_index = idx


def tube(pn, pts, r, mat, n=8, closed=False):
    bm = parts[pn][0]
    pts = [Vector(p) for p in pts]
    rings = []
    u = None
    for i, p in enumerate(pts):
        t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        if u is None:
            ref = Vector((0, 1, 0)) if abs(t.y) < .95 else Vector((1, 0, 0))
            u = t.cross(ref).normalized()
        else:
            u = (u - t * u.dot(t)).normalized()
        w = t.cross(u).normalized()
        rings.append([bm.verts.new(p + (u * math.cos(2 * math.pi * k / n) + w * math.sin(2 * math.pi * k / n)) * r) for k in range(n)])
    idx = mi(pn, mat)
    for i in range(len(rings) - 1):
        for k in range(n):
            f = bm.faces.new((rings[i][k], rings[i][(k + 1) % n], rings[i + 1][(k + 1) % n], rings[i + 1][k]))
            f.material_index = idx
    for ring in (rings[0], rings[-1]):
        try:
            f = bm.faces.new(ring)
            f.material_index = idx
        except ValueError:
            pass


def helix(a, b, radius, turns, per=8):
    a, b = Vector(a), Vector(b)
    d = b - a
    t = d.normalized()
    ref = Vector((1, 0, 0)) if abs(t.x) < .9 else Vector((0, 1, 0))
    u = t.cross(ref).normalized()
    w = t.cross(u).normalized()
    pts = []
    N = int(turns * per)
    for i in range(N + 1):
        s = i / N
        ang = 2 * math.pi * turns * s
        pts.append(a + d * s + (u * math.cos(ang) + w * math.sin(ang)) * radius)
    return pts


def rr_pts(cx, cy, w, h, r, seg=6):
    pts = []
    for (sx, sy, a0) in ((1, 1, 0), (-1, 1, 90), (-1, -1, 180), (1, -1, 270)):
        ccx, ccy = cx + sx * (w / 2 - r), cy + sy * (h / 2 - r)
        for k in range(seg + 1):
            a = math.radians(a0 + 90 * k / seg)
            pts.append((ccx + r * math.cos(a), ccy + r * math.sin(a)))
    return pts


def rr_ring(pn, cx, cy, z_back, z_front, outer, inner, mat):
    """Closed rounded-rectangle frame: outer=(w,h,r), inner=(w,h,r), extruded between z_back and z_front (z = depth axis)."""
    bm = parts[pn][0]
    O = rr_pts(cx, cy, *outer)
    I = rr_pts(cx, cy, *inner)
    ov = [(bm.verts.new((x, y, z_front)), bm.verts.new((x, y, z_back))) for x, y in O]
    iv = [(bm.verts.new((x, y, z_front)), bm.verts.new((x, y, z_back))) for x, y in I]
    idx = mi(pn, mat)
    n = len(O)
    for k in range(n):
        k2 = (k + 1) % n
        for quad in (
            (ov[k][0], ov[k2][0], iv[k2][0], iv[k][0]),      # front
            (ov[k][1], iv[k][1], iv[k2][1], ov[k2][1]),      # back
            (ov[k][0], ov[k][1], ov[k2][1], ov[k2][0]),      # outer wall
            (iv[k][0], iv[k2][0], iv[k2][1], iv[k][1]),      # inner wall
        ):
            bm.faces.new(quad).material_index = idx


def screws(pn, pts, n_dir, mat='CabRear_Chrome', r=.0045, h=.003):
    for p in pts:
        cyl(pn, Vector(p), Vector(p) + Vector(n_dir) * h, r, mat, n=10)
        # slot
        s = Vector(n_dir).normalized()
        rbox(pn, Vector(p) + s * (h + .0003), (.008, .0012, .0012) if abs(s.z) > .5 else (.0012, .0012, .008), 'CabRear_Black')


NEG_Z = V(0, 0, -1)
EX = V(1, 0, 0)       # viewer's right when looking at the rear wall from the cab (facing +z)
EXD = V(-1, 0, 0)     # driver's right (facing -z)
EY = V(0, 1, 0)
WZ = 1.858            # cab-side face of the cream cladding
WALL_TOP = 2.04

# =====================================================================================================================
# 1) CREAM CLADDING + TRIMS on the rear partition (cab side only)
# =====================================================================================================================
part('Wall__Cladding')
part('Wall__Trim')
for s in (1, -1):
    xc = s * .9235
    rbox('Wall__Cladding', (xc, 1.05, WZ + .006), (.953, 1.98, .012), 'CabRear_Cream', bevel=.003, seg=2)
    # aluminium trims: outer edge, inner edge (door jamb side), top, bottom
    for x in (s * 1.388, s * .459):
        rbox('Wall__Trim', (x, 1.05, WZ - .003), (.024, 1.98, .008), 'CabRear_Alu', bevel=.002, seg=2)
    for y in (.075, 2.025):
        rbox('Wall__Trim', (xc, y, WZ - .003), (.953, .024, .008), 'CabRear_Alu', bevel=.002, seg=2)
    # panel rivets along the vertical trims
    for x in (s * 1.388, s * .459):
        for y in [.16 + .23 * i for i in range(8)]:
            cyl('Wall__Trim', V(x, y, WZ - .007), V(x, y, WZ - .0105), .0045, 'CabRear_Chrome', n=10)
    # a mid-height horizontal joint strip separating lower and upper wall panels (as the cream panels of ref 04)
    rbox('Wall__Trim', (xc, .98, WZ - .0015), (.953, .006, .005), 'CabRear_Alu')

# =====================================================================================================================
# 2) REAR SWITCH PANEL (ref 01) + rear-view monitor above it
# =====================================================================================================================
SX, SY = .80, 1.38
PW, PH = .62, .56
ROWS_COLS = [.080 + .115 * i for i in range(5)]
TOG_Y = [.130, .255, .380]
LAMP_Y = .462
part('Switch__Plate')
part('Switch__Toggles')
part('Switch__Lever_Cabin')
part('Switch__Lamps')
BACK_T = .010
rbox('Switch__Plate', (SX, SY, WZ - BACK_T / 2), (PW + .04, PH + .04, BACK_T), 'CabRear_Grey', bevel=.004, seg=2)
ZF = WZ - BACK_T - .001            # printed face centre z
printed('Switch__Plate', 'switch', V(SX, SY, ZF), EX, EY, NEG_Z)
Zs = ZF - .001                     # surface of the printed face


def sw_pt(a, b, lift=0.0):
    return V(SX + (a - PW / 2), SY + (PH / 2 - b), Zs - lift)


screws('Switch__Plate', [V(SX + dx, SY + dy, WZ - BACK_T) for dx in (-.315, .315) for dy in (-.29, 0, .29)], (0, 0, -1))
for r in range(3):
    for c in range(5):
        P = sw_pt(ROWS_COLS[c], TOG_Y[r])
        rbox('Switch__Plate' if False else 'Switch__Toggles', P + V(0, 0, -.004), (.030, .040, .008), 'CabRear_Black', bevel=.0025, seg=2)
        # lever (up = ON)
        base = P + V(0, 0, -.008)
        d = V(0, math.sin(math.radians(25)), -math.cos(math.radians(25)))
        pn = 'Switch__Lever_Cabin' if (r == 0 and c == 0) else 'Switch__Toggles'
        cyl(pn, base, base + d * .022, .0034, 'CabRear_Chrome', n=10, r2=.0026)
        sph(pn, base + d * .0235, .0058, 'CabRear_Chrome', seg=10)
        if r == 0 and c == 0:
            empties['PIVOT__Lever_Cabin'] = base
for i, (name, col) in enumerate([('', 'CabRear_LampGreen'), ('', 'CabRear_LampRed'), ('', 'CabRear_LampGreen'), ('', 'CabRear_LampAmber'), ('', 'CabRear_LampGreen')]):
    P = sw_pt(ROWS_COLS[i], LAMP_Y)
    cyl('Switch__Lamps', P, P + V(0, 0, -.006), .0135, 'CabRear_Alu', n=22)
    cyl('Switch__Lamps', P + V(0, 0, -.006), P + V(0, 0, -.011), .0105, col, n=22, r2=.0085)
# rear-view monitor: wall plate + two arms + tilted housing
part('RearMonitor__Body')
part('RearMonitor__Screen')
MC = V(SX, 1.815, 1.795)
tilt = math.radians(10)
mn = V(0, -math.sin(tilt), -math.cos(tilt))
my = V(0, math.cos(tilt), -math.sin(tilt))
rbox('RearMonitor__Body', (SX, 1.815, WZ - .004), (.13, .06, .008), 'CabRear_Alu', bevel=.002)
for dx in (-.05, .05):
    rbox('RearMonitor__Body', (SX + dx, 1.815, 1.835), (.022, .028, .045), 'CabRear_Black', bevel=.003)
obox('RearMonitor__Body', MC, (.22, .15, .055), 'CabRear_Black', ex=EX, ey=my, n=mn, bevel=.006, seg=3)
printed('RearMonitor__Screen', 'rearview', MC + mn * (.0275 + .0012), EX, my, mn, plate_mat='CabRear_Black')

# =====================================================================================================================
# 3) DOOR DRESSING (wire-mesh window in a rounded riveted frame, blind, number plate) -- parented to the passage door leaf
# =====================================================================================================================
part('Door__Frame')
part('Door__Mesh')
part('Door__Blind')
part('Door__Sign')
DZ = 1.8875               # cab-side face of the leaf
WC = V(0, 1.40)
rr_ring('Door__Frame', 0, 1.40, 1.8695 + .0, 1.8695 + 0, (.1, .1, .01), (.09, .09, .01), 'CabRear_Alu') if False else None
# build the ring in (x, y) with z as depth: reuse rr_ring (x,y,z) directly
rr_ring('Door__Frame', 0, 1.40, DZ, DZ - .018, (.730, .840, .075), (.615, .725, .055), 'CabRear_Alu')
# black rubber gasket line on the inner lip
rr_ring('Door__Frame', 0, 1.40, DZ - .004, DZ - .012, (.622, .732, .057), (.604, .714, .053), 'CabRear_Rubber')
# rivets around the frame
rv = rr_pts(0, 1.40, .672, .782, .066, 5)
for i in range(0, len(rv), 2):
    x, y = rv[i]
    cyl('Door__Frame', V(x, y, DZ - .018), V(x, y, DZ - .0215), .0052, 'CabRear_Chrome', n=10)
# wire mesh
for i in range(-10, 11):
    x = i * .029
    cyl('Door__Mesh', V(x, 1.40 - .353, 1.880), V(x, 1.40 + .353, 1.880), .0016, 'CabRear_Wire', n=6)
for j in range(-12, 13):
    y = 1.40 + j * .029
    cyl('Door__Mesh', V(-.302, y, 1.8765), V(.302, y, 1.8765), .0016, 'CabRear_Wire', n=6)
rbox('Door__Mesh', (0, 1.40, 1.872), (.612, .008, .004), 'CabRear_Wire')                 # middle bar of the two-light window
# roller blind: rolled up under the top of the opening, on two end brackets
cyl('Door__Blind', V(-.27, 1.715, 1.858), V(.27, 1.715, 1.858), .020, 'CabRear_BlindBlue', n=20)
cyl('Door__Blind', V(-.285, 1.715, 1.858), V(-.27, 1.715, 1.858), .008, 'CabRear_Alu', n=10)
cyl('Door__Blind', V(.27, 1.715, 1.858), V(.285, 1.715, 1.858), .008, 'CabRear_Alu', n=10)
for sx in (-1, 1):
    rbox('Door__Blind', (sx * .2945, 1.715, 1.8665), (.008, .040, .026), 'CabRear_Alu', bevel=.002)
tube('Door__Blind', [V(.20, 1.700, 1.870), V(.205, 1.66, 1.872), V(.205, 1.62, 1.872)], .0012, 'CabRear_Black', n=5)
sph('Door__Blind', (.205, 1.612, 1.872), .005, 'CabRear_Black', seg=8)
printed('Door__Sign', 'doortwo', V(0, 1.8475, DZ - .001), EX, EY, NEG_Z, plate_mat='CabRear_Grey', w=.045, h=.045)

# =====================================================================================================================
# 4) EQUIPMENT CABINETS with doors + ventilation louvers (ref 04 / 02), on panel B (x<0)
# =====================================================================================================================


def louvers(pn, x0, x1, ys, zface, tilt_deg=28):
    """Slats between x0..x1 in front of a dark recess; zface = door surface; slats lean downward like a real louver."""
    w = abs(x1 - x0)
    xc = (x0 + x1) / 2
    y0, y1 = ys[0], ys[-1]
    rbox(pn, (xc, (y0 + y1) / 2, zface - .001), (w + .01, y1 - y0 + .018, .003), 'CabRear_Black')
    for y in ys:
        rbox(pn, (xc, y, zface - .008), (w, .004, .016), 'CabRear_Louver', rot=((1, 0, 0), math.radians(tilt_deg)))


part('CabinetUpper__Body')
part('CabinetUpper__Doors')
part('CabinetUpper__Hardware')
part('CabinetUpper__Tag')
CUX, CUY, CUW, CUH, CUD = -.95, 1.42, .66, .72, .19
CUZ0 = WZ - CUD                       # front of the carcase
rbox('CabinetUpper__Body', (CUX, CUY, WZ - CUD / 2), (CUW, CUH, CUD), 'CabRear_Cream', bevel=.007, seg=3)
for k, dx in enumerate((-1, 1)):
    xc = CUX + dx * .1655
    rbox('CabinetUpper__Doors', (xc, CUY, CUZ0 - .006), (.3135, CUH - .018, .012), 'CabRear_Beige', bevel=.004, seg=2)
    rbox('CabinetUpper__Doors', (xc, CUY, CUZ0 - .0125), (.2935, CUH - .038, .002), 'CabRear_Cream')   # pressed panel
    louvers('CabinetUpper__Doors', xc - .11, xc + .11, [CUY + .24 - .018 * i for i in range(7)], CUZ0 - .0105)
    # hinges on the outer edge
    for y in (CUY - .27, CUY, CUY + .27):
        rbox('CabinetUpper__Hardware', (CUX + dx * (CUW / 2 - .002), y, CUZ0 - .0125), (.016, .065, .010), 'CabRear_Alu', bevel=.002)
        cyl('CabinetUpper__Hardware', V(CUX + dx * (CUW / 2 + .0035), y - .033, CUZ0 - .0125), V(CUX + dx * (CUW / 2 + .0035), y + .033, CUZ0 - .0125), .0045, 'CabRear_Chrome', n=10)
    # flat pull handle on the meeting stile
    hx = CUX + dx * .030
    for y in (CUY - .045, CUY + .045):
        rbox('CabinetUpper__Hardware', (hx, y, CUZ0 - .0195), (.012, .012, .010), 'CabRear_Alu', bevel=.002)
    rbox('CabinetUpper__Hardware', (hx, CUY, CUZ0 - .0265), (.014, .115, .010), 'CabRear_Chrome', bevel=.0035, seg=3)
    # door corner screws
    screws('CabinetUpper__Hardware', [V(xc + sx * .135, CUY + sy * .33, CUZ0 - .012) for sx in (-1, 1) for sy in (-1, 1)], (0, 0, -1), r=.004, h=.0025)
cyl('CabinetUpper__Hardware', V(CUX + .030, CUY - .13, CUZ0 - .012), V(CUX + .030, CUY - .13, CUZ0 - .0155), .008, 'CabRear_Alu', n=16)
cyl('CabinetUpper__Hardware', V(CUX + .030, CUY - .13, CUZ0 - .0155), V(CUX + .030, CUY - .13, CUZ0 - .0165), .0045, 'CabRear_Black', n=12)
printed('CabinetUpper__Tag', 'cabtagA', V(CUX - .1655, CUY - .22, CUZ0 - .0125 - .001), EX, EY, NEG_Z, plate_mat='CabRear_Grey', w=.12, h=.0263)
# eight-dot ventilation field on the carcase top edge
for i in range(-6, 7):
    cyl('CabinetUpper__Hardware', V(CUX + i * .042, CUY + CUH / 2, WZ - CUD / 2), V(CUX + i * .042, CUY + CUH / 2 + .0015, WZ - CUD / 2), .006, 'CabRear_Black', n=10)

part('CabinetLow__Body')
part('CabinetLow__Door')
part('CabinetLow__Hardware')
part('CabinetLow__Tag')
CLX, CLW, CLY0, CLY1, CLD = -1.14, .32, .06, .96, .24
CLZ0 = WZ - CLD
CLY = (CLY0 + CLY1) / 2
CLH = CLY1 - CLY0
rbox('CabinetLow__Body', (CLX, CLY, WZ - CLD / 2), (CLW, CLH, CLD), 'CabRear_Cream', bevel=.007, seg=3)
rbox('CabinetLow__Body', (CLX, CLY0 - .004, WZ - CLD / 2), (CLW + .01, .012, CLD + .01), 'CabRear_Grey', bevel=.003)   # plinth
rbox('CabinetLow__Door', (CLX, CLY, CLZ0 - .006), (CLW - .018, CLH - .02, .012), 'CabRear_Beige', bevel=.004, seg=2)
louvers('CabinetLow__Door', CLX - .115, CLX + .115, [CLY0 + .12 + .018 * i for i in range(14)], CLZ0 - .0105)
louvers('CabinetLow__Door', CLX - .115, CLX + .115, [CLY1 - .13 + .018 * i for i in range(4)], CLZ0 - .0105)
for y in (CLY0 + .2, CLY, CLY1 - .2):
    rbox('CabinetLow__Hardware', (CLX + CLW / 2 - .002, y, CLZ0 - .0125), (.016, .065, .010), 'CabRear_Alu', bevel=.002)
    cyl('CabinetLow__Hardware', V(CLX + CLW / 2 + .0035, y - .033, CLZ0 - .0125), V(CLX + CLW / 2 + .0035, y + .033, CLZ0 - .0125), .0045, 'CabRear_Chrome', n=10)
for y in (CLY + .09,):
    for dy in (-.04, .04):
        rbox('CabinetLow__Hardware', (CLX - .115, y + dy, CLZ0 - .0195), (.012, .012, .010), 'CabRear_Alu', bevel=.002)
    rbox('CabinetLow__Hardware', (CLX - .115, y, CLZ0 - .0265), (.014, .115, .010), 'CabRear_Chrome', bevel=.0035, seg=3)
screws('CabinetLow__Hardware', [V(CLX + sx * .14, y, CLZ0 - .012) for sx in (-1, 1) for y in (CLY0 + .035, CLY1 - .035)], (0, 0, -1), r=.004, h=.0025)
printed('CabinetLow__Tag', 'cabtagB', V(CLX, CLY + .26, CLZ0 - .012 - .001), EX, EY, NEG_Z, plate_mat='CabRear_Grey', w=.14, h=.0306)

# =====================================================================================================================
# 5) FOLDING SEAT on the rear wall (ref 02): fixed frame + back pad, pan hinged on a rod
# =====================================================================================================================
FX = -.76
part('FoldSeat__Frame')
part('FoldSeat__Pan')
FZ_PLATE = WZ - .006
rbox('FoldSeat__Frame', (FX, .74, WZ - .006), (.40, .60, .012), 'CabRear_Alu', bevel=.003, seg=2)
rbox('FoldSeat__Frame', (FX, .80, WZ - .012 - .014), (.34, .40, .028), 'CabSeat_Moquette', bevel=.010, seg=4)
screws('FoldSeat__Frame', [V(FX + sx * .17, y, WZ - .012) for sx in (-1, 1) for y in (.50, .98)], (0, 0, -1), r=.0055, h=.003)
HZ, HY = 1.815, .50
for sx in (-1, 1):
    rbox('FoldSeat__Frame', (FX + sx * .19, HY - .02, 1.8305), (.02, .06, .0345), 'CabRear_Alu', bevel=.003)   # hinge cheeks, bolted to the plate
cyl('FoldSeat__Frame', V(FX - .20, HY, HZ), V(FX + .20, HY, HZ), .008, 'CabRear_Chrome', n=14)
# pan (authored UNFOLDED: extends toward the driver, -z). Top face at HY, hinged on the rear top edge.
rbox('FoldSeat__Pan', (FX, HY - .025, HZ - .17), (.34, .05, .34), 'CabSeat_Moquette', bevel=.014, seg=4)
rbox('FoldSeat__Pan', (FX, HY - .056, HZ - .17), (.30, .012, .30), 'CabSeat_Shell', bevel=.004)
for sx in (-1, 1):
    rbox('FoldSeat__Pan', (FX + sx * .168, HY - .026, HZ - .01), (.016, .052, .030), 'CabRear_Alu', bevel=.003)  # hinge knuckles wrapping the rod
empties['PIVOT__FoldSeat'] = V(FX, HY, HZ)

# =====================================================================================================================
# 6) TWO HANGING MONITORS (ref 05) from a ceiling bracket
# =====================================================================================================================
CEIL = 2.085
part('HangMon__Bracket')
part('HangMon__Body')
part('HangMon__Screen')
MX = -.76
rbox('HangMon__Bracket', (MX, CEIL - .006, 1.745), (.34, .012, .12), 'CabRear_Alu', bevel=.002)
screws('HangMon__Bracket', [V(MX + sx * .15, CEIL - .012, 1.745 + sz * .045) for sx in (-1, 1) for sz in (-1, 1)], (0, -1, 0), r=.0045, h=.003)
for sx in (-1, 1):
    rbox('HangMon__Bracket', (MX + sx * .12, (CEIL + 1.985) / 2 - .006, 1.745), (.018, CEIL - 1.985 - .012, .018), 'CabRear_Alu', bevel=.003)
rbox('HangMon__Bracket', (MX, 1.978, 1.745), (.40, .018, .040), 'CabRear_Alu', bevel=.004)
t2 = math.radians(14)
hn = V(0, -math.sin(t2), -math.cos(t2))
hy = V(0, math.cos(t2), -math.sin(t2))
for k, (sx, scr) in enumerate(((-1, 'monA'), (1, 'monB'))):
    c = V(MX + sx * .105, 1.905, 1.745)
    obox('HangMon__Body', c, (.19, .125, .045), 'CabRear_Black', ex=EX, ey=hy, n=hn, bevel=.005, seg=3)
    printed('HangMon__Screen', scr, c + hn * (.0225 + .0012), EX, hy, hn, plate_mat='CabRear_Black', w=.172, h=.1075)
    rbox('HangMon__Bracket', (c.x, 1.972, 1.745), (.050, .026, .026), 'CabRear_Black', bevel=.003)   # ear joining the monitor to the cross bar

# =====================================================================================================================
# 7) WALL HORN over the door, WALL TELEPHONE (ref 05)
# =====================================================================================================================
part('WallHorn__Horn')
HZ0 = 1.87
HYc = 2.012
rbox('WallHorn__Horn', (0, HYc, HZ0 - .004), (.07, .07, .008), 'CabRear_Alu', bevel=.003)
screws('WallHorn__Horn', [V(sx * .027, HYc + sy * .027, HZ0 - .008) for sx in (-1, 1) for sy in (-1, 1)], (0, 0, -1), r=.0035, h=.0025)
cyl('WallHorn__Horn', V(0, HYc, HZ0 - .008), V(0, HYc, HZ0 - .040), .026, 'CabRear_Black', n=24)
cyl('WallHorn__Horn', V(0, HYc, HZ0 - .040), V(0, HYc, HZ0 - .105), .018, 'CabRear_Grey', n=24, r2=.046)
cyl('WallHorn__Horn', V(0, HYc, HZ0 - .105), V(0, HYc, HZ0 - .110), .050, 'CabRear_Alu', n=24, r2=.050)
cyl('WallHorn__Horn', V(0, HYc, HZ0 - .1065), V(0, HYc, HZ0 - .0985), .040, 'CabRear_Black', n=24, r2=.020)

part('WallPhone__Body')
part('WallPhone__Handset')
part('WallPhone__Cord')
TX, TY = 1.275, 1.38
rbox('WallPhone__Body', (TX, TY, WZ - .004), (.150, .210, .008), 'CabRear_Alu', bevel=.003)
rbox('WallPhone__Body', (TX, TY, WZ - .008 - .022), (.125, .185, .044), 'CabRear_Beige', bevel=.006, seg=3)
screws('WallPhone__Body', [V(TX + sx * .06, TY + sy * .09, WZ - .008) for sx in (-1, 1) for sy in (-1, 1)], (0, 0, -1), r=.0038, h=.0025)
for i in range(3):
    for j in range(3):
        rbox('WallPhone__Body', (TX + .026 - j * .026, TY - .012 - i * .022, WZ - .0535), (.016, .014, .004), 'CabRear_Black', bevel=.0015)
cyl('WallPhone__Body', V(TX + .035, TY + .075, WZ - .0525), V(TX + .035, TY + .075, WZ - .0575), .008, 'CabRear_LampRed', n=14)
cyl('WallPhone__Body', V(TX - .035, TY + .075, WZ - .0525), V(TX - .035, TY + .075, WZ - .0575), .008, 'CabRear_LampGreen', n=14)
# handset in a two-pronged cradle on the left (viewer's right) of the box
HXc = TX - .088
for dy in (-.045, .045):
    rbox('WallPhone__Body', (TX - .0625, TY + dy, WZ - .030), (.012, .020, .044), 'CabRear_Alu', bevel=.002)
    rbox('WallPhone__Body', (HXc + .003, TY + dy, WZ - .045), (.030, .020, .012), 'CabRear_Alu', bevel=.002)
rbox('WallPhone__Handset', (HXc, TY, WZ - .063), (.024, .150, .026), 'CabRear_Black', bevel=.008, seg=3)
rbox('WallPhone__Handset', (HXc, TY + .082, WZ - .063), (.044, .042, .032), 'CabRear_Black', bevel=.012, seg=3)
rbox('WallPhone__Handset', (HXc, TY - .082, WZ - .063), (.044, .042, .032), 'CabRear_Black', bevel=.012, seg=3)
tube('WallPhone__Cord', helix(V(HXc, TY - .105, WZ - .063), V(TX - .02, TY - .165, WZ - .02), .0085, 11), .0022, 'CabRear_Black', n=6)
rbox('WallPhone__Body', (TX - .02, TY - .108, WZ - .02), (.018, .014, .012), 'CabRear_Alu', bevel=.002)

# =====================================================================================================================
# 8) COMMUNICATION UNIT with two coiled-cord handsets + small driving panel (ref 08), lower panel A
# =====================================================================================================================
part('CommUnit__Body')
part('CommUnit__Face')
part('CommUnit__Handsets')
part('CommUnit__Cords')
part('CommUnit__Lamps')
CX_, CY_ = .80, .925
rbox('CommUnit__Body', (CX_, CY_, WZ - .004), (.34, .24, .008), 'CabRear_Alu', bevel=.003)
rbox('CommUnit__Body', (CX_, CY_, WZ - .008 - .035), (.30, .20, .070), 'CabRear_Beige', bevel=.007, seg=3)
printed('CommUnit__Face', 'comm', V(CX_, CY_, WZ - .078 - .0012), EX, EY, NEG_Z, plate_mat='CabRear_Beige')
Zc = WZ - .078 - .0022
for i, col in enumerate(('CabRear_LampRed', 'CabRear_LampGreen', 'CabRear_LampAmber')):
    x = CX_ + (.075 + .075 * i - .15)
    cyl('CommUnit__Lamps', V(x, CY_ + .035, Zc), V(x, CY_ + .035, Zc - .004), .010, 'CabRear_Alu', n=18)
    cyl('CommUnit__Lamps', V(x, CY_ + .035, Zc - .004), V(x, CY_ + .035, Zc - .0075), .0075, col, n=18)
screws('CommUnit__Body', [V(CX_ + sx * .155, CY_ + sy * .105, WZ - .008) for sx in (-1, 1) for sy in (-1, 1)], (0, 0, -1), r=.004, h=.0025)
for side in (-1, 1):                      # two handset hooks, one on each flank
    hx = CX_ + side * .198
    rbox('CommUnit__Body', (CX_ + side * .163, CY_, WZ - .045), (.026, .060, .020), 'CabRear_Alu', bevel=.003)     # bracket from the box flank
    for dy in (-.045, .045):
        rbox('CommUnit__Body', (hx, CY_ + dy, WZ - .045), (.034, .016, .014), 'CabRear_Alu', bevel=.002)          # fork
    rbox('CommUnit__Handsets', (hx, CY_, WZ - .068), (.024, .155, .026), 'CabRear_Black', bevel=.008, seg=3)
    rbox('CommUnit__Handsets', (hx, CY_ + .086, WZ - .068), (.044, .044, .032), 'CabRear_Black', bevel=.012, seg=3)
    rbox('CommUnit__Handsets', (hx, CY_ - .086, WZ - .068), (.044, .044, .032), 'CabRear_Black', bevel=.012, seg=3)
    tube('CommUnit__Cords', helix(V(hx, CY_ - .108, WZ - .068), V(CX_ + side * .105, CY_ - .13, WZ - .048), .0085, 12), .0022, 'CabRear_Black', n=6)
    rbox('CommUnit__Body', (CX_ + side * .105, CY_ - .122, WZ - .0495), (.018, .014, .012), 'CabRear_Alu', bevel=.002)
part('DrivePanel__Body')
part('DrivePanel__Face')
part('DrivePanel__Lamps')
DX_, DY_ = .80, .715
rbox('DrivePanel__Body', (DX_, DY_, WZ - .015), (.19, .13, .030), 'CabRear_Black', bevel=.005, seg=2)
printed('DrivePanel__Face', 'drive', V(DX_, DY_, WZ - .030 - .0012), EX, EY, NEG_Z, plate_mat='CabRear_Black')
Zd = WZ - .030 - .0022
for i, col in enumerate(('CabRear_LampGreen', 'CabRear_LampAmber', 'CabRear_LampGreen')):
    x = DX_ + (.03 + .06 * i - .09)
    cyl('DrivePanel__Lamps', V(x, DY_ + .0, Zd), V(x, DY_ + .0, Zd - .004), .0095, 'CabRear_Alu', n=16)
    cyl('DrivePanel__Lamps', V(x, DY_ + .0, Zd - .004), V(x, DY_ + .0, Zd - .0075), .007, col, n=16)
screws('DrivePanel__Body', [V(DX_ + sx * .088, DY_ + sy * .058, WZ - .030) for sx in (-1, 1) for sy in (-1, 1)], (0, 0, -1), r=.0035, h=.0025)

# =====================================================================================================================
# 9) FIRE EXTINGUISHER (rear wall) with sign (ref 02)
# =====================================================================================================================
part('Extinguisher__Body')
part('Extinguisher__Fittings')
part('Extinguisher__Sign')
EXX = 1.24
EZ = WZ - .008 - .068 - .004
rbox('Extinguisher__Fittings', (EXX, .56, WZ - .004), (.12, .30, .008), 'CabRear_Alu', bevel=.003)
screws('Extinguisher__Fittings', [V(EXX + sx * .048, y, WZ - .008) for sx in (-1, 1) for y in (.43, .69)], (0, 0, -1), r=.0042, h=.0025)
R_ = .068
cyl('Extinguisher__Body', V(EXX, .30, EZ), V(EXX, .70, EZ), R_, 'CabRear_ExtRed', n=32)
sph('Extinguisher__Body', (EXX, .70, EZ), R_, 'CabRear_ExtRed', sc=(1, .55, 1), seg=24)
cyl('Extinguisher__Body', V(EXX, .27, EZ), V(EXX, .31, EZ), R_ * .93, 'CabRear_Black', n=28)     # bottom skirt
cyl('Extinguisher__Fittings', V(EXX, .72, EZ), V(EXX, .775, EZ), .026, 'CabRear_Alu', n=20)
rbox('Extinguisher__Fittings', (EXX, .793, EZ), (.06, .022, .032), 'CabRear_Alu', bevel=.005)
rbox('Extinguisher__Fittings', (EXX, .812, EZ - .005), (.08, .010, .020), 'CabRear_Black', bevel=.003)      # squeeze lever
rbox('Extinguisher__Fittings', (EXX, .823, EZ + .020), (.012, .012, .060), 'CabRear_Black', bevel=.003)      # carry handle
cyl('Extinguisher__Fittings', V(EXX + .0, .770, EZ - .026), V(EXX, .770, EZ - .036), .016, 'CabRear_Alu', n=18)
cyl('Extinguisher__Fittings', V(EXX, .770, EZ - .036), V(EXX, .770, EZ - .039), .0135, 'CabRear_Atlas' if False else 'CabRear_Chrome', n=18)
tube('Extinguisher__Fittings', [V(EXX - .022, .790, EZ), V(EXX - .060, .760, EZ - .045), V(EXX - .085, .66, EZ - .060), V(EXX - .075, .58, EZ - .085), V(EXX - .035, .56, EZ - .090)], .0075, 'CabRear_Rubber', n=8)
cyl('Extinguisher__Fittings', V(EXX - .035, .56, EZ - .090), V(EXX + .02, .56, EZ - .090), .0105, 'CabRear_Black', n=12, r2=.014)
for y in (.62, .42):            # retaining straps round the body, closed at the back plate
    ring = [V(EXX + (R_ + .004) * math.cos(a), y, EZ + (R_ + .004) * math.sin(a)) for a in [math.radians(-100 + 7 * i) for i in range(0, 41)]]
    tube('Extinguisher__Fittings', ring, .0032, 'CabRear_Black', n=6)
    rbox('Extinguisher__Fittings', (EXX, y, EZ - R_ - .006), (.022, .016, .010), 'CabRear_Alu', bevel=.002)
SY_ = 1.00
rbox('Extinguisher__Sign', (EXX, SY_, WZ - .002), (.15, .16, .004), 'CabRear_Grey', bevel=.002)
printed('Extinguisher__Sign', 'fire', V(EXX, SY_, WZ - .004 - .001), EX, EY, NEG_Z, plate_mat='CabRear_Grey', w=.14, h=.15)

# =====================================================================================================================
# 10) DESK: 0-series style electronics module (green slope, voltmeter, ATC lever, toggle row with tags, digital strip, clear cover)
# =====================================================================================================================
part('Desk__Module')
part('Desk__Toggles')
part('Desk__Lever')
part('Desk__Cover')
part('Desk__Faces')
DESK = .839
MXc, MZc, MWd, MDp = .15, -.056, .46, .088
sl = math.radians(10)
dn = V(0, math.cos(sl), math.sin(sl))          # slope normal: up and toward the driver (+z)
dy_ = V(0, math.sin(sl), -math.cos(sl))        # slope "up" direction on the face: toward the wall
dex = V(-1, 0, 0)
FC = V(MXc, DESK + .024, MZc)
face_h = MDp / math.cos(sl)
obox('Desk__Module', FC - dn * .02, (MWd, face_h, .04), 'CabRear_DeskGreen', ex=dex, ey=dy_, n=dn, bevel=.004, seg=2)
obox('Desk__Module', FC - dn * .0 + dy_ * (-face_h / 2) , (MWd + .004, .008, .008), 'CabRear_Alu', ex=dex, ey=dy_, n=dn, bevel=.0015)   # front lip


def dk(a, b, lift=0.0):
    """Point on the module face: a from the viewer's left (= +x side), b from the face's top (wall side)."""
    return FC + dex * (a - MWd / 2) + dy_ * (face_h / 2 - b) + dn * lift


screws('Desk__Module', [dk(.012, .012), dk(MWd - .012, .012), dk(.012, face_h - .010), dk(MWd - .012, face_h - .010)], dn, r=.004, h=.0025)
printed('Desk__Faces', 'volt', dk(.045, .046, .0012), dex, dy_, dn, plate_mat='CabRear_Alu', w=.07, h=.07)
cyl('Desk__Faces', dk(.045, .046, 0), dk(.045, .046, .0045), .037, 'CabRear_Alu', n=28, r2=.037)    # bezel ring behind the printed dial (dial sits on top)
printed('Desk__Faces', 'volt', dk(.045, .046, .0052), dex, dy_, dn, plate_mat='CabRear_Alu', w=.066, h=.066)
pass        # glass dome over the voltmeter
printed('Desk__Faces', 'digital', dk(.15, .022, .0015), dex, dy_, dn, plate_mat='CabRear_Black', w=.12, h=.032)
rbox('Desk__Faces', dk(.17, .022, .0006), (.128, .040, .003), 'CabRear_Alu') if False else None
printed('Desk__Faces', 'lever', dk(.15, .068, .0015), dex, dy_, dn, plate_mat='CabRear_Alu', w=.10, h=.04)
# ATC lever: quadrant slot + T-handle
rbox('Desk__Lever', dk(.17, .070, .003) + dn * .0, (.002, .002, .002), 'CabRear_Black') if False else None
obox('Desk__Lever', dk(.15, .056, .004), (.08, .006, .004), 'CabRear_Black', ex=dex, ey=dy_, n=dn)
cyl('Desk__Lever', dk(.165, .056, .004), dk(.165, .056, .020), .005, 'CabRear_Alu', n=12)
cyl('Desk__Lever', dk(.165, .056, .020), dk(.165, .056, .030), .0085, 'CabRear_Black', n=16)
cyl('Desk__Lever', dk(.165, .056, .0), dk(.165, .056, .006), .011, 'CabRear_Alu', n=14)
empties['PIVOT__AtcLever'] = dk(.165, .056, .004)
printed('Desk__Faces', 'eltags', dk(.34, .022, .0015), dex, dy_, dn, plate_mat='CabRear_DeskGreen', w=.264, h=.026)
for i in range(5):
    a = .21 + .026 + .052 * i
    P = dk(a, .062)
    obox('Desk__Toggles', P + dn * .0035, (.018, .022, .007), 'CabRear_Black', ex=dex, ey=dy_, n=dn, bevel=.0015)
    d = (dn * math.cos(math.radians(22)) + dy_ * math.sin(math.radians(22 if i % 3 else -22)))
    cyl('Desk__Toggles', P + dn * .007, P + dn * .007 + d * .018, .0028, 'CabRear_Chrome', n=10, r2=.002)
    sph('Desk__Toggles', P + dn * .007 + d * .0192, .0045, 'CabRear_Chrome', seg=10)
# clear hinged cover over the toggle row: slab on two end posts, hinge blocks along the wall side
cov_c = dk(.34, .058, .036)
obox('Desk__Cover', cov_c, (.272, .052, .002), 'CabRear_Clear', ex=dex, ey=dy_, n=dn)
for sa in (.198, .474):
    obox('Desk__Cover', dk(sa, .058, .018), (.006, .052, .036), 'CabRear_Clear', ex=dex, ey=dy_, n=dn)
    obox('Desk__Cover', dk(sa, .058, .002), (.010, .056, .004), 'CabRear_Alu', ex=dex, ey=dy_, n=dn)
for a in (.24, .44):
    obox('Desk__Cover', dk(a, .028, .034), (.030, .010, .006), 'CabRear_Alu', ex=dex, ey=dy_, n=dn, bevel=.0015)
    obox('Desk__Cover', dk(a, .026, .016), (.014, .008, .032), 'CabRear_Alu', ex=dex, ey=dy_, n=dn)

# ATC display (ref 09) standing on top of the instrument wall, tilted back
part('Atc__Housing')
part('Atc__Screen')
AX, AYtop, AZ = .80, 1.0975, -.17
at = math.radians(24)
an = V(0, math.sin(at), math.cos(at))
ay = V(0, math.cos(at), -math.sin(at))
AC = V(AX, AYtop + .085, AZ)
obox('Atc__Housing', AC, (.275, .155, .050), 'CabRear_Black', ex=EXD, ey=ay, n=an, bevel=.007, seg=3)
printed('Atc__Screen', 'atc', AC + an * (.025 + .0012), EXD, ay, an, plate_mat='CabRear_Black', w=.24, h=.14)
for sx in (-1, 1):                              # feet bolted to the panel top
    rbox('Atc__Housing', (AX + sx * .105, AYtop + .006, AZ - .004), (.040, .012, .06), 'CabRear_Alu', bevel=.003)
    cyl('Atc__Housing', V(AX + sx * .105, AYtop + .012, AZ - .004), V(AX + sx * .105, AYtop + .0165, AZ - .004), .006, 'CabRear_Chrome', n=10)
    rbox('Atc__Housing', (AX + sx * .105, AYtop + .028, AZ - .030), (.036, .045, .018), 'CabRear_Alu', bevel=.003)   # rear upright to the housing
obox('Atc__Housing', AC + an * .008 + ay * -.0775, (.20, .012, .052), 'CabRear_Alu', ex=EXD, ey=ay, n=an, bevel=.002)

# =====================================================================================================================
# export
# =====================================================================================================================
root = bpy.data.objects.new('Cab_Rear', None)
bpy.context.collection.objects.link(root)
made = {}
for name, (bm, ms) in parts.items():
    if len(bm.verts) == 0:
        continue
    bmesh.ops.remove_doubles(bm, verts=list(bm.verts), dist=1e-5)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    for v in bm.verts:
        v.co = Vector((-v.co.x, -v.co.z, v.co.y))
    bmesh.ops.reverse_faces(bm, faces=list(bm.faces))
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    for mn in ms:
        mesh.materials.append(bl_mats[mn])
    for poly in mesh.polygons:
        poly.use_smooth = True
    ob = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(ob)
    ob.parent = root
    mod = ob.modifiers.new('es', 'EDGE_SPLIT')
    mod.split_angle = math.radians(40)
    made[name] = ob
for name, p in empties.items():
    e = bpy.data.objects.new(name, None)
    e.location = Vector((-p.x, -p.z, p.y))
    bpy.context.collection.objects.link(e)
    e.parent = root
bpy.ops.object.select_all(action='DESELECT')
root.select_set(True)
for o in list(made.values()) + [o for o in bpy.data.objects if o.name.startswith('PIVOT__')]:
    o.select_set(True)
bpy.context.view_layer.objects.active = root
bpy.ops.export_scene.fbx(filepath=str(OUT_DIR / 'CabRear.fbx'), use_selection=True,
                         axis_forward='-Z', axis_up='Y', apply_unit_scale=True,
                         apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                         object_types={'EMPTY', 'MESH'}, mesh_smooth_type='FACE', path_mode='COPY',
                         embed_textures=False, use_mesh_modifiers=True)
print('CAB_REAR_EXPORT_OK', {n: len(o.data.polygons) for n, o in made.items()}, list(empties))
