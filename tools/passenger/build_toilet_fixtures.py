"""Toilet-cell fixtures for the rear toilet module, modelled part by part and rendered one by one for inspection.
Authoring frame = Unity car frame (x across, y up, z along the car), absolute car coordinates; converted to Blender (x,-z,y) on export
(same convention as build_saloon_vault.py) so the FBX drops into Unity at the origin.
Cell: x .43 .. 1.35, z 17.565 (front wall, basin side) .. 19.135 (rear wall, toilet side). Toilet at x .94, basin at x 1.05.
Objects: Toilet_Bowl, Toilet_Seat, Toilet_Lid, Toilet_Cistern, Basin, Basin_Tap, Basin_Trap, Mirror, Soap_Dispenser, Paper_Holder, Grab_Rail,
Vent_Grille, Ceiling_Light.
Run: blender --background --python tools/passenger/build_toilet_fixtures.py [-- --render]   (renders land in tools/passenger/preview/toilet/)
"""
import math
import sys
import bpy
import bmesh
from pathlib import Path
from mathutils import Vector, Matrix

ROOT = Path(__file__).resolve().parents[2]
OUT_DIR = ROOT / 'Assets/Models/Cab/Passenger'
PREV_DIR = ROOT / 'tools/passenger/preview/toilet'
RENDER = '--render' in sys.argv
bpy.ops.wm.read_factory_settings(use_empty=True)

CZ0, CZ1 = 17.565, 19.135
BX, SX = .89, .89
WALL_X = 1.35

# name: (rgb, metal, rough, emission)
MATS = {
    'Toilet_Porcelain': ((.90, .90, .87), 0.0, .12, 0),
    'Toilet_Seat_Plastic': ((.86, .86, .83), 0.0, .28, 0),
    'Toilet_Steel': ((.62, .64, .64), 1.0, .28, 0),
    'Toilet_Chrome': ((.80, .82, .82), 1.0, .12, 0),
    'Toilet_Water': ((.12, .22, .26), 0.0, .02, 0),
    'Toilet_Mirror': ((.55, .62, .66), 1.0, .04, 0),
    'Toilet_Dark': ((.05, .05, .05), 0.0, .5, 0),
    'Toilet_Plate': ((.93, .92, .88), 0.0, .35, 0),
    'Toilet_Paper': ((.93, .92, .88), 0.0, .9, 0),
    'Toilet_Cardboard': ((.55, .42, .28), 0.0, .85, 0),
    'Toilet_Diffuser': ((1.0, .93, .80), 0.0, .3, 1),
    'Toilet_Rubber': ((.06, .06, .06), 0.0, .8, 0),
}
bl_mats = {}
for name, (rgb, metal, rough, em) in MATS.items():
    mt = bpy.data.materials.new(name)
    mt.use_nodes = True
    b = mt.node_tree.nodes.get('Principled BSDF')
    b.inputs['Base Color'].default_value = (*rgb, 1)
    b.inputs['Metallic'].default_value = metal
    b.inputs['Roughness'].default_value = rough
    if em:
        b.inputs['Emission Color'].default_value = (*rgb, 1)
        b.inputs['Emission Strength'].default_value = 1.0
    mt.diffuse_color = (*rgb, 1)
    bl_mats[name] = mt

parts = {}      # name -> (bmesh, [material names])


def part(name):
    bm = bmesh.new()
    parts[name] = (bm, [])
    return name


def mi(pname, mat):
    ms = parts[pname][1]
    if mat not in ms:
        ms.append(mat)
    return ms.index(mat)


def newverts(bm, fn):
    before = set(bm.verts)
    fn()
    return [v for v in bm.verts if v not in before]


def rotate(verts, pivot, axis, ang):
    m = Matrix.Rotation(ang, 3, axis)
    for v in verts:
        v.co = pivot + m @ (v.co - pivot)


def face(bm, vs, mat_i, want=None):
    out = []
    for v in vs:
        if not out or out[-1] is not v:
            out.append(v)
    if len(out) > 1 and out[0] is out[-1]:
        out.pop()
    if len(out) < 3 or len(set(out)) < 3:
        return None
    try:
        f = bm.faces.new(out)
    except ValueError:
        return None
    f.material_index = mat_i
    f.smooth = True
    if want is not None:
        f.normal_update()
        if f.normal.dot(want) < 0:
            f.normal_flip()
    return f


