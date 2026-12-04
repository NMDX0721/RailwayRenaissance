"""Second set of mouse fittings: rolling siege-tower ladder, mouse toilet booth, mouse-door trim (lantern, studs, planks), gnaw marks, cloth flags.
Writes Assets/Models/Cab/Mouse/{MouseTower,MouseToilet,MouseDoorTrim,MouseGnaw,MouseFlags}.fbx. Object names are "<Label>__<materialKey>".
Run: blender --background --python tools/passenger/build_mouse_kit.py
"""
import math
import random
import sys
from pathlib import Path

import bpy

sys.path.insert(0, str(Path(__file__).resolve().parent))
from build_mouse_props import Part, Scene, arch_loop, ROOT_DIR  # noqa: E402

TAU = 2 * math.pi


def done(part, double=False, split=45, uvscale=3.0):
    """finish a part and give it box-projected UVs so the wood grain maps."""
    ob = part.finish(double=double, split=split)
    me = ob.data
    layer = me.uv_layers.new(name='UVMap')
    for poly in me.polygons:
        n = poly.normal
        ax = max(range(3), key=lambda i: abs(n[i]))
        u, v = [i for i in range(3) if i != ax]
        co = [me.vertices[me.loops[li].vertex_index].co for li in poly.loop_indices]
        # run the grain along the longer in-plane direction
        if max(c[u] for c in co) - min(c[u] for c in co) < max(c[v] for c in co) - min(c[v] for c in co):
            u, v = v, u
        for li, c in zip(poly.loop_indices, co):
            layer.data[li].uv = (c[u] * uvscale, c[v] * uvscale)
    return ob


def lerp(a, b, t):
    return tuple(a[i] + (b[i] - a[i]) * t for i in range(3))


def rot_z(ang):
    c, s = math.cos(ang), math.sin(ang)
    return lambda x, y, z: (x * c - y * s, x * s + y * c, z)


def rot_x(ang):
    c, s = math.cos(ang), math.sin(ang)
    return lambda x, y, z: (x, y * c - z * s, y * s + z * c)


def ring(part, centre, r, tube, axis, seg=28, sides=8):
    pts = []
    for i in range(seg + 1):
        a = TAU * i / seg
        c, s = math.cos(a) * r, math.sin(a) * r
        pts.append((centre[0] + c, centre[1] + s, centre[2]) if axis == 'z' else (centre[0] + c, centre[1], centre[2] + s))
    part.tube(pts, tube, tube, sides)


