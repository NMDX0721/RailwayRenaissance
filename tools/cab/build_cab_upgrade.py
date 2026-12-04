"""Driver's cab upgrade parts (docs/for-ai/cab-upgrade-plan.md), modelled part by part in Blender.
Authoring frame = Unity car frame (x across, y up, z along the car, cab front at -z), converted to Blender (x,-z,y) on export
(same convention as tools/passenger/build_toilet_fixtures.py).

CabSeat.fbx      driver/assistant swivel seat, local frame: origin on the floor under the seat centre, driver faces -z.
                 Parts: Seat_Base (5-star foot, column, casters), Seat_Frame, Seat_Cushion, Seat_Back, Seat_Headrest, Seat_Armrests, Seat_Shell.
CabFittings.fbx  absolute cab coordinates: 0-series style desk telephone (Phone_Cradle, Phone_Handset, Phone_Cord) and the sun visor
                 (Sun_Visor_Panel, Sun_Visor_Frame).

Run: blender --background --python tools/cab/build_cab_upgrade.py [-- --render]   (previews land in tools/cab/preview/)
"""
import math
import sys
import bpy
import bmesh
from pathlib import Path
from mathutils import Vector, Matrix

ROOT = Path(__file__).resolve().parents[2]
OUT_DIR = ROOT / 'Assets/Models/Cab/Upgrade'
PREV_DIR = ROOT / 'tools/cab/preview'
OUT_DIR.mkdir(parents=True, exist_ok=True)
RENDER = '--render' in sys.argv
if RENDER:
    PREV_DIR.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)

# name: (rgb, metal, rough, emission)
MATS = {
    'CabSeat_Moquette': ((.075, .095, .155), 0.0, .92, 0),
    'CabSeat_Bolster': ((.055, .068, .112), 0.0, .9, 0),
    'CabSeat_Piping': ((.04, .045, .065), 0.0, .6, 0),
    'CabSeat_Thread': ((.55, .56, .60), 0.0, .7, 0),
    'CabSeat_Shell': ((.05, .055, .055), 0.0, .45, 0),
    'CabSeat_Chrome': ((.74, .76, .76), 1.0, .22, 0),
    'CabSeat_Rubber': ((.02, .02, .02), 0.0, .75, 0),
    'CabPhone_Housing': ((.76, .72, .58), 0.0, .45, 0),
    'CabPhone_Base': ((.06, .06, .065), 0.0, .5, 0),
    'CabPhone_Brass': ((.62, .50, .24), .5, .3, 0),
    'CabPhone_Handset': ((.03, .03, .035), 0.0, .25, 0),
    'CabPhone_Cord': ((.03, .03, .033), 0.0, .5, 0),
    'CabPhone_Key': ((.88, .85, .72), 0.0, .4, 0),
    'CabVisor_Tint': ((.16, .30, .24), 0.0, .15, 0),
    'CabVisor_Frame': ((.10, .13, .12), 0.4, .4, 0),
}
bl_mats = {}
for name, (rgb, metal, rough, em) in MATS.items():
    mt = bpy.data.materials.new(name)
    mt.use_nodes = True
    b = mt.node_tree.nodes.get('Principled BSDF')
    b.inputs['Base Color'].default_value = (*rgb, 1)
    b.inputs['Metallic'].default_value = metal
    b.inputs['Roughness'].default_value = rough
    mt.diffuse_color = (*rgb, 1)
    bl_mats[name] = mt

parts = {}      # name -> (bmesh, [material names], group)


def part(name, group):
    parts[name] = (bmesh.new(), [], group)
    return name


def mi(pn, mat):
    ms = parts[pn][1]
    if mat not in ms:
        ms.append(mat)
    return ms.index(mat)


def xform(verts, m):
    for v in verts:
        v.co = m @ v.co


def rbox(pn, c, s, mat, bevel=.0, seg=3, rot=None, pivot=None):
    """Rounded box centred on c with size s; rot = (axis, radians) about pivot (default c)."""
    bm = parts[pn][0]
    res = bmesh.ops.create_cube(bm, size=1.0)
    vs = res['verts']
    for v in vs:
        v.co = Vector((v.co.x * s[0], v.co.y * s[1], v.co.z * s[2]))
    if bevel > 0:
        edges = list({e for v in vs for e in v.link_edges})
        out = bmesh.ops.bevel(bm, geom=edges, offset=min(bevel, min(s) * .49), segments=seg, affect='EDGES', profile=.6)
        vs = [v for v in out['verts']] + [v for v in vs if v.is_valid]
        vs = list({v for v in vs})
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


def cyl(pn, a, b, r, mat, n=20, r2=None, caps=True):
    """Cylinder / cone between points a and b."""
    bm = parts[pn][0]
    a, b = Vector(a), Vector(b)
    d = b - a
    res = bmesh.ops.create_cone(bm, cap_ends=caps, cap_tris=False, segments=n, radius1=r, radius2=(r if r2 is None else r2), depth=d.length)
    vs = res['verts']
    q = Vector((0, 0, 1)).rotation_difference(d.normalized())
    m = q.to_matrix()
    for v in vs:
        v.co = (a + b) / 2 + m @ v.co
    idx = mi(pn, mat)
    for f in {f for v in vs for f in v.link_faces}:
        f.material_index = idx
    return vs