def centroid(ring):
    c = Vector()
    for v in ring:
        c += v.co
    return c / len(ring)


def loft(pn, rings, mat, inward=False, closed=True):
    """Quad strips between consecutive vertex rings, oriented away from (or toward) the rings' own centroids."""
    bm = parts[pn][0]
    m = mi(pn, mat)
    cens = [centroid(r) for r in rings]
    for i in range(len(rings) - 1):
        a, b = rings[i], rings[i + 1]
        n = len(a)
        mid = (cens[i] + cens[i + 1]) / 2
        for j in range(n if closed else n - 1):
            k = (j + 1) % n
            vs = [a[j], a[k], b[k], b[j]]
            fc = sum((v.co for v in vs), Vector()) / 4
            w = fc - mid
            if inward:
                w = -w
            face(bm, vs, m, w)


def cap(pn, ring, mat, want):
    face(parts[pn][0], list(ring), mi(pn, mat), Vector(want))


def annulus(pn, outer, inner, mat, up=True):
    bm = parts[pn][0]
    m = mi(pn, mat)
    n = len(outer)
    for j in range(n):
        k = (j + 1) % n
        face(bm, [outer[j], outer[k], inner[k], inner[j]], m, Vector((0, 1 if up else -1, 0)))


def sup(bm, cx, cz, rx, rz, y, p=2.4, n=40):
    pts = []
    for i in range(n):
        t = 2 * math.pi * i / n
        c, s = math.cos(t), math.sin(t)
        pts.append(bm.verts.new((cx + rx * math.copysign(abs(c) ** (2 / p), c), y, cz + rz * math.copysign(abs(s) ** (2 / p), s))))
    return pts


def sweep(pn, path_params, profile, mat, y0=0.0):
    """Closed profile (outward offset d, height dy) swept round a superellipse path -> ring-shaped solid (seat, rims, frames)."""
    bm = parts[pn][0]
    cx, cz, rx, rz, p, n = path_params
    rings = []
    for i in range(n):
        t = 2 * math.pi * i / n
        c, s = math.cos(t), math.sin(t)
        x = cx + rx * math.copysign(abs(c) ** (2 / p), c)
        z = cz + rz * math.copysign(abs(s) ** (2 / p), s)
        nx, nz = (x - cx) / rx ** 2, (z - cz) / rz ** 2
        ln = math.hypot(nx, nz)
        nx, nz = nx / ln, nz / ln
        rings.append([bm.verts.new((x + nx * d, y0 + dy, z + nz * d)) for d, dy in profile])
    # rings are across the profile; connect around the path (closed)
    loft_ring_closed(pn, rings, mat)


def loft_ring_closed(pn, rings, mat):
    bm = parts[pn][0]
    m = mi(pn, mat)
    n = len(rings)
    for i in range(n):
        a, b = rings[i], rings[(i + 1) % n]
        mid = (centroid(a) + centroid(b)) / 2
        for j in range(len(a)):
            k = (j + 1) % len(a)
            vs = [a[j], a[k], b[k], b[j]]
            fc = sum((v.co for v in vs), Vector()) / 4
            face(bm, vs, m, fc - mid)


def rbox(pn, c, s, mat, bevel=0.0, rot=None):
    bm = parts[pn][0]
    m = mi(pn, mat)
    nf = len(bm.faces)
    res = bmesh.ops.create_cube(bm, size=1.0)
    verts = res['verts']
    for v in verts:
        v.co = Vector((c[0] + v.co.x * s[0], c[1] + v.co.y * s[1], c[2] + v.co.z * s[2]))
    if bevel > 0:
        geom = list({e for v in verts for e in v.link_edges})
        bmesh.ops.bevel(bm, geom=geom, offset=bevel, segments=3, affect='EDGES')
    bm.faces.ensure_lookup_table()
    for f in bm.faces[nf:]:
        f.material_index = m
        f.smooth = True
    if rot is not None:
        axis, ang = rot
        rotate([v for v in bm.verts if v.is_valid and any(f.index >= nf for f in v.link_faces)], Vector(c), axis, ang)