# ------------------------------------------------------------------------------------------------ siege-tower ladder
def build_tower():
    """local frame: origin on the floor under the deck centre; the stairs climb towards +x; x -0.49 .. 0.095, z +-0.2, deck top y 0.60.
    Movable groups (name prefix before '|'), re-parented to pivots in Unity: Wheel0..3, Handle, Coil, Upper (telescoping), Bell, Pennant,
    Step0..8, Rail0..2, Stringer (unit length along +x), Rope0..2 (unit length along +x)."""
    sc = Scene('Mouse_Tower_Parts')
    parts = {}

    def P(group, label, mat):
        key = (group, label)
        if key not in parts:
            parts[key] = Part(sc, (group + '|' if group else '') + label, mat)
        return parts[key]

    # chassis: two long sills, cross beams, two axles
    for z in (-.14, .14):
        P('', 'Sill', 'wood_dark').box((-.19, .082, z), (.55, .034, .030), bevel=.006)
    for x in (-.445, -.30, -.10, .065):
        P('', 'Beam', 'wood_dark').box((x, .080, 0), (.028, .026, .30), bevel=.004)
    for x in (-.37, .0):
        P('', 'Axle', 'steel_dark').tube([(x, .064, -.188), (x, .064, .188)], .0075, .0075, 10)
    # four chunky spoked wheels with iron tyres and brass hubs (order: x -.37/z-, x -.37/z+, x 0/z-, x 0/z+)
    n = 0
    for x in (-.37, .0):
        for z in (-.172, .172):
            g = 'Wheel%d' % n
            n += 1
            wood, iron, brass = P(g, 'Rim', 'wood_mid'), P(g, 'Tyre', 'steel_dark'), P(g, 'Hub', 'brass')
            c = (x, .064, z)
            ring(wood, c, .050, .0125, 'z', 30, 8)
            ring(iron, c, .0605, .0036, 'z', 30, 6)
            for k in range(8):
                a = TAU * k / 8 + .2
                wood.tube([c, (x + math.cos(a) * .048, .064 + math.sin(a) * .048, z)], .0055, .0045, 6)
            side = 1 if z > 0 else -1
            brass.sphere((x, .064, z + side * .012), .0145, (1, 1, .75), 12, 8)
            brass.sphere((x, .064, z + side * .024), .0055, (1, 1, 1), 8, 6)
            for k in range(8):
                a = TAU * k / 8 + .6
                brass.sphere((x + math.cos(a) * .050, .064 + math.sin(a) * .050, z + side * .0125), .0026, (1, 1, .6), 6, 4)

    rnd = random.Random(4)
    # fixed lower frame: fat outer posts, cross boards, back boards, diagonal braces
    for x in (-.100, .075):
        for z in (-.126, .126):
            P('', 'Post', 'wood_mid').tube([(x, .092, z), (x, .43, z)], .0128, .0118, 10)
            for y in (.10, .425):
                ring(P('', 'Binding', 'rope'), (x, y, z), .0135, .0028, 'x_flat', 14, 5)
    for z_side in (-1, 1):
        for i in range(5):
            y = .135 + i * .062
            z = z_side * .137
            P('', 'Board', 'wood_light').box((-.0125, y, z), (.197 + rnd.random() * .012, .026, .009), bevel=.003, rot=rot_z((rnd.random() - .5) * .05))
            for x in (-.100, .075):
                P('', 'Nail', 'steel_dark').sphere((x, y, z + z_side * .0055), .0032, (1, 1, .6), 6, 4)
        P('', 'Brace', 'wood_mid').tube([(-.100, .12, z_side * .147), (.075, .385, z_side * .147)], .0060, .0052, 8)
        for q in ((-.100, .12), (.075, .385)):
            P('', 'Brace_Nail', 'brass').sphere((q[0], q[1], z_side * .153), .0062, (1, 1, .6), 8, 6)
    for i in range(4):
        P('', 'Back_Board', 'wood_light').box((.086, .16 + i * .068, 0), (.009, .024, .245), bevel=.003)

    # telescoping upper frame: thin inner posts, inner boards, deck, battlements
    for x in (-.100, .075):
        for z in (-.126, .126):
            P('Upper', 'Inner_Post', 'wood').tube([(x, .15, z), (x, .665, z)], .0088, .0088, 10)
            P('Upper', 'Cap', 'brass').sphere((x, .677, z), .0145, (1, 1, 1), 12, 8)
            ring(P('Upper', 'Binding', 'rope'), (x, .555, z), .0102, .0026, 'x_flat', 14, 5)
    for z_side in (-1, 1):
        for y in (.295, .345, .395, .445, .497, .547):
            P('Upper', 'Inner_Board', 'wood_light').box((-.0125, y, z_side * .117), (.185, .022, .007), bevel=.0025)
    for y in (.295, .345, .395, .445, .497, .547):
        P('Upper', 'Inner_Back', 'wood_light').box((.070, y, 0), (.007, .022, .22), bevel=.0025)
    for i in range(5):
        z = -.12 + i * .06
        P('Upper', 'Deck_Plank', 'wood').box((-.010, .589, z), (.205, .022, .056), bevel=.004)
    for z in (-.128, .128):
        P('Upper', 'Deck_Beam', 'wood_dark').box((-.010, .575, z), (.215, .026, .016), bevel=.004)
        for i in range(4):
            x = -.070 + i * .042
            P('Upper', 'Merlon', 'wood_light').box((x, .626, z), (.026, .050 if i % 2 == 0 else .034, .010), bevel=.006)
    for i in (0, 4):
        z = -.092 + i * .046
        P('Upper', 'Merlon', 'wood_light').box((.090, .626, z), (.010, .050 if i % 2 == 0 else .034, .028), bevel=.006)

    # stairs: nine wide treads with grip strips, each its own group
    a, b = (-.435, .105, 0), (-.112, .580, 0)
    for i in range(9):
        t = (i + .35) / 9.0
        x, y = a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t
        g = 'Step%d' % i
        P(g, 'Tread', 'wood').box((x, y + .008, 0), (.046, .012, .232), bevel=.004)
        P(g, 'Grip', 'coir').box((x - .012, y + .0155, 0), (.009, .0045, .18), bevel=.0015)
        for z in (-.098, .098):
            P(g, 'Stud', 'brass').sphere((x + .008, y + .0145, z), .0036, (1, .55, 1), 6, 4)
    for z in (-.112, .112):
        P('Stringer', 'Beam', 'wood_mid').box((.5, 0, z), (1.0, .030, .016), bevel=.004)
    # handrail posts (one group per station, both sides) and unit-length rope spans
    for k, t in enumerate((.04, .36, .68)):
        x, y = a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t
        for z in (-.126, .126):
            P('Rail%d' % k, 'Post', 'wood_mid').tube([(x, y - .02, z), (x, y + .092, z)], .0060, .0052, 8)
            P('Rail%d' % k, 'Knob', 'brass').sphere((x, y + .099, z), .0085, (1, 1, 1), 10, 7)
    for k in range(3):
        for z in (-.125, .125):
            P('Rope%d' % k, 'Span', 'rope').tube([(j / 8, -.016 * math.sin(math.pi * j / 8), z) for j in range(9)], .0032, .0032, 6)

    # push handle at the foot end, with leather grips
    for z in (-.10, .10):
        P('Handle', 'Arm', 'steel_dark').tube([(-.455, .085, z), (-.490, .150, z)], .0055, .0055, 8)
    P('Handle', 'Bar', 'steel_dark').tube([(-.490, .150, -.115), (-.490, .150, .115)], .0055, .0055, 8)
    for z in (-.10, .10):
        P('Handle', 'Grip', 'coir').tube([(-.490, .150, z - .022), (-.490, .150, z + .022)], .0095, .0095, 10)
    # coiled rope hung on the outer side (call-home toggle)
    for k in range(4):
        ring(P('Coil', 'Rope', 'rope'), (-.012 + k * .002, .30 - k * .006, .156 + k * .005), .032 - k * .002, .0042, 'z', 18, 6)
    # tiny brass bell under the deck
    P('Bell', 'Body', 'brass').lathe([(0, .024), (.008, .022), (.012, .010), (.017, 0), (.0, .001)], (-.105, .520, -.163), 14)
    P('Bell', 'Loop', 'steel_dark').tube([(-.105, .544, -.163), (-.105, .566, -.140)], .0018, .0018, 5)
    # pennant on the far corner post
    P('Pennant', 'Pole', 'steel_dark').tube([(.075, .66, .126), (.075, .80, .126)], .0035, .0028, 8)
    P('Pennant', 'Knob', 'brass').sphere((.075, .805, .126), .0062, (1, 1, 1), 8, 6)
    fl = P('Pennant', 'Cloth', 'flag_red')
    fl.sheet([[(.075 - .085 * u, .748 + .046 * (1 - u) * v + .023 * u, .126 + .011 * math.sin(u * 6) * u) for v in (0, .5, 1)] for u in [i / 8 for i in range(9)]])
    for key, part in parts.items():
        if part is fl:
            done(part, double=True, split=0)
        else:
            done(part)
    sc.export('MouseTower.fbx')
    bpy.ops.wm.save_as_mainfile(filepath=str(ROOT_DIR / 'tools/passenger/MouseKit_Tower.blend'))