def tube(pn, pts, r, mat, n=8):
    """Round tube along a polyline (parallel-transport frame)."""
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
            u = (u - t * u.dot(t)).normalized()         # parallel transport: no twisting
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


# =====================================================================================================================
# SEAT  (local frame, floor at y=0, seat centre x=0 z=0, driver faces -z; cushion top ~.57, back to ~1.23)
# Upholstery is built from "slabs": dense rounded boxes with a pillow crown (and optional sideways bend for wings), so that the
# velour panels read padded and contoured; stitched seams are rows of thread dashes laid on the slab surface, piping is a welt tube.
# UVs are box projected in metres (see seat_uvs) so the woven normal map keeps a constant thread size.
# =====================================================================================================================
for n in ('Seat_Base', 'Seat_Frame', 'Seat_Cushion', 'Seat_Back', 'Seat_Headrest', 'Seat_Armrests', 'Seat_Shell'):
    part(n, 'seat')


def _axis(h, r, m, step):
    """Grid coordinates along one box axis (half size h): fine arcs at both ends (corner radius r), coarse in the flat middle."""
    inner = max(h - r, 0.0)
    low = [-h + r - r * math.tan(math.pi / 4 * i / m) for i in range(m + 1)]
    mid = []
    if inner > 1e-6:
        k = max(int(round(2 * inner / step)) - 1, 0)
        mid = [-inner + 2 * inner * j / (k + 1) for j in range(1, k + 1)]
    allc = sorted(low + mid + [-x for x in low])
    out = []
    for c in allc:
        if not out or c - out[-1] > 1e-6:
            out.append(c)
    return out


class Slab:
    """Rounded padded box. Local frame: x width, y height, z thickness with the visible (front) face toward -z."""

    def __init__(self, pn, mat, size, r, M, crown=0.0, bend=0.0, m=3, step=.05):
        self.size, self.crown, self.bend, self.M = size, crown, bend, M
        hx, hy, hz = size[0] / 2, size[1] / 2, size[2] / 2
        r = min(r, hx * .98, hy * .98, hz * .98)
        bm = parts[pn][0]
        ax = [_axis(hx, r, m, step), _axis(hy, r, m, step), _axis(hz, r, m, step)]
        half = (hx, hy, hz)
        faces = []
        for a in range(3):
            b, c = [i for i in range(3) if i != a]
            for s in (-1, 1):
                grid = []
                for ib in ax[b]:
                    row = []
                    for ic in ax[c]:
                        p = [0, 0, 0]
                        p[a], p[b], p[c] = s * half[a], ib, ic
                        row.append(bm.verts.new(p))
                    grid.append(row)
                for i in range(len(grid) - 1):
                    for j in range(len(grid[0]) - 1):
                        try:
                            faces.append(bm.faces.new((grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1])))
                        except ValueError:
                            pass
        vs = list({v for f in faces for v in f.verts})
        bmesh.ops.remove_doubles(bm, verts=vs, dist=1e-6)
        vs = list({v for f in faces if f.is_valid for v in f.verts})
        inner = Vector((hx - r, hy - r, hz - r))
        for v in vs:
            p = v.co
            q = Vector((max(-inner.x, min(inner.x, p.x)), max(-inner.y, min(inner.y, p.y)), max(-inner.z, min(inner.z, p.z))))
            d = p - q
            if d.length > 1e-9:
                p = q + d.normalized() * r
            gx = max(0.0, 1 - (p.x / hx) ** 2)
            gy = max(0.0, 1 - (p.y / hy) ** 2)
            wt = (hz - p.z) / (2 * hz)
            z = p.z - crown * gx * gy * wt - bend * p.x * p.x
            v.co = M @ Vector((p.x, p.y, z))
        idx = mi(pn, mat)
        for f in faces:
            if f.is_valid:
                f.material_index = idx

    def surf(self, x, y, lift=0.0):
        hx, hy, hz = self.size[0] / 2, self.size[1] / 2, self.size[2] / 2
        gx = max(0.0, 1 - (x / hx) ** 2)
        gy = max(0.0, 1 - (y / hy) ** 2)
        z = -hz - self.crown * gx * gy - self.bend * x * x - lift
        return self.M @ Vector((x, y, z))

    def pt(self, x, y, z):
        return self.M @ Vector((x, y, z - self.bend * x * x))


def rrect(hx, hy, rad, step=.004):
    """Closed rounded-rectangle outline as dense (x, y) points."""
    rad = min(rad, hx, hy)
    pts = []
    for (cx, cy, a0) in ((hx - rad, hy - rad, 0), (-hx + rad, hy - rad, 90), (-hx + rad, -hy + rad, 180), (hx - rad, -hy + rad, 270)):
        n = max(int(math.pi / 2 * rad / step), 3)
        for i in range(n + 1):
            a = math.radians(a0 + 90 * i / n)
            pts.append((cx + rad * math.cos(a), cy + rad * math.sin(a)))
    pts.append(pts[0])
    return pts