def lathe(pn, center, profile, mat, n=32, axis='Y', ang=0.0, pivot=None):
    """Surface of revolution about the vertical axis through `center`; profile = [(r, y)] going out along the bottom, up the side, in along the top."""
    bm = parts[pn][0]
    m = mi(pn, mat)
    cx, cy, cz = center
    rings = []
    for r, y in profile:
        if r < 1e-6:
            rings.append([bm.verts.new((cx, cy + y, cz))] * n)
        else:
            rings.append([bm.verts.new((cx + r * math.cos(2 * math.pi * j / n), cy + y, cz + r * math.sin(2 * math.pi * j / n))) for j in range(n)])
    for i in range(len(profile) - 1):
        (ra, ya), (rb, yb) = profile[i], profile[i + 1]
        dr, dy = rb - ra, yb - ya
        nr, ny = dy, -dr
        for j in range(n):
            k = (j + 1) % n
            vs = [rings[i][j], rings[i][k], rings[i + 1][k], rings[i + 1][j]]
            ang_m = 2 * math.pi * (j + .5) / n
            want = Vector((nr * math.cos(ang_m), ny, nr * math.sin(ang_m)))
            face(bm, vs, m, want)
    if axis != 'Y' or ang:
        vs = list({v for r in rings for v in r})
        rotate(vs, Vector(pivot if pivot is not None else center), axis, ang)
    return list({v for r in rings for v in r})


def fillet(pts, rad, steps=7):
    pts = [Vector(p) for p in pts]
    out = [pts[0]]
    for i in range(1, len(pts) - 1):
        a, b, c = pts[i - 1], pts[i], pts[i + 1]
        la, lc = (a - b).length, (c - b).length
        r = min(rad, la * .5, lc * .5)
        p0, p2 = b + (a - b).normalized() * r, b + (c - b).normalized() * r
        for s in range(steps + 1):
            t = s / steps
            out.append((1 - t) * (1 - t) * p0 + 2 * (1 - t) * t * b + t * t * p2)
    out.append(pts[-1])
    return out


def tube(pn, pts, r, mat, n=14, caps=True, ref=Vector((0, 1, 0))):
    bm = parts[pn][0]
    pts = [Vector(p) for p in pts]
    rings = []
    for i, p in enumerate(pts):
        t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        rf = ref if abs(t.dot(ref)) < .9 else Vector((1, 0, 0))
        u = t.cross(rf).normalized()
        w = t.cross(u).normalized()
        rr = r[i] if isinstance(r, (list, tuple)) else r
        rings.append([bm.verts.new(p + (math.cos(2 * math.pi * j / n) * u + math.sin(2 * math.pi * j / n) * w) * rr) for j in range(n)])
    loft(pn, rings, mat)
    if caps:
        cap(pn, rings[0], mat, pts[0] - pts[1])
        cap(pn, rings[-1], mat, pts[-1] - pts[-2])
    return rings


# =====================================================================================================================
# 1. Toilet bowl, seat, lid, cistern
# =====================================================================================================================
ZC = 18.695          # bowl centre; bowl rear ~18.985, cistern front 18.975
pn = part('Toilet_Bowl')
bm = parts[pn][0]
def spline_rings(defs, sub):
    """Catmull-Rom through (y, rx, rz, zc) control rings: `sub` smooth samples per segment, passing exactly through every control ring."""
    out = []
    n = len(defs)
    for i in range(n - 1):
        p0, p1, p2, p3 = defs[max(i - 1, 0)], defs[i], defs[i + 1], defs[min(i + 2, n - 1)]
        for k in range(sub):
            t = k / sub
            t2, t3 = t * t, t * t * t
            out.append(tuple(.5 * ((2 * p1[c]) + (-p0[c] + p2[c]) * t + (2 * p0[c] - 5 * p1[c] + 4 * p2[c] - p3[c]) * t2 + (-p0[c] + 3 * p1[c] - 3 * p2[c] + p3[c]) * t3) for c in range(4)))
    out.append(tuple(defs[-1]))
    return out


NB = 72   # vertices around every ring (was 40): the silhouette and the shading no longer show facets
ring_defs = [(.010, .120, .150, ZC + .10), (.060, .130, .165, ZC + .09), (.150, .150, .205, ZC + .06), (.250, .176, .255, ZC + .03),
             (.340, .190, .282, ZC + .005), (.395, .196, .292, ZC), (.405, .196, .295, ZC)]