# ------------------------------------------------------------------------------------------------ toilet booth
def build_toilet():
    """local frame: origin on the floor at the middle of the back wall, +z = towards the room. 0.36 wide, 0.25 deep, ridge at 0.40."""
    sc = Scene('Mouse_Toilet_Parts')
    wall = Part(sc, 'WC_Boards', 'wood_light')
    trim = Part(sc, 'WC_Trim', 'wood_mid')
    dark = Part(sc, 'WC_Base', 'wood_dark')
    roof = Part(sc, 'WC_Roof', 'roof_red')
    brass = Part(sc, 'WC_Brass', 'brass')
    cer = Part(sc, 'WC_Ceramic', 'ceramic')
    chips = Part(sc, 'WC_Shavings', 'shavings')
    curtain = Part(sc, 'Curtain|WC_Curtain', 'cloth_blue')
    stripe = Part(sc, 'Curtain|WC_Curtain_Stripe', 'cream')
    water = Part(sc, 'WC_Water', 'water')
    mat = Part(sc, 'WC_Mat', 'coir')
    cx = -.045                    # booth centre; the wash stand sits to its right
    W, D, H = .23, .20, .27
    dark.box((cx, .008, D * .5 + .005), (W + .03, .016, D + .03), bevel=.004)
    # board walls: back and two sides made of separate vertical planks
    for i in range(6):
        x = cx - W * .5 + W / 6 * (i + .5)
        wall.box((x, H * .5 + .012, .008), (W / 6 - .003, H, .012), bevel=.0025)
    for sx in (-1, 1):
        for i in range(5):
            z = .012 + (D - .012) / 5 * (i + .5)
            wall.box((cx + sx * (W * .5 - .006), H * .5 + .012, z), (.012, H - (.004 if i % 2 else 0), (D - .012) / 5 - .003), bevel=.0025)
        trim.box((cx + sx * (W * .5), H * .5 + .014, D), (.018, H + .006, .018), bevel=.004)
        trim.box((cx + sx * (W * .5), H * .5 + .014, .008), (.016, H, .016), bevel=.004)
    # front: lintel board with a signboard, arched door opening framed by small blocks
    trim.box((cx, H - .006, D), (W + .02, .056, .012), bevel=.004)
    for sx in (-1, 1):
        wall.box((cx + sx * (W * .5 - .028), .125, D), (.038, .222, .010), bevel=.003)
    arch = arch_loop(.145, .235, .016, 2, 16)
    trim.tube([(cx + x, y, D + .008) for x, y in arch], .0068, .0068, 8)
    sign = Part(sc, 'WC_Sign', 'plate_blank')
    sign.box((cx, H + .002, D + .011), (.105, .040, .008), bevel=.006)
    for sx in (-1, 1):
        brass.sphere((cx + sx * .043, H + .002, D + .017), .0033, (1, 1, .6), 6, 4)
    # gable roof of overlapping shingles, ridge beam, crescent-moon vent on the gable
    gx = W * .5 + .028
    rise = .095
    for sx in (-1, 1):
        ang = -sx * math.atan2(rise, gx)
        length = math.hypot(gx, rise)
        for row in range(5):
            t = (row + .5) / 5
            x = cx + sx * gx * (1 - t)
            y = H + .020 + rise * t + row * .0004
            for k in range(5):
                z = -.004 + (D + .040) / 5 * (k + .5) + (.006 if row % 2 else 0)
                roof.box((x, y, z), (length / 5 + .012, .008, (D + .040) / 5 - .003), bevel=.0025, rot=rot_z(ang))
    trim.tube([(cx, H + .022 + rise, -.012), (cx, H + .022 + rise, D + .046)], .0085, .0085, 8)
    brass.sphere((cx, H + .030 + rise, D + .046), .010, (1, 1, 1), 10, 7)
    gable = Part(sc, 'WC_Gable', 'wood_light')
    for z in (.008, D - .004):
        gable.solid_xy([(cx - W * .5, H + .012), (cx + W * .5, H + .012), (cx, H + .012 + rise * .90)], z, z + .008)
    moon = Part(sc, 'WC_Moon', 'dark')
    for i in range(31):
        a = math.radians(70 + i * 7.33)
        moon.sphere((cx + .017 * math.cos(a), H + .064 + .017 * math.sin(a), D + .0045), .0018 + .0042 * math.sin(math.pi * i / 30), (1, 1, .35), 8, 5)
    # half-drawn striped curtain on a brass rod
    brass.tube([(cx - .078, .228, D - .006), (cx + .078, .228, D - .006)], .0028, .0028, 8)
    def cloth_x(u, v):
        return cx - .074 + .070 * u * (1 - .35 * math.sin(math.pi * v) * (1 - v * .3))
    for target, v0, v1, dz in ((curtain, 0.0, 1.0, 0.0), (stripe, .16, .24, .0012), (stripe, .30, .34, .0012)):
        target.sheet([[(cloth_x(i / 14, v), .224 - (1 - v) * .178, D - .006 + .007 * math.sin(i * 2.2) + dz) for v in [v0 + (v1 - v0) * j / 6 for j in range(7)]] for i in range(15)])
        ring_part = brass
    for i in range(5):
        rp = Part(sc, 'Ring%d|WC_Ring' % i, 'brass')
        ring(rp, (cx - .068 + i * .017, .228, D - .006), .0055, .0012, 'z', 12, 4)
        done(rp)
    # inside: litter tray full of shavings, a little scoop, paper roll on a holder
    tray_c = (cx + .012, .016, .095)
    for dx, dz, sx, sz in ((0, -.058, .150, .010), (0, .058, .150, .010), (-.072, 0, .010, .125), (.072, 0, .010, .125)):
        cer.box((tray_c[0] + dx, .034, tray_c[2] + dz), (sx, .036, sz), bevel=.004)
    cer.box((tray_c[0], .019, tray_c[2]), (.14, .008, .11), bevel=.002)
    rnd = random.Random(9)
    for k in range(190):
        a = rnd.random() * TAU
        x = tray_c[0] + (rnd.random() - .5) * .13
        z = tray_c[2] + (rnd.random() - .5) * .10
        y = .027 + rnd.random() * .018
        chips.box((x, y, z), (.008 + rnd.random() * .012, .0022, .004 + rnd.random() * .005), rot=rot_x((rnd.random() - .5) * 1.1) if k % 2 else rot_z((rnd.random() - .5) * 1.1))
    for k in range(22):                       # a few shavings that escaped onto the base and floor
        chips.box((cx - .02 + (rnd.random() - .5) * .22, .0175 if k < 12 else .0015, D + (-.02 + rnd.random() * .025 if k < 12 else .03 + rnd.random() * .05)), (.011, .0018, .005), rot=None)
    hx = cx + W * .5 - .020
    brass.tube([(hx, .128, .135), (hx - .030, .128, .135)], .0025, .0025, 6)
    roll = Part(sc, 'Roll|WC_Roll', 'paper')
    roll.tube([(hx - .028, .128, .135), (hx - .006, .128, .135)], .017, .017, 16)
    for k in range(3):
        a = TAU * k / 3
        roll.box((hx - .0285, .128 + .009 * math.cos(a), .135 + .009 * math.sin(a)), (.0015, .004, .004))
    done(roll)
    paper = Part(sc, 'Sheet|WC_Sheet', 'paper')
    paper.sheet([[(hx - .028 + .022 * i, .128 - .052 * j / 5, .152 + .003 * math.sin(j * 1.4)) for j in range(6)] for i in (0, 1)])
    # wash stand outside: stool, basin with water, soap, towel on a peg, brass tap tank on the wall
    sx0 = cx + W * .5 + .062
    for dx in (-.026, .026):
        for dz in (-.022, .022):
            trim.tube([(sx0 + dx * 1.2, 0, .055 + dz * 1.2), (sx0 + dx, .082, .055 + dz)], .0055, .0048, 8)
    dark.box((sx0, .087, .055), (.074, .012, .066), bevel=.004)
    cer.lathe([(0, .0), (.022, .001), (.034, .014), (.037, .027), (.033, .027), (.029, .015), (.0, .008)], (sx0, .093, .055), 24, cap_open=True)
    water.lathe([(0, .0), (.0305, .0005)], (sx0, .113, .055), 24, cap_open=True)
    soap = Part(sc, 'WC_Soap', 'soap')
    soap.box((sx0 + .018, .099, .082), (.022, .011, .015), bevel=.005)
    brass.box((sx0, .205, .016), (.046, .062, .026), bevel=.008)
    brass.tube([(sx0, .180, .028), (sx0, .174, .047), (sx0, .160, .049)], .0036, .0036, 8)
    brass.sphere((sx0, .243, .016), .008, (1, .7, 1), 8, 6)
    stream = Part(sc, 'Stream|WC_Water_Stream', 'water')
    stream.tube([(sx0, .158, .049), (sx0, .136, .050), (sx0, .113, .051)], .0022, .0034, 8)
    stream.sphere((sx0, .1145, .051), .007, (1, .22, 1), 10, 5)
    done(stream)
    brass.tube([(sx0 + .048, .16, .004), (sx0 + .048, .16, .026)], .0028, .0028, 6)
    towel = Part(sc, 'WC_Towel', 'cloth_linen')
    towel.sheet([[(sx0 + .036 + .026 * i / 4, .160 - .072 * j / 6, .024 + .004 * math.sin(i * 1.9) * j / 6) for j in range(7)] for i in range(5)])
    # doormat with stripes
    mat.box((cx, .0035, D + .052), (.115, .007, .055), bevel=.0025)
    stripes = Part(sc, 'WC_Mat_Stripe', 'stripe')
    for z in (D + .036, D + .068):
        stripes.box((cx, .0075, z), (.100, .0016, .005))
    for p in (wall, trim, dark, roof, brass, cer, chips, mat, sign, gable, soap, stripes):
        done(p)
    done(paper, double=True, split=0)
    done(moon)
    done(water, double=True, split=0)
    for p in (curtain, stripe, towel):
        done(p, double=True, split=0)
    sc.export('MouseToilet.fbx')
    bpy.ops.wm.save_as_mainfile(filepath=str(ROOT_DIR / 'tools/passenger/MouseKit_Toilet.blend'))