def resample(pts, step):
    out = [pts[0]]
    acc = 0.0
    for i in range(1, len(pts)):
        a, b = Vector(pts[i - 1]), Vector(pts[i])
        seg = (b - a).length
        while acc + seg >= step:
            t = (step - acc) / seg
            a = a.lerp(b, t)
            out.append(tuple(a))
            seg = (b - a).length
            acc = 0.0
        acc += seg
    return out


def stitch(pn, pts3, pitch=.0085, ln=.0052, r=.0016, mat='CabSeat_Thread'):
    """Row of thread dashes along a dense 3D polyline."""
    pts3 = [Vector(p) for p in pts3]
    dist = [0.0]
    for i in range(1, len(pts3)):
        dist.append(dist[-1] + (pts3[i] - pts3[i - 1]).length)

    def at(d):
        for i in range(1, len(dist)):
            if d <= dist[i]:
                t = (d - dist[i - 1]) / max(dist[i] - dist[i - 1], 1e-9)
                return pts3[i - 1].lerp(pts3[i], t)
        return pts3[-1]
    d = pitch * .5
    while d + ln < dist[-1]:
        cyl(pn, at(d), at(d + ln), r, mat, n=5)
        d += pitch


def stitch_rect(pn, slab, hx, hy, rad=.012, lift=.0006, **kw):
    pts = rrect(hx, hy, rad, .003)
    stitch(pn, [slab.surf(x, y, lift) for x, y in pts], **kw)


def welt(pn, pts3, r, mat='CabSeat_Piping', n=8):
    tube(pn, pts3, r, mat, n=n)