outer = [sup(bm, BX, cz, rx, rz, y, 2.5, NB) for y, rx, rz, cz in spline_rings(ring_defs, 4)]
loft(pn, outer, 'Toilet_Porcelain')
cap(pn, outer[0], 'Toilet_Porcelain', (0, -1, 0))
# Inner wall: one continuous surface from the rim down through the waterline into the trap sump (no separate dish any more), densified so the water shows no concentric steps.
WATER_Y = .290
inner_defs = [(.405, .150, .236, ZC), (.375, .143, .228, ZC), (.330, .132, .206, ZC + .004), (WATER_Y, .122, .190, ZC + .008),
              (.262, .114, .172, ZC + .010), (.225, .098, .147, ZC + .012), (.190, .075, .115, ZC + .014), (.160, .046, .072, ZC + .016), (.140, .030, .046, ZC + .016)]
inner = [sup(bm, BX, cz, rx, rz, y, 2.4, NB) for y, rx, rz, cz in spline_rings(inner_defs, 4)]
loft(pn, inner, 'Toilet_Porcelain', inward=True)
annulus(pn, outer[-1], inner[0], 'Toilet_Porcelain', up=True)
wi = min(range(len(inner)), key=lambda i: abs(inner[i][0].co.y - WATER_Y))
cap(pn, inner[wi], 'Toilet_Water', (0, 1, 0))   # standing water about 11 cm under the rim
cap(pn, inner[-1], 'Toilet_Dark', (0, 1, 0))     # trap opening at the bottom of the sump
# rear shelf joining bowl and cistern, floor bolt caps
rbox(pn, (BX, .43, 19.063), (.36, .10, .145), 'Toilet_Porcelain', bevel=.02)
for sx_ in (-1, 1):
    lathe(pn, (BX + sx_ * .13, 0, ZC + .09), [(0, .012), (.026, .012), (.026, .022), (.018, .036), (0, .038)], 'Toilet_Chrome', n=16)

pn = part('Toilet_Seat')
bm = parts[pn][0]
seat_profile = [(-.032, 0), (-.032, .020), (-.022, .031), (.022, .031), (.032, .020), (.032, 0)]
sweep(pn, (BX, ZC, .178, .268, 2.4, 44), seat_profile, 'Toilet_Seat_Plastic', y0=.409)
for sx_ in (-1, 1):
    tube(pn, [(BX + sx_ * .11 - .018, .433, ZC + .292), (BX + sx_ * .11 + .018, .433, ZC + .292)], .016, 'Toilet_Chrome', n=12)
for sx_ in (-1, 1):   # rubber bumpers under the front
    lathe(pn, (BX + sx_ * .10, .398, ZC - .25), [(0, 0), (.014, 0), (.014, .011), (0, .011)], 'Toilet_Rubber', n=12)

pn = part('Toilet_Lid')
bm = parts[pn][0]
lid_defs = [(0.0, .198, .292, 0), (.003, .204, .298, 0), (.017, .204, .298, 0), (.022, .196, .290, 0)]
lid_rings = [sup(bm, BX, ZC, rx, rz, .44 + y, 2.5, 40) for y, rx, rz, _ in lid_defs]
loft(pn, lid_rings, 'Toilet_Seat_Plastic')
cap(pn, lid_rings[0], 'Toilet_Seat_Plastic', (0, -1, 0))
cap(pn, lid_rings[-1], 'Toilet_Seat_Plastic', (0, 1, 0))
rotate(list(bm.verts), Vector((BX, .44, ZC + .292)), 'X', math.radians(86))

pn = part('Toilet_Cistern')
rbox(pn, (BX, .705, 19.055), (.42, .47, .16), 'Toilet_Porcelain', bevel=.022)
rbox(pn, (BX, .955, 19.055), (.45, .034, .18), 'Toilet_Porcelain', bevel=.012)
lathe(pn, (BX - .075, .972, 19.055), [(0, 0), (.036, 0), (.036, .012), (.030, .016), (0, .016)], 'Toilet_Chrome', n=24)
lathe(pn, (BX + .075, .972, 19.055), [(0, 0), (.026, 0), (.026, .012), (.021, .016), (0, .016)], 'Toilet_Chrome', n=24)
tube(pn, [(BX + .20, .30, 19.12), (BX + .20, .52, 19.12)], .009, 'Toilet_Chrome', n=10)   # supply pipe up the wall side