# ------------------------------------------------------------------------------------------------ door trim
def build_door_trim():
    """added to the mouse door (door local frame: opening centred at x 0, +z into the room): studs round the arch, a hanging lantern, a boot scraper."""
    sc = Scene('Mouse_Door_Trim_Parts')
    brass = Part(sc, 'Trim_Brass', 'brass')
    iron = None
    path = arch_loop(.232, .296, 0.0, 4, 18)
    for i, (x, y) in enumerate(path):
        if y > .05 and abs(x) > .03:
            brass.sphere((x, y, .0235), .0042, (1, 1, .6), 8, 5)
    lx, ly = .185, .205
    # a little standing lamp post beside the doormat
    brass_door, iron_door = brass, iron
    brass = Part(sc, 'Lamp|Brass', 'brass')
    iron = Part(sc, 'Lamp|Iron', 'steel_dark')
    glow = Part(sc, 'Lamp|Glow', 'lamp_glow')
    iron.lathe([(0, .0), (.024, .001), (.022, .007), (.008, .014), (0, .015)], (lx, 0, .030), 12)
    iron.tube([(lx, .006, .030), (lx, ly - .028, .030)], .0046, .0036, 8)
    brass.sphere((lx, .090, .030), .0064, (1, .8, 1), 8, 6)
    iron.lathe([(0, .050), (.012, .045), (.026, .034), (.022, .031), (0, .031)], (lx, ly, .030), 6)
    glow.lathe([(0, -.020), (.015, -.019), (.019, .004), (.016, .030), (0, .031)], (lx, ly, .030), 6)
    iron.lathe([(0, -.030), (.017, -.027), (.017, -.020), (0, -.019)], (lx, ly, .030), 6)
    for k in range(6):
        a = TAU * k / 6
        iron.tube([(lx + .0165 * math.cos(a), ly - .021, .030 + .0165 * math.sin(a)), (lx + .0205 * math.cos(a), ly + .004, .030 + .0205 * math.sin(a)),
                   (lx + .018 * math.cos(a), ly + .032, .030 + .018 * math.sin(a))], .0016, .0016, 5)
    brass.sphere((lx, ly + .056, .030), .0055, (1, 1, 1), 8, 6)
    # on the leaf (re-parented to the hinge in Unity): plank grooves, nail studs and a brass paw
    studs = Part(sc, 'Leaf_Studs', 'brass')
    lines = Part(sc, 'Leaf_Lines', 'wood_dark')
    for x in (-.024, .024):
        lines.box((x, .066, .0308), (.0022, .074, .0014))
        lines.box((x, .156, .0308), (.0022, .054, .0014))
    for x in (-.060, .060):
        for y in (.037, .095, .136):
            studs.sphere((x, y, .0312), .0036, (1, 1, .6), 8, 5)
    studs.sphere((0, .205, .0316), .0125, (1.0, .85, .22), 12, 7)
    for dx, dy in ((-.018, .017), (-.0065, .025), (.0065, .025), (.018, .017)):
        studs.sphere((dx, .203 + dy, .0314), .0052, (1, 1.15, .35), 8, 6)
    for p in (brass_door, brass, iron, glow, studs, lines):
        done(p, split=35)
    sc.export('MouseDoorTrim.fbx')