# ---- fixed matrices --------------------------------------------------------------------------------------------------
I4 = Matrix.Identity(4)
TOPX = Matrix(((1, 0, 0, 0), (0, 0, -1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))        # local front (-z) -> world up (+y); local y -> world +z
HINGE = Vector((0, .53, .22))
TILT = math.radians(9)
BT = Matrix.Translation(HINGE) @ Matrix.Rotation(TILT, 4, 'X') @ Matrix.Translation(-HINGE)    # the recline of everything on the backrest


def B(x, y, z):
    return BT @ Vector((x, y, z))


def T(x, y, z):
    return Matrix.Translation((x, y, z))


# ---- pedestal base: slide carriage plate with shoes, flange, gas column, bellows (the fixed floor rails are a separate model) ----------------
rbox('Seat_Base', (0, .0765, 0), (.46, .020, .40), 'CabSeat_Shell', bevel=.008, seg=2)               # carriage plate
for sx in (-1, 1):
    rbox('Seat_Base', (sx * .17, .055, 0), (.056, .034, .30), 'CabSeat_Shell', bevel=.008, seg=2)     # slider shoe over each rail
    rbox('Seat_Base', (sx * .17, .052, 0), (.062, .006, .312), 'CabSeat_Rubber', bevel=.002, seg=1)    # wiper lip
    for ez in (-1, 1):
        rbox('Seat_Base', (sx * .17, .075, ez * .17), (.04, .016, .03), 'CabSeat_Chrome', bevel=.004, seg=2)   # clamp plates
        for bx in (-1, 1):
            cyl('Seat_Base', (sx * .17 + bx * .014, .086, ez * .17), (sx * .17 + bx * .014, .092, ez * .17), .006, 'CabSeat_Chrome', n=6)
cyl('Seat_Base', (0, .0865, 0), (0, .124, 0), .105, 'CabSeat_Shell', n=28, r2=.062)              # flange / pedestal foot cover
cyl('Seat_Base', (0, .124, 0), (0, .40, 0), .026, 'CabSeat_Chrome', n=20)                         # gas column
cyl('Seat_Base', (0, .122, 0), (0, .138, 0), .040, 'CabSeat_Shell', n=24, r2=.034)               # lower bellows seat
for i in range(7):                                                                                 # concertina bellows: alternating cones
    y0 = .14 + i * .026
    cyl('Seat_Base', (0, y0, 0), (0, y0 + .013, 0), .031, 'CabSeat_Rubber', n=24, r2=.046, caps=False)
    cyl('Seat_Base', (0, y0 + .013, 0), (0, y0 + .026, 0), .046, 'CabSeat_Rubber', n=24, r2=.031, caps=False)
cyl('Seat_Base', (0, .322, 0), (0, .338, 0), .036, 'CabSeat_Shell', n=24)                         # upper bellows retainer
cyl('Seat_Base', (0, .338, 0), (0, .412, 0), .036, 'CabSeat_Shell', n=24, r2=.052)                # pedestal cover flaring under the swivel plate
# slide-release lever: pivots on the carriage front, rises beside the cushion front to a rubber grip
tube('Seat_Base', [(.20, .096, -.17), (.235, .10, -.235), (.268, .20, -.262), (.268, .365, -.262)], .0075, 'CabSeat_Chrome', n=10)
cyl('Seat_Base', (.268, .364, -.262), (.268, .43, -.262), .0125, 'CabSeat_Rubber', n=14)
cyl('Seat_Base', (.268, .43, -.262), (.268, .434, -.262), .0085, 'CabSeat_Chrome', n=14)

# ---- swivel plate, under-seat frame with slide rails and levers ------------------------------------------------------------
cyl('Seat_Frame', (0, .408, 0), (0, .428, 0), .095, 'CabSeat_Chrome', n=28)
rbox('Seat_Frame', (0, .442, 0), (.40, .026, .40), 'CabSeat_Shell', bevel=.01, seg=2)
rbox('Seat_Frame', (0, .416, .12), (.12, .04, .16), 'CabSeat_Shell', bevel=.008, seg=2)       # recline mechanism box
# height / recline lever on the right side with a ball knob
tube('Seat_Frame', [(.17, .43, .10), (.23, .43, .115), (.285, .435, .13)], .006, 'CabSeat_Chrome', n=10)
cyl('Seat_Frame', (.285, .435, .13), (.322, .435, .13), .011, 'CabSeat_Rubber', n=14)
cyl('Seat_Frame', (.322, .435, .13), (.325, .435, .13), .0075, 'CabSeat_Chrome', n=14)
# cushion pan
rbox('Seat_Shell', (0, .458, 0), (.43, .016, .44), 'CabSeat_Shell', bevel=.007, seg=2)
rbox('Seat_Shell', (0, .54, .22), (.30, .05, .06), 'CabSeat_Shell', bevel=.012, seg=2)      # hinge casting

# ---- cushion: dark bolster pad, two raised side bolsters, a recessed velour insert, waterfall front roll, piping and stitching ----
base = Slab('Seat_Cushion', 'CabSeat_Bolster', (.45, .46, .085), .030, T(0, .50, 0) @ TOPX, crown=.006)
for sx in (-1, 1):
    Slab('Seat_Cushion', 'CabSeat_Bolster', (.085, .43, .075), .032, T(sx * .1875, .535, .01) @ TOPX, crown=.006, step=.06)
ins = Slab('Seat_Cushion', 'CabSeat_Moquette', (.27, .40, .05), .016, T(0, .53, .01) @ TOPX, crown=.010, step=.05)
roll = Slab('Seat_Cushion', 'CabSeat_Bolster', (.43, .055, .07), .027, T(0, .487, -.205) @ Matrix.Rotation(math.radians(-10), 4, 'X'), step=.07)
stitch_rect('Seat_Cushion', ins, .135 - .015, .20 - .016, .02)
stitch_rect('Seat_Cushion', ins, .135 - .015 - .011, .20 - .016 - .011, .02)
for sx in (-1, 1):
    welt('Seat_Cushion', [(sx * .1425, .5755 - .008 * (1 - (z / .2) ** 2), z) for z in [-.19 + .38 * i / 24 for i in range(25)]], .0042)      # piping along the insert
pp = [Vector((x, .50, y)) for x, y in rrect(.2245, .2295, .05, .004) if y > -.16]               # rim welt of the base pad, open at the front
welt('Seat_Cushion', pp, .0045)

# ---- backrest: stitched velour panels with lumbar bolster, between dark side bolsters, on a plastic shell -------------------------------
for sx in (-1, 1):
    bs = Slab('Seat_Back', 'CabSeat_Bolster', (.085, .475, .08), .032, BT @ T(sx * .1875, .7825, .23), crown=.008, step=.06)
    stitch_rect('Seat_Back', bs, .0425 - .013, .2375 - .016, .014)
    welt('Seat_Back', [B(sx * .1425, .565 + .44 * i / 20, .235) for i in range(21)], .0042)                   # piping strip in the seam
panel_defs = ((.624, .152, .075, .016), (.786, .160, .060, .010), (.946, .148, .060, .010))           # lumbar bolster, middle, upper
for cy, h, t, cr in panel_defs:
    sl = Slab('Seat_Back', 'CabSeat_Moquette', (.27, h, t), .012, BT @ T(0, cy, .27 - t / 2), crown=cr, step=.05)
    stitch_rect('Seat_Back', sl, .135 - .014, h / 2 - .014, .016)
    stitch_rect('Seat_Back', sl, .135 - .025, h / 2 - .025, .014)
# plastic shell behind, hinge casting, recline pivot caps
Slab('Seat_Shell', 'CabSeat_Shell', (.45, .49, .022), .010, BT @ T(0, .795, .285), bend=.5, step=.08)
for sx in (-1, 1):
    cyl('Seat_Shell', B(sx * .222, .53, .22), B(sx * .245, .53, .22), .028, 'CabSeat_Shell', n=22)
    cyl('Seat_Shell', B(sx * .245, .53, .22), B(sx * .252, .53, .22), .017, 'CabSeat_Chrome', n=18)

# ---- headrest: curved padded pillow, piped rim, stitched seam, on two chrome posts in guide sleeves with a height-adjust knob --------------
MH = BT @ T(0, 1.165, .245) @ Matrix.Rotation(math.radians(-6), 4, 'X')
hr = Slab('Seat_Headrest', 'CabSeat_Moquette', (.30, .13, .085), .036, MH, crown=.022, bend=1.3, step=.04)
Slab('Seat_Shell', 'CabSeat_Shell', (.27, .108, .02), .008, MH @ T(0, 0, .0525), bend=1.3, step=.05)
welt('Seat_Headrest', [hr.pt(x, y, .004) for x, y in rrect(.2985, .0635, .036, .004)] if False else [hr.pt(x, y, .004) for x, y in rrect(.149, .064, .034, .004)], .0045)
stitch_rect('Seat_Headrest', hr, .149 - .030, .065 - .030, .018)
stitch('Seat_Headrest', [hr.surf(0, y, .0006) for y in [-.045 + .09 * i / 30 for i in range(31)]], pitch=.011, ln=.0065)      # centre crease stitch
# guide housing on the backrest top, two sleeves with collars and wiper rings, posts, release knob
Slab('Seat_Back', 'CabSeat_Shell', (.25, .024, .07), .010, BT @ T(0, 1.032, .245), step=.07)
for sx in (-1, 1):
    x = sx * .08
    cyl('Seat_Headrest', B(x, .90, .245), B(x, 1.145, .245), .0075, 'CabSeat_Chrome', n=14)                          # post
    cyl('Seat_Back', B(x, 1.034, .245), B(x, 1.058, .245), .0135, 'CabSeat_Shell', n=18)                            # guide sleeve
    cyl('Seat_Back', B(x, 1.056, .245), B(x, 1.064, .245), .0158, 'CabSeat_Chrome', n=18)                            # sleeve collar
    cyl('Seat_Back', B(x, 1.0635, .245), B(x, 1.0655, .245), .0102, 'CabSeat_Rubber', n=18)                          # wiper bushing around the post
cyl('Seat_Back', B(.125, 1.032, .245), B(.148, 1.032, .245), .0125, 'CabSeat_Rubber', n=16)                          # height-adjust knob (pull / turn)
cyl('Seat_Back', B(.148, 1.032, .245), B(.151, 1.032, .245), .0085, 'CabSeat_Chrome', n=16)
cyl('Seat_Back', B(.125, 1.032, .245), B(.128, 1.032, .245), .016, 'CabSeat_Shell', n=16)                            # knob boss on the housing

# ---- armrests: hinge brackets with pivot caps, bent arm, padded and stitched pad ------------------------------------------------------
for sx in (-1, 1):
    x = sx * .275
    rbox('Seat_Armrests', B(sx * .249, .62, .245), (.036, .095, .062), 'CabSeat_Shell', bevel=.009, seg=2, rot=((1, 0, 0), TILT))   # hinge bracket
    cyl('Seat_Armrests', B(sx * .262, .62, .238), B(sx * .279, .62, .238), .026, 'CabSeat_Shell', n=22)                              # pivot housing
    cyl('Seat_Armrests', B(sx * .279, .62, .238), B(sx * .2845, .62, .238), .0165, 'CabSeat_Chrome', n=18)                            # pivot cap
    tube('Seat_Armrests', [B(x, .62, .238), Vector((x, .664, .205)), Vector((x, .70, .155)), Vector((x, .716, .10))], .011, 'CabSeat_Chrome', n=10)
    rbox('Seat_Armrests', (x, .72, .0), (.044, .012, .22), 'CabSeat_Shell', bevel=.004, seg=2)                                          # pad mounting plate
    ap = Slab('Seat_Armrests', 'CabSeat_Piping', (.065, .27, .038), .016, T(x, .7435, .035) @ TOPX, crown=.006, step=.05)
    stitch_rect('Seat_Armrests', ap, .0325 - .009, .135 - .011, .01, pitch=.008, ln=.005)


# ---- FIXED floor rail assembly (separate model CabSeatRails.fbx: stays put while the seat slides; floor at y=0) -------------------------------------
for n in ('Rail_Plate', 'Rail_Hardware'):
    part(n, 'rail')
rbox('Rail_Plate', (0, .006, 0), (.52, .012, .66), 'CabSeat_Shell', bevel=.004, seg=2)               # floor plate
for sx in (-1, 1):
    rbox('Rail_Plate', (sx * .17, .027, 0), (.040, .030, .60), 'CabSeat_Chrome', bevel=.007, seg=2)    # guide rail (top at .042)
    rbox('Rail_Plate', (sx * .17, .0155, 0), (.022, .007, .60), 'CabSeat_Shell', bevel=.002, seg=1)    # rail foot web
    for ez in (-1, 1):
        rbox('Rail_Plate', (sx * .17, .035, ez * .312), (.06, .046, .028), 'CabSeat_Rubber', bevel=.008, seg=3)   # end stop
        rbox('Rail_Plate', (sx * .17, .018, ez * .338), (.07, .012, .02), 'CabSeat_Shell', bevel=.004, seg=2)
    for k in range(7):                                                                                   # plate bolts
        z = -.29 + k * .0967
        for bx in (-1, 1):
            cyl('Rail_Hardware', (sx * .17 + bx * .0285 + sx * bx * .0, .012, z), (sx * .17 + bx * .0285, .0185, z), .0075, 'CabSeat_Chrome', n=6)
    # cover strip: thin rubber lip running along the outside of each rail
    rbox('Rail_Plate', (sx * .2185, .0165, 0), (.017, .009, .58), 'CabSeat_Rubber', bevel=.003, seg=2)
rbox('Rail_Plate', (0, .0135, 0), (.30, .003, .50), 'CabSeat_Rubber', bevel=.001, seg=1)             # floor cover mat between the rails

# =====================================================================================================================
# 0-SERIES STYLE DESK TELEPHONE  (absolute cab coordinates; desk top at y=.839, driver sits toward +z)
# A teal wedge housing on the empty desk area right of the piano switches; the slope faces the driver and carries a brass frame,
# call keys and the handset resting on it with both cups toward the slope; a spiral cord runs to a socket at the housing's side.
# =====================================================================================================================
for n in ('Phone_Cradle', 'Phone_Handset', 'Phone_Cord'):
    part(n, 'fit')
PX, PZ, DY = -.105, .05, .839
HB, HF, HD = .118, .028, .066          # housing height at the back (-z), at the front (+z), half depth
HW = .062                               # half width


def wedge(pn, x0, x1, prof, mat, bevel=.004):
    bm = parts[pn][0]
    a = [bm.verts.new((x0, y, z)) for (z, y) in prof]
    b = [bm.verts.new((x1, y, z)) for (z, y) in prof]
    idx = mi(pn, mat)
    n = len(prof)
    fs = [bm.faces.new(a[::-1]), bm.faces.new(b)]
    for i in range(n):
        fs.append(bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i])))
    for f in fs:
        f.material_index = idx
    bmesh.ops.recalc_face_normals(bm, faces=fs)
    if bevel:
        edges = list({e for f in fs for e in f.edges})
        bmesh.ops.bevel(bm, geom=edges, offset=bevel, segments=2, affect='EDGES', profile=.6)