# =====================================================================================================================
# 2. Basin, tap, trap
# =====================================================================================================================
BZ = CZ0 + .182        # basin centre z
pn = part('Basin')
bm = parts[pn][0]
b_out = [(.866, .232, .180), (.858, .234, .182), (.820, .228, .178), (.775, .205, .166), (.735, .160, .140), (.712, .095, .095)]
bo = [sup(bm, SX, BZ, rx, rz, y, 3.0, 40) for y, rx, rz in b_out]
loft(pn, bo, 'Toilet_Porcelain')
cap(pn, bo[-1], 'Toilet_Porcelain', (0, -1, 0))
b_in = [(.866, .206, .152), (.850, .200, .148), (.810, .180, .136), (.770, .140, .112), (.745, .062, .060)]
bi = [sup(bm, SX, BZ, rx, rz, y, 3.0, 40) for y, rx, rz in b_in]
annulus(pn, bo[0], bi[0], 'Toilet_Porcelain', up=True)
loft(pn, bi, 'Toilet_Porcelain', inward=True)
cap(pn, bi[-1], 'Toilet_Porcelain', (0, 1, 0))   # bottom is porcelain; the drain hole is cut by the flange below
rbox(pn, (SX, .885, CZ0 + .012), (.462, .052, .024), 'Toilet_Porcelain', bevel=.01)          # backsplash
# drain: a chrome flange countersunk into the porcelain, a dark waste hole, and a short sleeve down into it (the pop-up stopper itself is built in Unity so it can move)
lathe(pn, (SX, 0, BZ), [(.034, .7435), (.056, .7435), (.056, .7475), (.050, .7490), (.040, .7468), (.034, .7390)], 'Toilet_Chrome', n=40)
lathe(pn, (SX, 0, BZ), [(0, .7445), (.034, .7445), (.034, .7400), (0, .7400)], 'Toilet_Dark', n=40)
lathe(pn, (SX, 0, BZ), [(.0335, .7440), (.0335, .7200), (.030, .7200), (.030, .7440)], 'Toilet_Chrome', n=24)
# overflow slot on the rim side, a small chrome-edged opening below the brim at the back
rbox(pn, (SX, .846, CZ0 + .036), (.050, .010, .004), 'Toilet_Dark', bevel=.002)
rbox(pn, (SX, .700, CZ0 + .045), (.30, .018, .075), 'Toilet_Porcelain', bevel=.006)           # wall bracket under the basin
for sx_ in (-1, 1):
    rbox(pn, (SX + sx_ * .15, .665, CZ0 + .06), (.018, .09, .10), 'Toilet_Steel', bevel=.005)

pn = part('Basin_Tap')
tz = CZ0 + .072
lathe(pn, (SX, .866, tz), [(0, 0), (.046, 0), (.046, .012), (.034, .020), (.028, .036), (0, .036)], 'Toilet_Chrome', n=28)
tube(pn, [(SX, .894, tz), (SX, .94, tz)], .0235, 'Toilet_Chrome', n=20)
spout = fillet([(SX, .94, tz), (SX, .964, tz), (SX, .964, tz + .085), (SX, .94, tz + .125), (SX, .916, tz + .125)], .045)
tube(pn, spout, [.0185] * (len(spout) - 3) + [.0185, .0170, .0150], 'Toilet_Chrome', n=18)
lathe(pn, (SX, .905, tz + .125), [(0, 0), (.0165, 0), (.0165, .016), (.013, .019), (0, .019)], 'Toilet_Steel', n=16)   # aerator
pn = part('Basin_Tap_Lever')
tube(pn, [(SX + .012, .925, tz), (SX + .085, .958, tz + .008)], .0105, 'Toilet_Chrome', n=12)                       # lever
rbox(pn, (SX + .092, .961, tz + .009), (.040, .014, .026), 'Toilet_Chrome', bevel=.005, rot=('Z', math.radians(22)))

pn = part('Basin_Trap')
trap = fillet([(SX, .722, BZ), (SX, .54, BZ), (SX, .46, BZ - .05), (SX, .46, CZ0 + .045)], .05)
tube(pn, trap, .016, 'Toilet_Chrome', n=14)
lathe(pn, (SX, .722, BZ), [(0, 0), (.026, 0), (.026, -.014), (.018, -.020), (0, -.020)], 'Toilet_Chrome', n=16)
lathe(pn, (SX, 0, CZ0 + .012), [(0, 0), (.034, 0), (.034, .0), (.034, .012)], 'Toilet_Chrome', n=12, axis='X', ang=math.radians(90), pivot=(SX, 0, CZ0 + .012))
# wall escutcheon for the trap outlet (disc facing the cell)
bm_t = parts[pn][0]
disc = lathe(pn, (0, 0, 0), [(0, 0), (.034, 0), (.034, .010), (.024, .014), (0, .014)], 'Toilet_Chrome', n=20)
rotate(disc, Vector((0, 0, 0)), 'X', math.radians(90))
for v in disc:
    v.co += Vector((SX, .46, CZ0))