# ------------------------------------------------------------------------------------------------ gnaw marks
def build_gnaw():
    """bites along the lower edge of a panel: local x along the edge, y = 0 on the edge, +z out of the panel. Floor crumbs are a second root offset in Unity."""
    sc = Scene('Mouse_Gnaw_Parts')
    primer = Part(sc, 'Gnaw_Primer', 'primer')
    core = Part(sc, 'Gnaw_Core', 'wood_raw')
    scratch = Part(sc, 'Gnaw_Scratch', 'primer')
    rnd = random.Random(17)

    def bite(part, x, w, h, z):
        pts = [(x - w, -.002)]
        for i in range(0, 13):
            a = math.pi * (1 - i / 12)
            j = 1.0 + (.05 if i % 2 else -.02) + (rnd.random() - .5) * .04
            pts.append((x + math.cos(a) * w * (1 + (j - 1) * .4), max(0, math.sin(a)) * h * j))
        pts.append((x + w, -.002))
        # fan of triangles keeps the ragged outline
        c = part.bm.verts.new((x, -.002, z))
        vs = [part.bm.verts.new((px, py, z)) for px, py in pts]
        for p, q in zip(vs, vs[1:]):
            part.bm.faces.new((c, p, q))

    for x, w, h in ((-.047, .011, .011), (-.026, .014, .017), (-.003, .012, .013), (.019, .015, .020), (.042, .010, .010)):
        bite(primer, x, w * 1.12, h * 1.17, .0004)
        bite(core, x, w, h, .0009)
    for k in range(7):                         # paired incisor scratches fanning above the bites
        x = -.05 + k * .0165 + rnd.random() * .004
        y = .020 + rnd.random() * .008
        lean = (rnd.random() - .5) * .5
        for dx in (-.0017, .0017):
            scratch.tube([(x + dx, y, .0005), (x + dx + lean * .006, y + .006, .0006), (x + dx + lean * .012, y + .011, .0005)], .00065, .0002, 4)
    done(primer, double=True, split=0)
    done(core, double=True, split=0)
    done(scratch)
    sc.export('MouseGnaw.fbx')