prof = [(PZ - HD, DY), (PZ + HD, DY), (PZ + HD, DY + HF), (PZ - HD, DY + HB)]
wedge('Phone_Cradle', PX - HW, PX + HW, prof, 'CabPhone_Housing')
# slope frame
S = Vector((PX, (DY + HB + DY + HF) / 2, PZ))                       # slope centre
A = Vector((0, HB - HF, -2 * HD)).normalized()                      # up-slope direction (towards the back, upwards)
N = Vector((0, 2 * HD, HB - HF)).normalized()                       # slope normal (up and towards the driver)
X = Vector((1, 0, 0))
assert abs(A.dot(N)) < 1e-6


def sl(u, v, w=0.0):
    return S + X * u + A * v + N * w


# brass frame plate (thin slab on the slope) + key strip + lamp
rbox('Phone_Cradle', sl(0, .006, .003), (.100, .125, .004), 'CabPhone_Brass', bevel=.0015, seg=2,
     rot=(Vector((1, 0, 0)), math.atan2(N.y, N.z) - 0), pivot=sl(0, .006, .003)) if False else None


def slab(pn, centre, size, mat, bevel=.0015):
    """A box aligned to the slope frame: size = (across, along slope, normal)."""
    bm = parts[pn][0]
    res = bmesh.ops.create_cube(bm, size=1.0)
    vs = res['verts']
    M = Matrix(((X.x, A.x, N.x), (X.y, A.y, N.y), (X.z, A.z, N.z)))
    for v in vs:
        v.co = M @ Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2])) + centre
    if bevel:
        edges = list({e for v in vs for e in v.link_edges})
        bmesh.ops.bevel(bm, geom=edges, offset=min(bevel, min(size) * .45), segments=2, affect='EDGES', profile=.6)
    idx = mi(pn, mat)
    for f in {f for v in vs if v.is_valid for f in v.link_faces}:
        f.material_index = idx