# =====================================================================================================================
# 3. Mirror, soap, paper holder, grab rail, vent, ceiling light
# =====================================================================================================================
pn = part('Mirror')
bm = parts[pn][0]
MY, MZ = 1.50, CZ0 + .004
glass_a = sup(bm, 0, 0, .180, .280, 0, 7.0, 44)
cap(pn, glass_a, 'Toilet_Mirror', (0, 1, 0))
frame_profile = [(-.012, 0), (-.012, .008), (-.006, .0125), (.006, .0125), (.012, .008), (.012, 0)]
sweep(pn, (0, 0, .192, .292, 7.0, 44), frame_profile, 'Toilet_Steel', y0=-.001)
sc_ = [(sx_ * .176, sz_ * .276) for sx_ in (-1, 1) for sz_ in (-1, 1)]
for x_, z_ in sc_:
    d_ = lathe(pn, (x_, .0125, z_), [(0, 0), (.008, 0), (.008, .003), (.005, .005), (0, .005)], 'Toilet_Chrome', n=10)
allv = list(bm.verts)
rotate(allv, Vector((0, 0, 0)), 'X', math.radians(90))
for v in allv:
    v.co += Vector((SX, MY, MZ))

pn = part('Soap_Dispenser')
SZ = CZ0 + .006
rbox(pn, (1.26, 1.14, SZ), (.100, .210, .010), 'Toilet_Steel', bevel=.005)              # wall plate
bottle = lathe(pn, (1.26, 1.040, SZ + .052), [(0, 0), (.040, 0), (.044, .005), (.044, .135), (.037, .157), (.022, .170), (0, .173)], 'Toilet_Plate', n=32)
rbox(pn, (1.26, 1.125, SZ + .0965), (.028, .100, .002), 'Toilet_Dark', bevel=.0006)       # level window
pn = part('Soap_Pump')
rbox(pn, (1.26, 1.232, SZ + .052), (.052, .032, .052), 'Toilet_Steel', bevel=.010)       # pump head housing
tube(pn, [(1.26, 1.240, SZ + .052), (1.26, 1.254, SZ + .052), (1.26, 1.254, SZ + .098)], .008, 'Toilet_Chrome', n=12)

pn = part('Paper_Holder')
PZ, PY = 18.62, .70
rbox(pn, (WALL_X - .004, PY, PZ), (.008, .165, .190), 'Toilet_Steel', bevel=.003)          # back plate
for e in (-1, 1):
    rbox(pn, (WALL_X - .052, PY, PZ + e * .096), (.100, .155, .006), 'Toilet_Steel', bevel=.002)   # cheeks
rbox(pn, (WALL_X - .052, PY + .082, PZ), (.100, .008, .198), 'Toilet_Steel', bevel=.003)          # top cover
roll = lathe(pn, (0, 0, 0), [(0, -.045), (.060, -.045), (.060, .045), (0, .045)], 'Toilet_Paper', n=32)
rotate(roll, Vector((0, 0, 0)), 'X', math.radians(90))
core = lathe(pn, (0, 0, 0), [(0, -.047), (.021, -.047), (.021, .047), (0, .047)], 'Toilet_Cardboard', n=20)
rotate(core, Vector((0, 0, 0)), 'X', math.radians(90))
for v in roll + core:
    v.co += Vector((WALL_X - .062, PY - .005, PZ))
tail = fillet([(WALL_X - .122, PY - .006, PZ), (WALL_X - .122, PY - .06, PZ), (WALL_X - .105, PY - .115, PZ)], .02, 4)
bm = parts[pn][0]
ribbon_rows = []
for p in tail:
    ribbon_rows.append([bm.verts.new((p.x, p.y, PZ - .045)), bm.verts.new((p.x, p.y, PZ + .045))])