# ------------------------------------------------------------------------------------------------ flags
def build_flags():
    """same footprint as before: wooden block holder, two turned poles, rippled cloth pennant (red) and banner (green) with stitched cream hems.
    Groups Red| and Green| pivot at the foot of their pole."""
    sc = Scene('Mouse_Flags_Parts')
    PH = .26
    base = Part(sc, 'Flag_Base', 'wood_dark')
    base.box((0, .011, 0), (.098, .022, .046), bevel=.008)
    done(base)

    def wave(u, v):
        return .015 * math.sin(u * 7.0 + v * 1.4) * u

    L, H = .12, .082
    tri = lambda u, v: (-.0215 + L * u, PH - .012 - H + H * (v * (1 - u * .94) + u * .47) - .010 * u * u, wave(u, v))
    L2, H2 = .104, .070

    def banner(u, v):
        notch = .020 * max(0, 1 - abs(v - .5) * 2.4) if u > .999 else 0           # swallow tail
        return (.0305 + L2 * u - notch, PH - .180 + H2 * v - .012 * u * u + .003 * math.sin(u * 9) * u, wave(u, v + .6))

    for group, sx, fn, mat in (('Red', -1, tri, 'flag_red'), ('Green', 1, banner, 'flag_green')):
        pole = Part(sc, group + '|Pole', 'wood_mid')
        brass = Part(sc, group + '|Knob', 'brass')
        pole.tube([(sx * .026, .02, 0), (sx * .027, PH * .5, 0), (sx * .026, PH, 0)], .0042, .0033, 10)
        brass.sphere((sx * .026, PH + .006, 0), .0066, (1, 1.15, 1), 10, 7)
        ring(brass, (sx * .026, .026, 0), .0062, .0018, 'x_flat', 14, 5)
        cloth = Part(sc, group + '|Cloth', mat)
        cloth.sheet([[fn(i / 14, j / 6) for j in range(7)] for i in range(15)])
        hem = Part(sc, group + '|Hem', 'flag_white')
        for v in (.0, 1.0):
            hem.tube([fn(i / 14, v) for i in range(15)], .0017, .0012, 5)
        if group == 'Green':
            for i in range(1, 13, 2):                                               # stitches
                for v in (.17, .83):
                    p, q = fn(i / 14, v), fn((i + .8) / 14, v)
                    for off in (-.0012, .0012):
                        hem.tube([(p[0], p[1], p[2] + off), (q[0], q[1], q[2] + off)], .0006, .0006, 4)
        done(pole)
        done(brass)
        done(cloth, double=True, split=0)
        done(hem)
    sc.export('MouseFlags.fbx')


build_tower()
build_toilet()
build_door_trim()
build_gnaw()
build_flags()
print('MOUSEKIT_OK')