slab('Phone_Cradle', sl(0, 0, .0015), (.108, .118, .003), 'CabPhone_Brass')
slab('Phone_Cradle', sl(0, .0, .0035), (.092, .102, .002), 'CabPhone_Housing')
# --- refined 0-series set: plinth, rotary dial, call keys, nameplate, cradle posts, handset with lipped cups and strain relief ---
rbox('Phone_Cradle', (PX, DY + .004, PZ), (2 * HW + .014, .008, 2 * HD + .014), 'CabPhone_Base', bevel=.003, seg=2)
DU, DV = 0.0, .020                                           # dial centre on the slope
cyl('Phone_Cradle', sl(DU, DV, .0035), sl(DU, DV, .0075), .043, 'CabPhone_Brass', n=48)     # brass dial ring
cyl('Phone_Cradle', sl(DU, DV, .0075), sl(DU, DV, .0125), .037, 'CabPhone_Key', n=48)       # ivory finger wheel
for k in range(10):                                          # ten finger holes on a ring, gap at the finger stop
    ang = math.radians(35 + k * 29)
    hu, hv = DU + .026 * math.cos(ang), DV + .026 * math.sin(ang)
    cyl('Phone_Cradle', sl(hu, hv, .0120), sl(hu, hv, .0132), .0052, 'CabPhone_Handset', n=14)