for i in range(len(ribbon_rows) - 1):
    face(bm, [ribbon_rows[i][0], ribbon_rows[i][1], ribbon_rows[i + 1][1], ribbon_rows[i + 1][0]], mi(pn, 'Toilet_Paper'), Vector((-1, 0, 0)))
    face(bm, [ribbon_rows[i][0], ribbon_rows[i + 1][0], ribbon_rows[i + 1][1], ribbon_rows[i][1]], mi(pn, 'Toilet_Paper'), Vector((1, 0, 0)))

pn = part('Grab_Rail')
GZ, GY, GX = 18.75, .90, 1.303
path = fillet([(WALL_X, GY, GZ - .29), (GX, GY, GZ - .29), (GX, GY, GZ + .29), (WALL_X, GY, GZ + .29)], .03)
tube(pn, path, .0155, 'Toilet_Steel', n=16)
for e in (-1, 1):
    lathe(pn, (WALL_X - .0, GY, GZ + e * .29), [(0, 0), (.036, 0), (.036, .008), (.028, .012), (.018, .016), (0, .016)], 'Toilet_Steel', n=20, axis='Z', ang=math.radians(90), pivot=(WALL_X, GY, GZ + e * .29))
for zz_ in (GZ - .15, GZ + .15):
    tube(pn, [(GX, GY, zz_), (WALL_X - .004, GY, zz_)], .0125, 'Toilet_Steel', n=14)
    tube(pn, [(WALL_X - .010, GY, zz_), (WALL_X, GY, zz_)], .033, 'Toilet_Steel', n=22)
    tube(pn, [(GX - .004, GY, zz_), (GX + .004, GY, zz_)], .019, 'Toilet_Steel', n=16)

pn = part('Vent_Grille')
VZ, VY = CZ1 - .004, 1.90
rbox(pn, (BX, VY, VZ), (.380, .160, .010), 'Toilet_Steel', bevel=.004)
rbox(pn, (BX, VY, VZ - .0055), (.340, .120, .004), 'Toilet_Dark', bevel=.001)
for k in range(5):
    rbox(pn, (BX, VY - .048 + k * .024, VZ - .014), (.330, .006, .026), 'Toilet_Steel', bevel=.0015, rot=('X', math.radians(28)))

pn = part('Ceiling_Light')
CZC = (CZ0 + CZ1) / 2
LY = 2.08 + .30 * math.sqrt(1 - (BX / 1.40) ** 2)
slope = (-.30 * (BX / 1.40 ** 2)) / math.sqrt(1 - (BX / 1.40) ** 2)
lv = lathe(pn, (0, 0, 0), [(0, -.002), (.138, -.002), (.138, .006), (.126, .010), (0, .010)], 'Toilet_Steel', n=48)
lv += lathe(pn, (0, 0, 0), [(.138, -.002), (.152, -.002), (.152, .004), (.138, .008)], 'Toilet_Steel', n=48)
for k_ in range(4):
    a_ = k_ * math.pi / 2 + math.pi / 4
    lv += lathe(pn, (math.cos(a_) * .145, 0, math.sin(a_) * .145), [(0, -.006), (.009, -.006), (.009, -.003), (.005, .000), (0, .000)], 'Toilet_Chrome', n=10, axis='Y')
pn2 = part('Ceiling_Light_Diffuser')
lv2 = lathe(pn2, (0, 0, 0), [(0, -.010), (.112, -.010), (.118, -.006), (.118, -.002), (0, -.002)], 'Toilet_Diffuser', n=48)
for vv in (lv, lv2):
    rotate(vv, Vector((0, 0, 0)), 'Z', math.atan(slope))
    for v in vv:
        v.co += Vector((BX, LY - .003, CZC))

# =====================================================================================================================
# export (+ per-part renders)
# =====================================================================================================================
root = bpy.data.objects.new('Toilet_Fixtures', None)
bpy.context.collection.objects.link(root)
objs = {}
for name, (bm, ms) in parts.items():
    bmesh.ops.remove_doubles(bm, verts=list(bm.verts), dist=1e-5)
    for v in bm.verts:
        v.co = Vector((-v.co.x, -v.co.z, v.co.y))   # the FBX axis conversion mirrors x, so author x is negated here
    bmesh.ops.reverse_faces(bm, faces=list(bm.faces))   # (the mirror above reverses the winding)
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
    mod.split_angle = math.radians(38)
    objs[name] = ob

