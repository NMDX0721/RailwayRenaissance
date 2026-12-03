"""Saloon end-wall structures, one FBX per model (Assets/Models/Cab/Upgrade/End_*.fbx), placed by Assets/Editor/EndStructures.cs.
Wall-local frame (same handedness as the cab scripts, converted on export): x along the wall, y up from the floor, z OUT of the wall into the room.
Models: End_WallCabinets (rear, 2 doors), End_WallCabinet1 (front, 1 door), End_Pantry (counter + microwave + kettle + cups), End_InfoScreen,
End_ControlPanel, End_LuggageRack (bracket + rails + net, tilted shelf and front lip), End_Luggage (bags that sit on the rack).
Run: blender --background --python tools/cab/build_end_structures.py [-- --render]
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
RENDER = '--render' in sys.argv
OUT_DIR.mkdir(parents=True, exist_ok=True)
if RENDER:
    PREV_DIR.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)

MATS = {   # name: (rgb, metal, rough)
    'End_Laminate': ((.82, .80, .72), 0, .5), 'End_LaminateDark': ((.20, .21, .21), 0, .55), 'End_Steel': ((.66, .67, .67), 1, .32),
    'End_Alu': ((.78, .79, .80), 1, .28), 'End_Rubber': ((.02, .02, .02), 0, .75), 'End_PlasticBlack': ((.03, .03, .035), 0, .4),
    'End_PlasticWhite': ((.80, .80, .76), 0, .4), 'End_Glass': ((.02, .03, .035), 0, .1), 'End_Net': ((.05, .05, .055), .3, .5),
    'End_Counter': ((.56, .57, .56), .7, .38), 'End_KettleSteel': ((.72, .73, .73), 1, .25), 'End_Cup': ((.92, .92, .90), 0, .6),
    'End_CupRed': ((.62, .10, .08), 0, .55), 'End_Screen': ((1, 1, 1), 0, .2), 'End_Label': ((1, 1, 1), 0, .5),
    'End_LedGreen': ((.1, .8, .3), 0, .3), 'End_LedAmber': ((1, .62, .15), 0, .3), 'End_LedStrip': ((1, .86, .6), 0, .3),
    'End_Suitcase': ((.66, .58, .44), 0, .42), 'End_SuitcaseTrim': ((.04, .04, .045), 0, .5), 'End_Duffel': ((.34, .22, .12), 0, .75),
    'End_Backpack': ((.18, .21, .12), 0, .8), 'End_MicroBody': ((.80, .80, .76), 0, .4), 'End_TeaBox': ((.12, .36, .22), 0, .5),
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

parts = {}


def part(name, group):
    parts[name] = (bmesh.new(), [], group)
    return name


def mi(pn, mat):
    ms = parts[pn][1]
    if mat not in ms:
        ms.append(mat)
    return ms.index(mat)


def rbox(pn, c, s, mat, bevel=.0, seg=2, rot=None, pivot=None, front_mat=None, front_uv=False):
    """Rounded box centred on c, size s; rot=(axis, radians) about pivot. front_mat: material of the +z face (optional UV 0..1 over that face)."""
    bm = parts[pn][0]
    res = bmesh.ops.create_cube(bm, size=1.0)
    vs = res['verts']
    for v in vs:
        v.co = Vector((v.co.x * s[0], v.co.y * s[1], v.co.z * s[2]))
    if bevel > 0:
        edges = list({e for v in vs for e in v.link_edges})
        out = bmesh.ops.bevel(bm, geom=edges, offset=min(bevel, min(s) * .49), segments=seg, affect='EDGES', profile=.6)
        vs = list({v for v in out['verts']} | {v for v in vs if v.is_valid})
    for v in vs:
        v.co += Vector(c)
    if rot:
        axis, ang = rot
        p = Vector(pivot if pivot is not None else c)
        m = Matrix.Rotation(ang, 3, Vector(axis))
        for v in vs:
            v.co = p + m @ (v.co - p)
    idx = mi(pn, mat)
    faces = {f for v in vs if v.is_valid for f in v.link_faces}
    for f in faces:
        f.material_index = idx
    if front_mat:
        fi = mi(pn, front_mat)
        fr = [f for f in faces if f.normal.z > .999 and f.is_valid]
        if fr:
            f = max(fr, key=lambda q: q.calc_area())
            f.material_index = fi
            if front_uv:
                uv = bm.loops.layers.uv.verify()
                xs = [l.vert.co.x for l in f.loops]
                ys = [l.vert.co.y for l in f.loops]
                for l in f.loops:
                    l[uv].uv = ((l.vert.co.x - min(xs)) / (max(xs) - min(xs)), (l.vert.co.y - min(ys)) / (max(ys) - min(ys)))
    return vs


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


def tube(pn, pts, r, mat, n=8):
    bm = parts[pn][0]
    pts = [Vector(p) for p in pts]
    rings, u = [], None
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
            bm.faces.new(ring).material_index = idx
        except ValueError:
            pass


def rod(pn, a, b, r, mat, n=6):
    tube(pn, [a, b], r, mat, n)


# =====================================================================================================================
# WALL CABINETS  (hung on the wall, y from yb to yt; hinged flush doors, aluminium finger rail on each door's lower edge, LED strip under)
# =====================================================================================================================
def build_cabinet(group, W, yb, yt, D, doors, tag):
    pn = part('Cab_Carcass' + tag, group)
    pd = part('Cab_Doors' + tag, group)
    pf = part('Cab_Fittings' + tag, group)
    H = yt - yb
    t = .018
    cy = (yb + yt) / 2
    rbox(pn, (0, cy, D / 2), (W, H, D - .002), 'End_Laminate', bevel=.006, seg=2) if False else None
    # open-back box: top, bottom, two sides, back
    rbox(pn, (0, yt - t / 2, D / 2), (W, t, D), 'End_Laminate', bevel=.004)
    rbox(pn, (0, yb + t / 2, D / 2), (W, t, D), 'End_Laminate', bevel=.004)
    for sx in (-1, 1):
        rbox(pn, (sx * (W / 2 - t / 2), cy, D / 2), (t, H - 2 * t, D), 'End_Laminate', bevel=.003)
    rbox(pn, (0, cy, .006), (W - 2 * t, H - 2 * t, .012), 'End_LaminateDark')
    # shelf inside (seen when the door is open)
    rbox(pn, (0, cy, D / 2 - .01), (W - 2 * t, .012, D - .04), 'End_Laminate', bevel=.002)
    # doors with a 3 mm reveal
    dw = (W - .004 * (doors + 1)) / doors
    for i in range(doors):
        x = -W / 2 + .004 + dw / 2 + i * (dw + .004)
        rbox(pd, (x, cy, D + .008), (dw, H - .006, .018), 'End_Laminate', bevel=.004, seg=2)
        rbox(pd, (x, cy, D + .0175), (dw - .03, H - .04, .002), 'End_Laminate', bevel=.0008, seg=1)        # shallow raised panel line
        # aluminium finger rail along the lower edge, pull on the free side
        rbox(pf, (x, yb + .020, D + .026), (dw - .04, .014, .016), 'End_Alu', bevel=.004, seg=2)
        # soft-close hinge cups on the outer edge
        hx = x - (dw / 2 - .012) * (1 if i % 2 else -1) * -1
        for hy in (yb + .06, yt - .06):
            cyl(pf, (hx, hy, D - .002), (hx, hy, D + .002), .008, 'End_Steel', n=12)
    # LED strip under the cabinet, slim housing
    rbox(pf, (0, yb - .008, D - .06), (W - .08, .012, .02), 'End_Alu', bevel=.003)
    rbox(pf, (0, yb - .0145, D - .06), (W - .1, .003, .014), 'End_LedStrip')
    # wall mounting rail along the top
    rbox(pf, (0, yt - .05, .004), (W - .04, .03, .008), 'End_Steel')


build_cabinet('cab2', .76, 1.50, 2.00, .30, 2, '_2')
build_cabinet('cab1', .50, 1.50, 1.82, .20, 1, '_1')

# =====================================================================================================================
# PANTRY COUNTER  (x -.38 .. .38, D .40, top at .90; microwave on the left, kettle and cups on the right, wall socket on the splashback)
# =====================================================================================================================
PW, PD, PT = .76, .40, .90
for n in ('Pantry_Base', 'Pantry_Top', 'Pantry_Microwave', 'Pantry_Cups'):
    part(n, 'pantry')
rbox('Pantry_Base', (0, .04, .17), (PW - .04, .08, .28), 'End_Laminate', bevel=.004)                # recessed toe kick (same laminate, no black residue)
rbox('Pantry_Base', (0, .48, PD / 2 - .005), (PW - .02, .78, PD - .02), 'End_Laminate', bevel=.006)       # carcass
dwid = (PW - .02 - .012) / 2
for sx in (-1, 1):
    rbox('Pantry_Base', (sx * (dwid / 2 + .003), .36, PD + .006), (dwid, .56, .018), 'End_Laminate', bevel=.004)
    rbox('Pantry_Base', (sx * .018, .36, PD + .026), (.014, .22, .014), 'End_Alu', bevel=.004)               # vertical pull
rbox('Pantry_Base', (0, .805, PD + .006), (PW - .02, .115, .018), 'End_Laminate', bevel=.004)               # drawer face
rbox('Pantry_Base', (0, .790, PD + .025), (.20, .014, .014), 'End_Alu', bevel=.004)
# worktop with a bullnose front, side upstand and splashback
rbox('Pantry_Top', (0, PT - .016, PD / 2 + .005), (PW + .02, .032, PD + .02), 'End_Counter', bevel=.008, seg=3)
rbox('Pantry_Top', (0, PT + .06, .008), (PW + .02, .12, .016), 'End_Counter', bevel=.004)
for sx in (-1, 1):
    rbox('Pantry_Top', (sx * (PW / 2 + .008), PT + .018, PD / 2 + .005), (.012, .036, PD + .02), 'End_Counter', bevel=.004)
# wall socket on the splashback
rbox('Pantry_Top', (-.17, PT + .075, .021), (.075, .075, .012), 'End_PlasticWhite', bevel=.004)
rbox('Pantry_Top', (-.17, PT + .075, .029), (.05, .05, .006), 'End_PlasticBlack', bevel=.003)

# microwave 36 x 21.5 x 28
MX, MY0, MZ = -.17, PT, .06
MWD, MWH, MWDEP = .36, .215, .28
rbox('Pantry_Microwave', (MX, MY0 + MWH / 2 + .008, MZ + MWDEP / 2), (MWD, MWH, MWDEP), 'End_MicroBody', bevel=.012, seg=3)
for fx in (-1, 1):
    rbox('Pantry_Microwave', (MX + fx * .15, MY0 + .004, MZ + .05), (.03, .008, .03), 'End_Rubber')
    rbox('Pantry_Microwave', (MX + fx * .15, MY0 + .004, MZ + MWDEP - .05), (.03, .008, .03), 'End_Rubber')
fz = MZ + MWDEP
rbox('Pantry_Microwave', (MX - .045, MY0 + MWH / 2 + .008, fz + .002), (.23, .17, .004), 'End_PlasticBlack', bevel=.004)       # door frame
rbox('Pantry_Microwave', (MX - .045, MY0 + MWH / 2 + .008, fz + .0045), (.20, .14, .002), 'End_Glass')                          # window
rbox('Pantry_Microwave', (MX + .124, MY0 + MWH / 2 + .008, fz + .002), (.082, .17, .004), 'End_PlasticBlack', bevel=.004)       # control column
rbox('Pantry_Microwave', (MX + .124, MY0 + MWH - .03, fz + .0045), (.058, .028, .002), 'End_LedGreen')                          # display
for k in range(4):
    rbox('Pantry_Microwave', (MX + .108 + (k % 2) * .032, MY0 + .13 - (k // 2) * .026, fz + .006), (.024, .016, .006), 'End_Alu', bevel=.002)
cyl('Pantry_Microwave', (MX + .124, MY0 + .06, fz + .004), (MX + .124, MY0 + .06, fz + .018), .019, 'End_Alu', n=20)             # timer dial
rod('Pantry_Microwave', (MX + .045, MY0 + .04, fz + .020), (MX + .045, MY0 + MWH - .02, fz + .020), .0065, 'End_Alu', 8)          # door pull
for k in range(5):
    rbox('Pantry_Microwave', (MX - .06 + k * .02, MY0 + MWH + .0085, MZ + .09), (.008, .002, .10), 'End_PlasticBlack')        # top vent slots

# free tea station where the kettle used to be (hot water comes from the boiler on the pillar): two tea-bag boxes and a sachet tray
rbox('Pantry_Cups', (.17, PT + .045, .16), (.15, .09, .11), 'End_TeaBox', bevel=.004)
rbox('Pantry_Cups', (.17, PT + .092, .16), (.15, .002, .07), 'End_Cup')
rbox('Pantry_Cups', (.07, PT + .03, .13), (.11, .06, .09), 'End_Cup', bevel=.004)
rbox('Pantry_Cups', (.07, PT + .062, .13), (.11, .003, .07), 'End_CupRed')

# paper cups (stacked) in a holder, and a tea box
CX, CZ = .33, .30
cyl('Pantry_Cups', (CX, PT, CZ), (CX, PT + .012, CZ), .046, 'End_PlasticBlack', n=24)
for i in range(3):
    cyl('Pantry_Cups', (CX, PT + .012 + i * .016, CZ), (CX, PT + .012 + i * .016 + .085, CZ), .032, 'End_Cup', n=20, r2=.039)
cyl('Pantry_Cups', (CX, PT + .062, CZ), (CX, PT + .096, CZ), .0345, 'End_CupRed', n=20, r2=.037)
rbox('Pantry_Cups', (-.01, PT + .045, .31), (.14, .09, .10), 'End_TeaBox', bevel=.004)                                        # tea bags box left of the kettle
rbox('Pantry_Cups', (-.01, PT + .092, .31), (.14, .002, .06), 'End_Cup')

# =====================================================================================================================
# INFO SCREEN  (wall LCD 36 x 12.5 cm, centre y 1.28) and CONTROL PANEL (12 x 20 cm, centre y 1.20)
# =====================================================================================================================
part('Screen_Housing', 'screen')
part('Screen_Face', 'screen')
SW, SH, SY = .38, .13, 1.28
rbox('Screen_Housing', (0, SY, .006), (.12, .06, .012), 'End_PlasticBlack')                                       # wall plate / mount
rbox('Screen_Housing', (0, SY, .025), (SW, SH, .030), 'End_PlasticBlack', bevel=.008, seg=3)
rbox('Screen_Face', (0, SY, .0405), (SW - .02, SH - .02, .002), 'End_Glass', front_mat='End_Screen', front_uv=True)
rbox('Screen_Housing', (SW / 2 - .02, SY - SH / 2 + .008, .042), (.008, .006, .004), 'End_LedGreen')
rbox('Screen_Housing', (-SW / 2 + .03, SY - SH / 2 + .008, .042), (.018, .004, .003), 'End_Alu')

part('Panel_Plate', 'panel')
part('Panel_Parts', 'panel')
PWD, PHT, PY = .12, .20, 1.20
rbox('Panel_Plate', (0, PY, .008), (PWD, PHT, .016), 'End_Steel', bevel=.004, seg=2)
rbox('Panel_Plate', (0, PY, .0175), (PWD - .012, PHT - .012, .002), 'End_Glass', front_mat='End_Label', front_uv=True)
for i, y in enumerate((PY + .05, PY + .008, PY - .035)):                                                          # rocker switches beside the legends
    rbox('Panel_Parts', (.03, y, .024), (.026, .034, .012), 'End_PlasticBlack', bevel=.004)
    rbox('Panel_Parts', (.03, y + (.007 if i != 1 else -.007), .032), (.020, .014, .006), 'End_PlasticWhite', bevel=.002)
for y, m in ((PY + .075, 'End_LedGreen'), (PY - .075, 'End_LedAmber')):
    cyl('Panel_Parts', (-.035, y, .018), (-.035, y, .022), .0055, m, n=12)
cyl('Panel_Parts', (-.03, PY - .075, .018), (-.03, PY - .075, .018), .001, 'End_Alu', n=6) if False else None
cyl('Panel_Parts', (.03, PY - .077, .018), (.03, PY - .077, .032), .014, 'End_PlasticBlack', n=20)          # rotary knob
rbox('Panel_Parts', (.03, PY - .077, .0325), (.003, .020, .002), 'End_PlasticWhite')

# =====================================================================================================================
# LUGGAGE RACK  (x -.39..+.39; shelf falls 3.4 deg toward the room so bags settle back against the wall, front lip leans back 12 deg;
# three L brackets with braces, tube rails and a cord net; shelf top at 1.30 at the wall, 1.275 at the front)
# =====================================================================================================================
for n in ('Rack_Brackets', 'Rack_Frame', 'Rack_Net'):
    part(n, 'rack')
RL, RD = .78, .42
SLOPE = .06


def ys(z):
    return 1.30 - SLOPE * z


for bx in (-.33, 0, .33):
    rbox('Rack_Brackets', (bx, ys(0) - .12, .006), (.07, .22, .012), 'End_Steel', bevel=.004)                  # wall plate
    rod('Rack_Brackets', (bx, ys(0) - .035, .01), (bx, ys(RD) - .035, RD), .011, 'End_Steel', 8)              # arm under the shelf
    rod('Rack_Brackets', (bx, ys(0) - .21, .01), (bx, ys(RD * .86) - .04, RD * .86), .0095, 'End_Steel', 8)   # diagonal brace
    rbox('Rack_Brackets', (bx, ys(RD * .5) - .06, RD * .5), (.012, .06, .12), 'End_Steel', bevel=.002, rot=((1, 0, 0), math.atan(SLOPE)))   # gusset
    for hy in (ys(0) - .06, ys(0) - .18):
        cyl('Rack_Brackets', (bx - .02, hy, .012), (bx - .02, hy, .019), .006, 'End_Alu', n=10)
        cyl('Rack_Brackets', (bx + .02, hy, .012), (bx + .02, hy, .019), .006, 'End_Alu', n=10)

# shelf frame: front and back rails, side rails, intermediate cross rails
fz = RD
rod('Rack_Frame', (-RL / 2, ys(fz), fz), (RL / 2, ys(fz), fz), .013, 'End_Steel', 10)
rod('Rack_Frame', (-RL / 2, ys(.03), .03), (RL / 2, ys(.03), .03), .013, 'End_Steel', 10)
for sx in (-1, 1):
    rod('Rack_Frame', (sx * RL / 2, ys(.03), .03), (sx * RL / 2, ys(fz), fz), .012, 'End_Steel', 10)
for z in (.14, .27):
    rod('Rack_Frame', (-RL / 2, ys(z), z), (RL / 2, ys(z), z), .0075, 'End_Steel', 8)
# front lip: leans back 12 deg, 17 cm tall, upper rail and end posts
lz = fz - .17 * math.tan(math.radians(12))
ly = ys(fz) + .17 * math.cos(math.radians(12))
rod('Rack_Frame', (-RL / 2, ly, lz), (RL / 2, ly, lz), .011, 'End_Steel', 10)
for sx in (-1, 1):
    rod('Rack_Frame', (sx * RL / 2, ys(fz), fz), (sx * RL / 2, ly, lz), .011, 'End_Steel', 8)
    rod('Rack_Frame', (sx * RL / 2, ly, lz), (sx * RL / 2, ly + .0, .03), .0075, 'End_Steel', 6) if False else None
rod('Rack_Frame', (-RL / 2, ly + .30, .03), (RL / 2, ly + .30, .03), .009, 'End_Steel', 8)                      # upper back rail (hand hold, keeps bags from the wall panel)
for sx in (-1, 1):
    rod('Rack_Frame', (sx * RL / 2, ys(.03), .03), (sx * RL / 2, ly + .30, .03), .009, 'End_Steel', 8)
# net: floor cords + lip cords + back net up to the upper rail
nx = 12
for i in range(nx + 1):
    x = -RL / 2 + RL * i / nx
    rod('Rack_Net', (x, ys(.03) + .002, .03), (x, ys(fz) + .002, fz), .0022, 'End_Net', 4)
    rod('Rack_Net', (x, ys(fz), fz), (x, ly, lz), .0022, 'End_Net', 4)
    rod('Rack_Net', (x, ys(.03), .03), (x, ly + .30, .03), .0022, 'End_Net', 4)
for j in range(7):
    z = .03 + (fz - .03) * j / 6
    rod('Rack_Net', (-RL / 2, ys(z) + .002, z), (RL / 2, ys(z) + .002, z), .0022, 'End_Net', 4)
for j in range(1, 3):
    t = j / 3
    rod('Rack_Net', (-RL / 2, ys(fz) + (ly - ys(fz)) * t, fz + (lz - fz) * t), (RL / 2, ys(fz) + (ly - ys(fz)) * t, fz + (lz - fz) * t), .0022, 'End_Net', 4)
for j in range(1, 4):
    y = ys(.03) + (ly + .30 - ys(.03)) * j / 4
    rod('Rack_Net', (-RL / 2, y, .03), (RL / 2, y, .03), .0022, 'End_Net', 4)

# =====================================================================================================================
# LUGGAGE ON THE RACK  (same local frame as the rack)
# =====================================================================================================================
for n in ('Luggage_Suitcase', 'Luggage_Soft'):
    part(n, 'luggage')
ang = math.atan(SLOPE)


def on_shelf(cx, cz, w, h, d):
    """box centre for a bag of size (w,h,d) lying on the net at (cx, cz): returns centre point."""
    return (cx, ys(cz) + .004 + h / 2 * math.cos(ang), cz)


# suitcase lying on its back, wheels toward +x end of the rack
c = on_shelf(-.14, .22, .46, .20, .31)
rbox('Luggage_Suitcase', c, (.46, .20, .31), 'End_Suitcase', bevel=.03, seg=4, rot=((1, 0, 0), ang))
for fx in (-.08, .09):                                                       # two belts
    rbox('Luggage_Suitcase', (c[0] + fx, c[1] + .002, c[2]), (.022, .202, .312), 'End_SuitcaseTrim', bevel=.004, rot=((1, 0, 0), ang), pivot=c)
rbox('Luggage_Suitcase', (c[0], c[1] + .098, c[2]), (.46, .004, .012), 'End_SuitcaseTrim', rot=((1, 0, 0), ang), pivot=c)      # zip seam
rbox('Luggage_Suitcase', (c[0] - .2, c[1] + .005, c[2] - .13), (.08, .10, .035), 'End_SuitcaseTrim', bevel=.01, rot=((1, 0, 0), ang), pivot=c)   # carry handle
for sz in (-.11, .11):
    cyl('Luggage_Suitcase', (c[0] + .236, c[1] - .075, c[2] + sz), (c[0] + .262, c[1] - .075, c[2] + sz), .022, 'End_Rubber', n=14)   # wheels at one end
# soft duffel with a strap and a backpack leaning on it
c2 = on_shelf(.245, .21, .26, .17, .30)
rbox('Luggage_Soft', c2, (.26, .17, .30), 'End_Duffel', bevel=.06, seg=4, rot=((1, 0, 0), ang))
rbox('Luggage_Soft', (c2[0], c2[1] + .075, c2[2]), (.30, .03, .045), 'End_SuitcaseTrim', bevel=.008, rot=((1, 0, 0), ang), pivot=c2)
tube('Luggage_Soft', [(c2[0] - .08, c2[1] + .085, c2[2] - .06), (c2[0] - .03, c2[1] + .13, c2[2]), (c2[0] + .03, c2[1] + .13, c2[2]), (c2[0] + .08, c2[1] + .085, c2[2] - .06)], .007, 'End_SuitcaseTrim', 8)
c3 = (.18, ys(.15) + .004 + .15 * math.cos(ang) + .08, .10)
rbox('Luggage_Soft', (.30, ys(.30) + .21, .31), (.22, .30, .12), 'End_Backpack', bevel=.04, seg=4, rot=((1, 0, 0), -math.radians(14)), pivot=(.30, ys(.30) + .08, .30)) if False else None

# =====================================================================================================================
# export (Unity-frame -> Blender (-x,-z,y), same as tools/cab/build_cab_upgrade.py)
# =====================================================================================================================
made_all = {}


def export(group, fname, rootname):
    root = bpy.data.objects.new(rootname, None)
    bpy.context.collection.objects.link(root)
    made = {}
    for name, (bm, ms, g) in parts.items():
        if g != group:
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
    bpy.ops.object.select_all(action='DESELECT')
    root.select_set(True)
    for o in made.values():
        o.select_set(True)
    bpy.context.view_layer.objects.active = root
    bpy.ops.export_scene.fbx(filepath=str(OUT_DIR / fname), use_selection=True, axis_forward='-Z', axis_up='Y', apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True, object_types={'EMPTY', 'MESH'},
                             mesh_smooth_type='FACE', path_mode='COPY', embed_textures=False, use_mesh_modifiers=True)
    print('END_EXPORT_OK', fname, {n: len(o.data.polygons) for n, o in made.items()})
    made_all[group] = made


export('cab2', 'End_WallCabinets.fbx', 'End_WallCabinets')
export('cab1', 'End_WallCabinet1.fbx', 'End_WallCabinet1')
export('pantry', 'End_Pantry.fbx', 'End_Pantry')
export('screen', 'End_InfoScreen.fbx', 'End_InfoScreen')
export('panel', 'End_ControlPanel.fbx', 'End_ControlPanel')
export('rack', 'End_LuggageRack.fbx', 'End_LuggageRack')
export('luggage', 'End_Luggage.fbx', 'End_Luggage')
bpy.ops.wm.save_as_mainfile(filepath=str(ROOT / 'tools/cab/EndStructures.blend'))

if RENDER:
    sc = bpy.context.scene
    for eng in ('BLENDER_EEVEE', 'BLENDER_EEVEE_NEXT'):
        try:
            sc.render.engine = eng
            break
        except TypeError:
            continue
    sc.render.resolution_x, sc.render.resolution_y = 1000, 800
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

    def shoot(groups, name, loc_u, tgt_u, lens=50):
        for g, objs in made_all.items():
            for o in objs.values():
                o.hide_render = g not in groups
        c = lambda v: Vector((-v[0], -v[2], v[1]))
        cam.location = c(loc_u)
        cam.rotation_euler = (c(tgt_u) - cam.location).to_track_quat('-Z', 'Y').to_euler()
        cam.data.lens = lens
        sc.render.filepath = str(PREV_DIR / (name + '.png'))
        bpy.ops.render.render(write_still=True)
    shoot(['rack', 'luggage'], 'end_rack', (.9, 1.5, 1.4), (0, 1.25, .2), 40)
    shoot(['pantry', 'screen', 'panel', 'cab2'], 'end_pantry', (.9, 1.2, 1.6), (0, 1.1, .2), 42)
    shoot(['pantry'], 'end_pantry_top', (.5, 1.5, 1.0), (0, .95, .2), 40)
    shoot(['panel', 'screen'], 'end_screen_panel', (.2, 1.3, 1.1), (0, 1.25, 0), 38)
    print('END_RENDERS_OK')