cyl('Phone_Cradle', sl(DU, DV, .0125), sl(DU, DV, .0185), .0095, 'CabPhone_Brass', n=20)    # centre cap
slab('Phone_Cradle', sl(DU + .034, DV - .012, .0140), (.003, .016, .006), 'CabPhone_Brass', bevel=.0008)   # finger stop
for i in range(3):                                           # call keys under the dial
    slab('Phone_Cradle', sl(-.028 + i * .028, -.046, .006), (.018, .013, .009), 'CabPhone_Key', bevel=.002)
slab('Phone_Cradle', sl(0, .066, .0045), (.052, .011, .002), 'CabPhone_Brass', bevel=.0008)   # nameplate
# hook-switch cradle: two brass posts under the handset cups, each with a plunger pin
for v in (-.088, .088):
    slab('Phone_Cradle', sl(0, v, .016), (.044, .030, .024), 'CabPhone_Brass', bevel=.003)
    cyl('Phone_Cradle', sl(.012, v, .028), sl(.012, v, .036), .0035, 'CabPhone_Handset', n=10)
# cord socket at the housing side
rbox('Phone_Cradle', (PX + HW + .004, DY + .018, PZ - .012), (.010, .020, .022), 'CabPhone_Brass', bevel=.003, seg=2)

# handset: curved grip bar over the posts, cups with a raised lip, perforated earpiece, mouthpiece cap, strain relief at the cord end
bar = [sl(0, -.088, .046), sl(0, -.062, .056), sl(0, -.024, .064), sl(0, .024, .064), sl(0, .062, .056), sl(0, .088, .046)]
tube('Phone_Handset', bar, .0112, 'CabPhone_Handset', n=14)
for v in (-.088, .088):
    cyl('Phone_Handset', sl(0, v, .052), sl(0, v, .030), .030, 'CabPhone_Handset', n=28, r2=.026)          # cup body
    cyl('Phone_Handset', sl(0, v, .030), sl(0, v, .0275), .033, 'CabPhone_Handset', n=28)                    # lip
    cyl('Phone_Handset', sl(0, v, .0275), sl(0, v, .0245), .022, 'CabPhone_Cord', n=22)                     # grille pad
cyl('Phone_Handset', sl(0, .088, .0245), sl(0, .088, .0235), .0245, 'CabPhone_Brass', n=28)                  # mouthpiece cap ring
for k in range(8):                                           # earpiece perforations
    a_ = math.radians(k * 45)
    cyl('Phone_Handset', sl(.012 * math.cos(a_), .088 + .012 * math.sin(a_), .0252), sl(.012 * math.cos(a_), .088 + .012 * math.sin(a_), .0262), .0026, 'CabPhone_Handset', n=8)
cyl('Phone_Handset', sl(.026, -.100, .046), sl(.026, -.104, .034), .0075, 'CabPhone_Handset', n=12, r2=.0105)   # strain relief
# spiral cord from the lower cup, along the deck to the socket
p0 = sl(.026, -.100, .030)
p3 = Vector((PX + HW + .010, DY + .018, PZ - .012))
p1 = p0 + Vector((.0, .0, .03)); p2 = p3 + Vector((.05, .0, .09))
cen = [Vector(((1 - t) ** 3) * p0 + 3 * ((1 - t) ** 2) * t * p1 + 3 * (1 - t) * t * t * p2 + t ** 3 * p3) for t in [i / 500 for i in range(501)]]
cord = []
TURNS = 24
for i, c in enumerate(cen):
    tg = (cen[min(i + 1, 500)] - cen[max(i - 1, 0)]).normalized()
    u = tg.cross(Vector((0, 1, 0)))
    if u.length < .1:
        u = tg.cross(Vector((1, 0, 0)))
    u.normalize()
    w = tg.cross(u).normalized()
    ph = 2 * math.pi * TURNS * i / 500
    cord.append(c + (u * math.cos(ph) + w * math.sin(ph)) * .0085)
tube('Phone_Cord', cord, .0032, 'CabPhone_Cord', n=6)

# =====================================================================================================================
# SUN VISOR (replaces the black placeholder slab): tinted panel hinged on a rod under the header, stowed at a slight angle
# =====================================================================================================================
for n in ('Sun_Visor_Panel', 'Sun_Visor_Frame'):
    part(n, 'fit')
VX, VY, VZ = .62, 1.945, -.40
vt = math.radians(14)
rbox('Sun_Visor_Panel', (VX, VY - .09, VZ - .012), (.60, .17, .008), 'CabVisor_Tint', bevel=.0025, seg=2, rot=((1, 0, 0), -vt), pivot=(VX, VY, VZ))
rbox('Sun_Visor_Frame', (VX, VY - .09, VZ - .012), (.615, .180, .004), 'CabVisor_Frame', bevel=.002, seg=2, rot=((1, 0, 0), -vt), pivot=(VX, VY, VZ))
rbox('Sun_Visor_Frame', (VX, VY - .176, VZ - .0405), (.62, .014, .014), 'CabVisor_Frame', bevel=.005, seg=3, rot=((1, 0, 0), -vt), pivot=(VX, VY, VZ))   # rolled lower edge
cyl('Sun_Visor_Frame', (VX - .32, VY, VZ), (VX + .32, VY, VZ), .0075, 'CabSeat_Chrome', n=12)
for sx in (-1, 1):
    rbox('Sun_Visor_Frame', (VX + sx * .30, VY + .012, VZ), (.04, .022, .03), 'CabVisor_Frame', bevel=.005, seg=2)