bpy.ops.object.select_all(action='SELECT')
bpy.context.view_layer.objects.active = root
bpy.ops.export_scene.fbx(filepath=str(OUT_DIR / 'ToiletFixtures.fbx'), use_selection=True,
                         axis_forward='-Z', axis_up='Y', apply_unit_scale=True,
                         apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True,
                         object_types={'EMPTY', 'MESH'}, mesh_smooth_type='FACE', path_mode='COPY',
                         embed_textures=False, use_mesh_modifiers=True)
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT / 'tools/passenger/ToiletFixtures.blend'))
print('TOILET_FIXTURES_OK', {n: len(o.data.polygons) for n, o in objs.items()})

if RENDER:
    PREV_DIR.mkdir(parents=True, exist_ok=True)
    sc = bpy.context.scene
    for eng in ('BLENDER_EEVEE', 'BLENDER_EEVEE_NEXT', 'BLENDER_WORKBENCH'):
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
    # facing direction of each part in the Blender frame (x, -z, y): where the room sees it from
    FACE = {'Toilet_Bowl': (0, 1, .55), 'Toilet_Seat': (0, 1, .8), 'Toilet_Lid': (0, 1, .3), 'Toilet_Cistern': (0, 1, .4),
            'Basin': (0, -1, .6), 'Basin_Tap': (0, -1, .5), 'Basin_Trap': (0, -1, .2), 'Mirror': (0, -1, .1), 'Soap_Dispenser': (0, -1, .2), 'Soap_Pump': (0, -1, .2), 'Basin_Tap_Lever': (0, -1, .5),
            'Paper_Holder': (1, 0, .3), 'Grab_Rail': (1, 0, .3), 'Vent_Grille': (0, 1, 0), 'Ceiling_Light': (0, 0, -1), 'Ceiling_Light_Diffuser': (0, 0, -1)}
    for name, ob in objs.items():
        for o2 in objs.values():
            o2.hide_render = o2 is not ob
        pts = [ob.matrix_world @ Vector(c) for c in ob.bound_box]
        lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
        hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
        ctr, dim = (lo + hi) / 2, max((hi - lo).length, .1)
        f = Vector(FACE[name]).normalized()
        side = f.cross(Vector((0, 0, 1))) if abs(f.z) < .9 else Vector((1, 0, 0))
        for vn, vec in {'a': f + side * .55, 'b': f - side * .55, 'c': f * .4 + side * 1.2 + Vector((0, 0, .3))}.items():
            cam.location = ctr + vec.normalized() * dim * 1.45
            cam.rotation_euler = (ctr - cam.location).to_track_quat('-Z', 'Y').to_euler()
            cam.data.lens = 50
            sc.render.filepath = str(PREV_DIR / (name + '_' + vn + '.png'))
            bpy.ops.render.render(write_still=True)
    # assembled cell with ghost walls: relations between the parts
    for o2 in objs.values():
        o2.hide_render = False
    wallmat = bpy.data.materials.new('wall')
    wallmat.diffuse_color = (.75, .72, .65, 1)
    wallmat.use_nodes = True
    wallmat.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (.75, .72, .65, 1)

    def plane(cx, cy, cz, sx, sy, sz):
        bpy.ops.mesh.primitive_cube_add(size=1, location=(-cx, -cz, cy))
        o = bpy.context.active_object
        o.scale = (sx, sz, sy)
        o.data.materials.append(wallmat)
        return o
    plane((.53 + 1.35) / 2, .0, (CZ0 + CZ1) / 2, .82, .02, 1.57)                # floor
    plane(1.36, 1.1, (CZ0 + CZ1) / 2, .02, 2.2, 1.57)                          # +x wall
    plane((.53 + 1.35) / 2, 1.1, CZ1 + .01, .82, 2.2, .02)                     # rear wall
    plane((.53 + 1.35) / 2, 1.1, CZ0 - .01, .82, 2.2, .02)                     # front wall
    for vn, loc, tgt in (('cell_a', (-.2, -17.2, 1.7), (-1.0, -18.4, .9)), ('cell_b', (-.9, -17.0, 1.9), (-1.1, -18.6, .9)), ('cell_c', (-.62, -19.0, 1.8), (-1.1, -18.0, .8))):
        cam.location = Vector(loc)
        cam.rotation_euler = (Vector(tgt) - cam.location).to_track_quat('-Z', 'Y').to_euler()
        cam.data.lens = 28
        sc.render.filepath = str(PREV_DIR / (vn + '.png'))
        bpy.ops.render.render(write_still=True)
    print('TOILET_RENDERS_OK', sc.render.engine)