# =====================================================================================================================
# export
# =====================================================================================================================
def seat_uvs(bm, tile=.14):
    """Box-projected UVs in metres (one tile = tile metres) so the woven normal map keeps a constant thread size."""
    layer = bm.loops.layers.uv.verify()
    for f in bm.faces:
        n = f.normal
        ax = max(range(3), key=lambda i: abs(n[i]))
        a, b = [i for i in range(3) if i != ax]
        for lp in f.loops:
            lp[layer].uv = (lp.vert.co[a] / tile, lp.vert.co[b] / tile)


def export(group, fname, rootname):
    root = bpy.data.objects.new(rootname, None)
    bpy.context.collection.objects.link(root)
    made = {}
    for name, (bm, ms, g) in parts.items():
        if g != group:
            continue
        bmesh.ops.remove_doubles(bm, verts=list(bm.verts), dist=1e-5)
        bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
        if group in ('seat', 'rail'):
            seat_uvs(bm)
        for v in bm.verts:
            v.co = Vector((-v.co.x, -v.co.z, v.co.y))      # FBX axis conversion mirrors x
        bmesh.ops.reverse_faces(bm, faces=list(bm.faces))   # (the mirror reverses the winding)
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
    bpy.ops.object.select_all(action='DESELECT')
    root.select_set(True)
    for o in made.values():
        o.select_set(True)
    bpy.context.view_layer.objects.active = root
    bpy.ops.export_scene.fbx(filepath=str(OUT_DIR / fname), use_selection=True,
                             axis_forward='-Z', axis_up='Y', apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                             object_types={'EMPTY', 'MESH'}, mesh_smooth_type='FACE', path_mode='COPY',
                             embed_textures=False, use_mesh_modifiers=True)
    print('CAB_EXPORT_OK', fname, {n: len(o.data.polygons) for n, o in made.items()})
    return made


seat_objs = export('seat', 'CabSeat.fbx', 'Cab_Seat')
rail_objs = export('rail', 'CabSeatRails.fbx', 'Cab_Seat_Rails')
fit_objs = export('fit', 'CabFittings.fbx', 'Cab_Fittings')
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT / 'tools/cab/CabUpgrade.blend'))

if RENDER:
    sc = bpy.context.scene
    for eng in ('BLENDER_EEVEE', 'BLENDER_EEVEE_NEXT'):
        try:
            sc.render.engine = eng
            break
        except TypeError:
            continue
    sc.render.resolution_x, sc.render.resolution_y = 900, 900
    sc.world = bpy.data.worlds.new('w')
    sc.world.use_nodes = True
    bg = sc.world.node_tree.nodes['Background']
    bg.inputs['Color'].default_value = (.70, .72, .75, 1)
    bg.inputs['Strength'].default_value = 1.1
    sc.view_settings.view_transform = 'Standard'
    sun = bpy.data.objects.new('sun', bpy.data.lights.new('sun', 'SUN'))
    sun.data.energy = 3.5
    sun.rotation_euler = (math.radians(50), math.radians(15), math.radians(35))
    bpy.context.collection.objects.link(sun)
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam'))
    bpy.context.collection.objects.link(cam)
    sc.camera = cam

    def shoot(group, name, loc_u, tgt_u, lens=50):
        """Camera in Unity coordinates -> Blender (-x,-z,y)."""
        for o in list(seat_objs.values()) + list(fit_objs.values()) + list(rail_objs.values()):
            o.hide_render = True
        for o in (list(seat_objs.values()) + list(rail_objs.values()) if group == 'seat' else fit_objs.values()):
            o.hide_render = False
        c = lambda v: Vector((-v[0], -v[2], v[1]))
        cam.location = c(loc_u)
        cam.rotation_euler = (c(tgt_u) - cam.location).to_track_quat('-Z', 'Y').to_euler()
        cam.data.lens = lens
        sc.render.filepath = str(PREV_DIR / (name + '.png'))
        bpy.ops.render.render(write_still=True)
    shoot('seat', 'seat_front34', (.9, 1.0, -1.0), (0, .6, 0), 45)
    shoot('seat', 'seat_rear34', (-.9, 1.1, 1.2), (0, .6, 0), 45)
    shoot('seat', 'seat_side', (1.4, .7, 0), (0, .6, 0), 50)
    shoot('seat', 'seat_head', (.35, 1.3, -.45), (0, 1.12, .25), 40)
    shoot('seat', 'seat_base_side', (-1.0, .12, 0), (0, .12, 0), 45)
    shoot('fit', 'phone_close', (PX + .22, DY + .20, PZ + .34), (PX, DY + .06, PZ), 55)
    shoot('fit', 'phone_top', (PX + .05, DY + .45, PZ + .12), (PX, DY, PZ + .03), 55)
    shoot('fit', 'visor', (.62, 1.5, .5), (.62, 1.9, -.4), 40)
    print('CAB_RENDERS_OK', sc.render.engine)
