"""Car 2 tail tea-stall props, one hand-modelled FBX per object (counter, display case, bento box, urn, fridge, bottle, shelves, tin, jar, cup,
small counter items, souvenirs, pendant, sign, luggage rack, running wheel). Objects are named '<Label>__<materialKey>'; Unity maps the key to a material.
Frame of every model (Unity frame): x toward the aisle, y up, z along the car; origin on the footprint centre at the base of the object (see each function).
Run: blender --background --python tools/passenger/build_counter_props.py
"""
import math
import random
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import bpy  # noqa: E402
from build_mouse_props import Scene, Part, arch_loop, T, OUT_DIR as _MOUSE_OUT, ROOT_DIR  # noqa: E402

OUT = ROOT_DIR / 'Assets/Models/Cab/Counter'
OUT.mkdir(parents=True, exist_ok=True)


def new(name):
    return Scene(name)


def P(sc, label, mat, parent=None, **kw):
    return Part(sc, label + '__' + mat, mat, parent=parent, **kw)


def done(sc, fname):
    bpy.ops.object.select_all(action='SELECT')
    bpy.context.view_layer.objects.active = sc.root
    bpy.ops.export_scene.fbx(filepath=str(OUT / fname), use_selection=True, axis_forward='-Z', axis_up='Y', apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True, object_types={'EMPTY', 'MESH'},
                             mesh_smooth_type='FACE', path_mode='COPY', embed_textures=False, use_mesh_modifiers=True)


def circle(c, r, plane='xz', n=20, a0=0.0, a1=2 * math.pi):
    pts = []
    for i in range(n + 1):
        a = a0 + (a1 - a0) * i / n
        if plane == 'xz':
            pts.append((c[0] + r * math.cos(a), c[1], c[2] + r * math.sin(a)))
        elif plane == 'xy':
            pts.append((c[0] + r * math.cos(a), c[1] + r * math.sin(a), c[2]))
        else:
            pts.append((c[0], c[1] + r * math.cos(a), c[2] + r * math.sin(a)))
    return pts


def bevbox(p, c, size, b=.003):
    p.box(c, size, bevel=b)


# ---------------------------------------------------------------------------------------------------------------- counter
def counter():
    sc = new('Counter_Parts')
    H, TT, CD, CL = 1.05, .04, .50, 1.10
    X0, X1, Z0, Z1 = -CD / 2, CD / 2, -CL / 2, CL / 2
    w = P(sc, 'Counter_Carcass', 'wood')
    w.box((X0 + .015, (H - TT) / 2, 0), (.03, H - TT, CL))                                   # back slab
    w.box((0, (.67 + H - TT) / 2, 0), (CD, H - TT - .67, CL - .06))                          # drawer block
    for z in (Z0 + .015, Z1 - .015):
        w.box((0, .33, z), (CD, .66, .03))                                                  # end panels
    w.box((0, .08, 0), (CD, .02, CL - .06))                                                 # cavity floor
    w.box((0, .66, 0), (CD, .02, CL - .06))                                                 # cavity roof
    w.finish(split=35)
    mid = P(sc, 'Counter_Frame', 'wood_mid')
    for i in range(5):                                                                      # front stiles with chamfers
        z = Z0 + .02 + i * (CL - .04) / 4
        bevbox(mid, (X1 + .004, .56, z), (.014, .88, .036), .0035)
    bevbox(mid, (X1 + .004, .66, 0), (.014, .036, CL - .02), .0035)                         # mid rail
    bevbox(mid, (X1 + .004, .12, 0), (.014, .036, CL - .02), .0035)                         # low rail
    bevbox(mid, (X1 + .004, 1.00, 0), (.014, .032, CL - .02), .0035)                        # top rail under the overhang
    for z in (Z0, Z1):                                                                      # raised moulding frames on the end panels
        s = 1 if z > 0 else -1
        for (cy, ch, cz, cw) in ((.64, .018, 0, CD - .09), (.06, .018, 0, CD - .09)):
            pass
        bevbox(mid, (0, .33, z + s * .004), (CD - .10, .50, .008), .0025)
    mid.finish(split=35)
    lt = P(sc, 'Counter_Drawer_Fronts', 'wood_light')
    for i in range(4):
        z = Z0 + .02 + (i + .5) * (CL - .04) / 4
        wd = (CL - .04) / 4 - .03
        bevbox(lt, (X1 + .003, .85, z), (.011, .17, wd), .004)                                # drawer front
        bevbox(lt, (X1 + .0085, .85, z), (.003, .125, wd - .045), .0015)                      # raised centre panel
    lt.finish(split=35)
    dk = P(sc, 'Counter_Top_Plinth', 'wood_dark')
    dk.box((0, .04, 0), (CD + .03, .08, CL + .03), bevel=.004)                              # dark plinth, slightly proud
    dk.box((.012, H - TT / 2, 0), (CD + .06, TT, CL + .06), bevel=.012)                     # 4 cm top with a softened edge
    dk.box((X1 + .045, H - TT - .012, 0), (.02, .02, CL + .02), bevel=.004)                 # cove moulding under the overhang
    dk.finish(split=50)
    wr = P(sc, 'Counter_Wear', 'wood_light')
    wr.box((X1 + .03, H + .0008, 0), (.015, .0016, CL + .02))
    wr.finish(split=60)
    br = P(sc, 'Counter_Hardware', 'brass')
    for i in range(4):
        z = Z0 + .02 + (i + .5) * (CL - .04) / 4
        br.lathe([(0, 0), (.011, 0), (.011, .002), (.006, .004), (.0055, .009), (.0105, .0125), (.012, .0185), (.0085, .0235), (0, .025)], (X1 + .0085, .85, z), 14,
                 xf=lambda x, y, z2: (y, x, z2))                                            # turned knob pointing out (+x)
        br.box((X1 + .0125, .80, z), (.003, .013, .008), bevel=.0008)                       # little finger-pull plate below each drawer
    br.finish(split=60)
    cr = P(sc, 'Counter_Curtain_Rod', 'metal_dark')
    cz0, cz1 = Z0 + .22, Z1 - .03
    cr.tube([(X1 + .03, .635, cz0 - .02), (X1 + .03, .635, cz1 + .02)], .006, .006, 8)
    for z in (cz0 - .03, cz1 + .03):
        cr.sphere((X1 + .03, .635, z), .011, (1, 1, 1), 10, 6)
    for z in (cz0 + .1, (cz0 + cz1) / 2, cz1 - .1):
        cr.box((X1 + .015, .645, z), (.03, .008, .012), bevel=.002)                         # rod brackets
    cr.finish(split=60)
    nr = 12
    for i in range(nr):
        z = cz0 + (i + .5) * (cz1 - cz0) / nr
        rg = P(sc, 'Ring%d|Counter_Ring' % i, 'metal_dark')
        rg.tube(circle((X1 + .03, .635, z), .011, 'xy', 10), .0016, .0016, 4)               # curtain rings
        rg.finish(split=60)
    cu = P(sc, 'Counter_Curtain', 'cloth')
    n = 11
    rows = 9
    for i in range(n):
        za = cz0 + i * (cz1 - cz0) / n
        zb = cz0 + (i + 1) * (cz1 - cz0) / n
        grid = []
        for r in range(rows):
            t = r / (rows - 1)
            y = .625 - t * .495
            row = []
            for c in range(5):
                u = c / 4
                z = za + (zb - za) * u
                fold = .014 * math.sin(math.pi * u) * (1 if i % 2 == 0 else .35) * (1 - .35 * t)
                row.append((X1 + .028 + fold + .004 * math.sin(r * .9 + i), y + (.006 if (i % 3 == 1 and r == rows - 1) else 0), z))
            grid.append(row)
        cu.sheet(grid)
    cu.finish(double=True, split=0)
    hm = P(sc, 'Counter_Curtain_Hem', 'cloth')
    for i in range(n):
        za = cz0 + i * (cz1 - cz0) / n
        zb = cz0 + (i + 1) * (cz1 - cz0) / n
        bulge = .016 if i % 2 == 0 else .004
        hm.tube([(X1 + .026 + bulge, .125 + (i % 3) * .004, za + .002), (X1 + .03, .128 + (i % 3) * .004, (za + zb) / 2), (X1 + .026 + bulge, .125 + (i % 3) * .004, zb - .002)], .0072, .0072, 8)
    hm.finish(split=0)
    done(sc, 'Counter.fbx')


# ---------------------------------------------------------------------------------------------------------------- display case
def display_case():
    sc = new('Display_Case_Parts')
    W, L, HH = .35, .70, .30
    f = P(sc, 'Case_Frame', 'wood_mid')
    f.box((0, .014, 0), (W, .028, L), bevel=.004)                                            # base
    f.box((0, .031, 0), (W - .02, .006, L - .02), bevel=.002)                               # step above the base
    for sx in (-1, 1):
        for sz in (-1, 1):
            f.box((sx * (W / 2 - .011), HH / 2 + .014, sz * (L / 2 - .011)), (.022, HH, .022), bevel=.004)   # posts
    for sx in (-1, 1):
        f.box((sx * (W / 2 - .011), HH + .014, 0), (.022, .02, L), bevel=.004)               # top rails along z
    for sz in (-1, 1):
        f.box((0, HH + .014, sz * (L / 2 - .011)), (W, .02, .022), bevel=.004)               # top rails along x
    for sx in (-1, 1):
        f.box((sx * (W / 2 - .011), .15 + .014, 0), (.014, .012, L - .03), bevel=.002)       # shelf rails
    f.finish(split=35)
    cp = P(sc, 'Case_Cornice', 'wood_dark')
    cp.box((0, HH + .028, 0), (W + .014, .014, L + .014), bevel=.004)                      # dark cornice cap: it sits right under the pendants, pale oak glared
    cp.finish(split=35)
    sh = P(sc, 'Case_Shelf', 'wood_light')
    sh.box((0, .174, 0), (W - .03, .008, L - .06), bevel=.002)
    sh.box((W / 2 - .018, .182, 0), (.006, .014, L - .06), bevel=.0015)                    # fiddle lip so boxes do not slide off
    sh.finish(split=35)
    g = P(sc, 'Case_Glass', 'glass')
    g.box((W / 2 - .002, .155 + .014, 0), (.004, .262, L - .026))
    g.box((-W / 2 + .002, .155 + .014, 0), (.004, .262, L - .026))
    for sz in (-1, 1):
        g.box((0, .155 + .014, sz * (L / 2 - .002)), (W - .026, .262, .004))
    g.box((0, HH + .008, 0), (W - .026, .004, L - .026))
    g.finish(split=0)
    b = P(sc, 'Case_Brass', 'brass')
    for sx in (-1, 1):
        for sz in (-1, 1):
            b.box((sx * (W / 2 - .0), .03, sz * (L / 2 - .0)), (.026, .026, .026), bevel=.004)   # corner shoes
    for sz in (-.1, .1):
        b.sphere((W / 2 + .004, .15, sz), .008, (1, 1, 1), 10, 6)                               # sliding-door pulls on the aisle side
    for sx in (-1, 1):
        for sz in (-1, 1):
            b.box((sx * .12, .168, sz * (L / 2 - .05)), (.014, .012, .008))                      # shelf pins
    b.finish(split=60)
    for k, mat in enumerate(('price_strip',)):
        s = P(sc, 'Case_Price_Strip', 'paper')
        s.box((W / 2 - .006, .192, 0), (.003, .012, L - .1))                                  # blank card strip on the lip
        s.finish(split=60)
    done(sc, 'DisplayCase.fbx')


# ---------------------------------------------------------------------------------------------------------------- bento
def bento():
    sc = new('Bento_Parts')
    LX, LZ, HT = .20, .13, .04
    t = P(sc, 'Bento_Tray', 'bento_wood')
    t.box((0, .004, 0), (LX, .008, LZ), bevel=.003)
    for sx in (-1, 1):
        t.box((sx * (LX / 2 - .005), HT / 2, 0), (.010, HT, LZ), bevel=.002)
    for sz in (-1, 1):
        t.box((0, HT / 2, sz * (LZ / 2 - .005)), (LX - .02, HT, .010), bevel=.002)
    t.box((0, HT / 2 - .002, 0), (.004, HT - .006, LZ - .02))                               # divider
    t.box((.035, HT / 2 - .002, -.02), (LX / 2 - .045, HT - .006, .004))
    t.finish(split=45)
    r = P(sc, 'Bento_Rice', 'bento_rice')                                                    # left compartment: rice mound
    rnd = random.Random(3)
    for k in range(34):
        x = -.098 + rnd.random() * .09
        z = -.052 + rnd.random() * .104
        r.sphere((x, .016 + rnd.random() * .008, z), .0085, (1.1, .75, 1.1), 7, 5)
    r.finish(split=0)
    e = P(sc, 'Bento_Egg', 'bento_egg')
    e.box((.04, .024, .035), (.048, .014, .030), bevel=.004)
    e.box((.052, .031, .035), (.020, .005, .022), bevel=.002)
    e.finish(split=40)
    fs = P(sc, 'Bento_Fish', 'bento_fish')
    fs.box((.04, .022, -.04), (.056, .012, .030), bevel=.004)
    for i in range(5):
        fs.box((.04 - .02 + i * .01, .0295, -.04), (.002, .003, .028))
    fs.finish(split=40)
    gr = P(sc, 'Bento_Greens', 'bento_green')
    for k in range(8):
        gr.sphere((.075 + (k % 3) * .006, .018 + .004 * (k % 2), .018 + k * .004 - .02), .007, (1.3, .7, .9), 7, 5)
    gr.finish(split=0)
    pl = P(sc, 'Bento_Plum', 'bento_plum')
    pl.sphere((-.05, .027, 0), .0075, (1, .6, 1), 8, 5)
    pl.finish(split=0)
    w = P(sc, 'Bento_Wrap', 'wrap')
    w.box((0, HT / 2 + .001, 0), (.0, 0, 0)) if False else None
    w.box((.0, HT + .002, 0), (LX + .006, .004, .034), bevel=.001)                         # cloth band over the lid line
    w.box((0, HT / 2, LZ / 2 + .0015), (.036, HT + .004, .003)) if False else None
    for sz in (-1, 1):
        w.box((0, HT / 2, sz * (LZ / 2 + .0015)), (.036, HT, .003))
    for sx in (-1, 1):
        w.box((sx * (LX / 2 + .0015), HT / 2, 0), (.003, HT, .036))
    w.finish(split=30)
    lb = P(sc, 'Bento_Label', 'paper')
    lb.box((.0, HT + .0045, .0), (.045, .001, .018))
    lb.finish(split=60)
    ch = P(sc, 'Bento_Chopsticks', 'wood_light')
    for k in (-1, 1):
        ch.tube([(-.08, HT + .006, .045 + k * .003), (.09, HT + .006, .046 + k * .004)], .0024, .0016, 4)
    ch.finish(split=60)
    done(sc, 'BentoBox.fbx')


# ---------------------------------------------------------------------------------------------------------------- urn
def urn():
    sc = new('Urn_Parts')
    s = P(sc, 'Urn_Body', 'steel')
    prof = [(0, .04), (.118, .04), (.128, .048), (.140, .06), (.1425, .10), (.1425, .11), (.140, .115), (.140, .395), (.1425, .40), (.1425, .41),
            (.140, .42), (.136, .45), (.122, .475), (.105, .488), (.085, .495), (.07, .498), (0, .5)]
    s.lathe(prof, (0, 0, 0), 32)
    s.finish(split=65)
    d = P(sc, 'Urn_Dark', 'metal_dark')
    d.lathe([(0, 0), (.125, 0), (.125, .036), (.11, .04), (0, .04)], (0, 0, 0), 32)                                    # plinth
    for k in range(4):
        a = k * math.pi / 2 + math.pi / 4
        d.lathe([(0, 0), (.018, 0), (.016, .012), (0, .012)], (.10 * math.cos(a), 0, .10 * math.sin(a)), 8)
    d.lathe([(.1425, .099), (.1465, .1), (.1465, .113), (.1425, .114)], (0, 0, 0), 32, cap_open=True)
    d.lathe([(.1425, .399), (.1465, .4), (.1465, .413), (.1425, .414)], (0, 0, 0), 32, cap_open=True)
    d.lathe([(0, .495), (.026, .495), (.026, .505), (.02, .515), (.014, .524), (0, .526)], (0, 0, 0), 16)             # lid knob
    for sz in (-1, 1):                                                                                                  # bent handles
        d.tube([(-.01, .43, sz * .136), (-.01, .43, sz * .17), (-.01, .33, sz * .185), (-.01, .26, sz * .17), (-.01, .26, sz * .136)], .0075, .0075, 8)
        d.sphere((-.01, .30, sz * .185), .0085, (1, 1, 1), 8, 5) if False else None
    d.tube([(-.1, .08, 0), (-.16, .06, .03), (-.21, .03, .10), (-.25, .012, .2)], .0045, .0045, 6)                   # power cord
    d.box((.1405, .14, -.07), (.004, .045, .07), bevel=.0012)                                                        # rating plate
    d.finish(split=60)
    br = P(sc, 'Urn_Brass', 'brass')
    br.lathe([(0, 0), (.012, 0), (.012, .015), (.014, .018), (.014, .024), (.008, .026), (0, .026)], (.158, .16, 0), 12, xf=lambda x, y, z: (y, x, z))   # tap boss
    br.tube([(.148, .17, 0), (.185, .17, 0), (.205, .17, 0)], .0095, .0085, 10)                                      # tap stem
    br.tube([(.205, .17, 0), (.218, .17, 0), (.218, .14, 0), (.218, .12, 0)], .0085, .0085, 10)                      # spout elbow, down
    br.tube([(.185, .17, 0), (.185, .205, 0), (.18, .235, 0)], .0045, .0045, 6)                                        # lever
    br.sphere((.179, .243, 0), .0085, (1, 1, 1), 8, 6)
    for z in (.07,):
        for y in (.18, .34):
            br.lathe([(.0, 0), (.011, 0), (.011, .008), (.0075, .01), (0, .01)], (.146, y, z), 12, xf=lambda x, y2, z2: (y2, x, z2))   # gauge collars
    br.finish(split=60)
    g = P(sc, 'Urn_Gauge_Glass', 'glass')
    g.tube([(.158, .185, .07), (.158, .335, .07)], .006, .006, 10)
    g.finish(split=0)
    dp = P(sc, 'Urn_Drip_Tray', 'metal_dark')
    dp.box((.218, .006, 0), (.09, .012, .09), bevel=.003)
    for i in range(5):
        dp.box((.218, .0135, -.035 + i * .0175), (.075, .002, .006))
    dp.finish(split=50)
    done(sc, 'Urn.fbx')


# ---------------------------------------------------------------------------------------------------------------- fridge
def fridge():
    sc = new('Fridge_Parts')
    S, HT = .5, .85
    b = P(sc, 'Fridge_Body', 'white')                                                       # hollow shell: the glass door shows the shelves and bottles
    b.box((-S / 2 + .012, .43, 0), (.024, HT - .09, S), bevel=.004)                         # back
    for sz in (-1, 1):
        b.box((0, .43, sz * (S / 2 - .012)), (S, HT - .09, .024), bevel=.004)               # sides
    b.box((0, .836, 0), (S, .024, S), bevel=.004)                                           # top
    b.box((0, .092, 0), (S, .024, S), bevel=.004)                                           # floor
    b.box((S / 2 - .006, .86 - .03, 0), (.012, .05, S), bevel=.003)                         # front lintel above the door
    b.box((S / 2 - .006, .104, 0), (.012, .05, S), bevel=.003)                              # front sill below the door
    b.box((0, .045, 0), (S - .03, .08, S - .03), bevel=.004)                                # recessed plinth
    b.finish(split=45)
    tp = P(sc, 'Fridge_Top', 'wood_dark')
    tp.box((0, .86, 0), (S + .02, .024, S + .02), bevel=.006)
    tp.finish(split=50)
    fm = P(sc, 'Fridge_Door_Frame', 'wood_mid')
    xf = S / 2 + .004
    fm.box((xf, .78, 0), (.012, .06, .46), bevel=.003)
    fm.box((xf, .10, 0), (.012, .16, .46), bevel=.003)
    for sz in (-1, 1):
        fm.box((xf, .44, sz * .24), (.012, .62, .04), bevel=.003)
    fm.finish(split=40)
    gk = P(sc, 'Fridge_Gasket', 'metal_dark')
    for sz in (-1, 1):
        gk.box((xf - .004, .44, sz * .222), (.008, .60, .012))
    gk.box((xf - .004, .745, 0), (.008, .012, .44))
    gk.box((xf - .004, .185, 0), (.008, .012, .44))
    gk.finish(split=50)
    gl = P(sc, 'Fridge_Glass_Door', 'glass')
    gl.box((xf + .004, .465, 0), (.005, .555, .43))
    gl.finish(split=0)
    inn = P(sc, 'Fridge_Inside', 'fridge_light')
    inn.box((-.2, .44, 0), (.02, .6, .42))
    inn.box((0, .745, 0), (.40, .01, .42))
    inn.box((0, .145, 0), (.40, .01, .42))
    for sz in (-1, 1):
        inn.box((0, .44, sz * .205), (.40, .6, .01))
    inn.finish(split=40)
    hd = P(sc, 'Fridge_Handle', 'steel_dark')
    hd.tube([(xf + .03, .30, .20), (xf + .03, .58, .20)], .0085, .0085, 10)
    for y in (.32, .56):
        hd.tube([(xf + .005, y, .20), (xf + .03, y, .20)], .005, .005, 8)
    for y in (.72, .16):
        hd.tube([(xf - .004, y, -.24), (xf + .012, y, -.24)], .006, .006, 8)             # hinge barrels
    hd.finish(split=60)
    wr = P(sc, 'Fridge_Wire_Shelf', 'steel_dark')
    for y in (.38, .60):
        for k in range(9):
            wr.tube([(-.09, y, -.19 + k * .0475), (.21, y, -.19 + k * .0475)], .0016, .0016, 4)
        for k in (-1, 1):
            wr.tube([(.21, y, k * .19), (-.09, y, k * .19)], .0026, .0026, 4)
        wr.tube([(.21, y, -.19), (.21, y, .19)], .0026, .0026, 4)
        wr.tube([(.21, y, -.19), (.21, y + .02, -.19)], .002, .002, 4)
    wr.finish(split=60)
    ft = P(sc, 'Fridge_Feet', 'steel_dark')
    for sx in (-1, 1):
        for sz in (-1, 1):
            ft.lathe([(0, 0), (.022, 0), (.02, .012), (.012, .02), (0, .02)], (sx * .2, 0, sz * .2), 10)
    ft.finish(split=60)
    pl = P(sc, 'Fridge_Badge', 'paper')
    pl.box((xf + .006, .84, -.17), (.002, .012, .06))
    pl.finish(split=60)
    gr = P(sc, 'Fridge_Grille', 'steel_dark')
    for k in range(6):
        gr.box((xf, .045 + k * .005 - .012, 0), (.006, .002, .24))
    gr.finish(split=60)
    done(sc, 'Fridge.fbx')


def bottle():
    sc = new('Bottle_Parts')
    g = P(sc, 'Bottle_Glass', 'bottle')
    g.lathe([(0, 0), (.022, 0), (.028, .005), (.03, .012), (.03, .12), (.027, .15), (.017, .172), (.0125, .184), (.012, .205), (.0135, .21), (.0135, .216)], (0, 0, 0), 20, cap_open=False)
    g.finish(split=70)
    lb = P(sc, 'Bottle_Label', 'paper')
    lb.lathe([(.0306, .04), (.0306, .10)], (0, 0, 0), 20, cap_open=True)
    lb.finish(split=0)
    cp = P(sc, 'Bottle_Cap', 'steel_dark')
    cp.lathe([(0, .21), (.0165, .21), (.0165, .219), (.0155, .22), (.0145, .214), (0, .214)], (0, 0, 0), 14)
    cp.finish(split=60)
    done(sc, 'Bottle.fbx')


# ---------------------------------------------------------------------------------------------------------------- shelves
def shelves():
    sc = new('Shelves_Parts')
    L = 1.06
    pb = P(sc, 'Shelf_Backboard', 'wood_mid')
    nplank = 7
    for k in range(nplank):
        z = -L / 2 + (k + .5) * L / nplank
        pb.box((.007, 1.62, z), (.015, .62, L / nplank - .003), bevel=.0015)
    for y in (1.38, 1.74):
        pb.box((.017, y - .02, 0), (.01, .04, L), bevel=.002)                           # battens
    pb.finish(split=35)
    wd = P(sc, 'Shelf_Boards', 'wood')
    for y in (1.38, 1.74):
        wd.box((.115, y, 0), (.25, .025, 1.0), bevel=.005)
    wd.finish(split=40)
    lp = P(sc, 'Shelf_Lips', 'wood_mid')
    for y in (1.38, 1.74):
        lp.box((.236, y + .026, 0), (.012, .026, 1.0), bevel=.0025)
        for sz in (-1, 1):
            lp.box((.236, y + .026, sz * .497), (.016, .03, .012), bevel=.002)
        for k in range(9):                                                              # little spindles under the lip rail
            lp.tube([(.236, y + .0125, -.45 + k * .1125), (.236, y + .04, -.45 + k * .1125)], .0026, .0026, 6)
    lp.finish(split=50)
    bk = P(sc, 'Shelf_Brackets', 'wood_mid')
    prof = []
    for i in range(9):                                                                # concave gusset profile in x-y
        a = i / 8 * math.pi / 2
        prof.append((.015 + .17 * (1 - math.cos(a)) * .0 + .17 * math.sin(a) * .85, -.02 - .12 * (1 - math.cos(a)) * 0))
    for y in (1.38, 1.74):
        for sz in (-1, 1):
            pts = [(.012, y - .012), (.20, y - .012), (.20, y - .028), (.07, y - .045), (.034, y - .09), (.026, y - .14), (.012, y - .14)]
            bk.solid_xy(pts, sz * .4 - .0125, sz * .4 + .0125)
    bk.finish(split=40)
    done(sc, 'Shelves.fbx')


def tin():
    sc = new('Tin_Parts')
    t = P(sc, 'Tin_Body', 'tin')
    t.lathe([(0, 0), (.040, 0), (.0445, .004), (.045, .01), (.045, .105), (.0435, .114), (.040, .122), (.0385, .128), (.0385, .132)], (0, 0, 0), 24)
    t.lathe([(.0453, .026), (.0462, .03), (.0462, .034), (.0453, .038)], (0, 0, 0), 24, cap_open=True)
    t.lathe([(.0453, .090), (.0462, .094), (.0462, .098), (.0453, .102)], (0, 0, 0), 24, cap_open=True)
    t.finish(split=60)
    lb = P(sc, 'Tin_Label', 'paper')
    lb.lathe([(.0458, .045), (.0458, .085)], (0, 0, 0), 24, cap_open=True)
    lb.finish(split=0)
    lid = P(sc, 'Tin_Lid', 'metal_dark')
    lid.lathe([(0, .13), (.0415, .13), (.0475, .135), (.047, .142), (.044, .145), (.02, .147), (.012, .15), (.012, .158), (.018, .162), (.016, .166), (0, .167)], (0, 0, 0), 24)
    lid.finish(split=60)
    done(sc, 'TeaTin.fbx')


def jar():
    sc = new('Jar_Parts')
    g = P(sc, 'Jar_Glass', 'glass_jar')
    g.lathe([(0, 0), (.040, 0), (.048, .006), (.05, .014), (.05, .105), (.0485, .118), (.04, .122), (.04, .128)], (0, 0, 0), 24)
    g.finish(split=60)
    r = random.Random(8)
    c = P(sc, 'Jar_Contents', 'jar_content')
    for layer in range(5):
        for k in range(9):
            a = r.random() * 6.283
            rad = r.random() * .036
            c.sphere((rad * math.cos(a), .016 + layer * .017 + r.random() * .006, rad * math.sin(a)), .0105, (1.2, .55, 1.2), 7, 5)
    c.finish(split=0)
    l = P(sc, 'Jar_Lid', 'wood')
    l.lathe([(0, .126), (.0505, .126), (.052, .132), (.052, .138), (.0495, .142), (0, .143)], (0, 0, 0), 24)
    l.lathe([(0, .143), (.012, .143), (.0115, .152), (.008, .155), (0, .156)], (0, 0, 0), 12)
    l.finish(split=60)
    done(sc, 'SnackJar.fbx')


def cup():
    sc = new('Cup_Parts')
    c = P(sc, 'Cup_Body', 'ceramic')
    c.lathe([(0, .002), (.018, .002), (.02, 0), (.02, .006), (.027, .012), (.036, .068), (.0365, .07), (.0345, .07), (.0335, .066), (.0, .02)], (0, 0, 0), 24)
    c.tube([(.034, .055, 0), (.052, .056, 0), (.056, .042, 0), (.042, .027, 0)], .0045, .0045, 6)
    c.finish(split=70)
    s = P(sc, 'Cup_Saucer', 'ceramic')
    s.lathe([(0, 0), (.032, 0), (.034, .002), (.056, .008), (.058, .012), (.056, .012), (.034, .004), (0, .004)], (0, 0, 0), 24)
    s.finish(split=70)
    done(sc, 'TeaCup.fbx')


# ---------------------------------------------------------------------------------------------------------------- small items
def paper_cups():
    sc = new('PaperCups_Parts')
    c = P(sc, 'Paper_Cup', 'paper_cup')
    for i in range(5):
        y0 = i * .012
        c.lathe([(.027, y0), (.0385, y0 + .072), (.040, y0 + .0735), (.0405, y0 + .0775), (.0385, y0 + .0775), (.0375, y0 + .0745)], (0, 0, 0), 22, cap_open=True)
    c.lathe([(0, .002), (.026, .002), (.027, 0)], (0, 0, 0), 22)
    c.finish(split=0)
    d = P(sc, 'Paper_Cup_Band', 'cloth_red')
    d.lathe([(.0326, .026), (.0356, .052)], (0, 0, 0), 22, cap_open=True)
    d.finish(split=0)
    done(sc, 'PaperCups.fbx')


def chopstick_holder():
    sc = new('ChopHolder_Parts')
    w = P(sc, 'Holder_Cup', 'wood_light')
    w.lathe([(0, 0), (.03, 0), (.035, .004), (.036, .05), (.0375, .08), (.0375, .098), (.0345, .098), (.0335, .082), (.0, .008)], (0, 0, 0), 20, cap_open=False)
    w.lathe([(.0375, .02), (.0382, .024), (.0382, .028), (.0375, .032)], (0, 0, 0), 20, cap_open=True)
    w.finish(split=60)
    r = random.Random(5)
    ch = P(sc, 'Chopsticks', 'wood_light')
    for i in range(12):
        a = r.random() * 6.283
        rad = r.random() * .02
        tx, tz = (r.random() - .5) * .22, (r.random() - .5) * .22
        base = (rad * math.cos(a), .02, rad * math.sin(a))
        ch.tube([base, (base[0] + tx * .09, .10, base[2] + tz * .09), (base[0] + tx * .17, .19, base[2] + tz * .17)], .0032, .0021, 4)
    ch.finish(split=60)
    done(sc, 'ChopstickHolder.fbx')


def change_box():
    sc = new('ChangeBox_Parts')
    b = P(sc, 'Change_Box', 'wood_mid')
    b.box((0, .033, 0), (.14, .066, .10), bevel=.004)
    b.finish(split=40)
    ang = math.radians(-6)
    lid = P(sc, 'Change_Lid', 'wood_light')
    lid.box((-.02, .074, 0), (.11, .014, .10), bevel=.003, rot=lambda x, y, z: (x * math.cos(ang) - y * math.sin(ang), x * math.sin(ang) + y * math.cos(ang), z))
    lid.box((.058, .078, 0), (.026, .008, .09), bevel=.002)
    lid.finish(split=40)
    br = P(sc, 'Change_Brass', 'brass')
    br.box((.071, .047, 0), (.005, .026, .022), bevel=.001)
    br.sphere((.075, .047, 0), .004, (1, 1, 1), 8, 5)
    for z in (-.032, .032):
        br.box((-.07, .068, z), (.006, .012, .018), bevel=.001)
    br.finish(split=60)
    sl = P(sc, 'Change_Slot', 'metal_dark')
    sl.box((-.03, .0825, 0), (.05, .002, .006))
    sl.finish(split=60)
    done(sc, 'ChangeBox.fbx')


def souvenirs():
    sc = new('Souvenir_Parts')
    b = P(sc, 'Rack_Base', 'wood_dark')
    b.lathe([(0, 0), (.05, 0), (.05, .016), (.04, .02), (0, .02)], (0, 0, 0), 20)
    b.finish(split=60)
    m = P(sc, 'Rack_Pole', 'steel_dark')
    m.tube([(0, .02, 0), (0, .28, 0)], .007, .006, 8)
    m.lathe([(0, .0), (.02, 0), (.02, .006), (.012, .012), (0, .012)], (0, .185, 0), 14)       # spinner collar
    m.lathe([(0, 0), (.014, 0), (.012, .012), (0, .012)], (0, .28, 0), 12)
    m.finish(split=60)
    cols = ('cloth_red', 'paper', 'cloth_blue', 'paper', 'cloth_green', 'paper')
    parts = {c: P(sc, 'Postcards_' + c, c) for c in set(cols)}
    for i in range(12):
        a = i * 30
        rad = math.radians(a)
        tier = i % 3
        cx, cz = math.cos(rad) * .047, math.sin(rad) * .047
        y0 = .07 + tier * .07
        tx, tz = -math.sin(rad), math.cos(rad)
        p = parts[cols[i % 6]]
        grid = []
        for r in (0, 1):
            row = []
            for c in (0, 1):
                u = (c - .5) * .044
                v = y0 + r * .062
                row.append((cx + tx * u + math.cos(rad) * .003 * r, v, cz + tz * u + math.sin(rad) * .003 * r))
            grid.append(row)
        p.sheet(grid)
    for p in parts.values():
        p.finish(double=True, split=0)
    # bookmark box, offset in +z
    ob = (0.07, .0, .24)
    bx = P(sc, 'Bookmark_Box', 'wood_mid')
    bx.box((ob[0], .03, ob[2]), (.12, .06, .09), bevel=.003)
    bx.finish(split=40)
    ang = math.radians(-8)
    ld = P(sc, 'Bookmark_Lid', 'wood_light')
    ld.box((ob[0], .066, ob[2]), (.125, .012, .095), bevel=.003, rot=lambda x, y, z: (x * math.cos(ang) - y * math.sin(ang), x * math.sin(ang) + y * math.cos(ang), z))
    ld.finish(split=40)
    bm = P(sc, 'Bookmarks', 'paper')
    for i in range(5):
        a = math.radians(-6 + i * 3)
        bm.box((ob[0] - .02 + i * .012, .1, ob[2]), (.006, .07, .035), rot=lambda x, y, z, aa=a: (x * math.cos(aa) - y * math.sin(aa), x * math.sin(aa) + y * math.cos(aa), z))
    bm.finish(split=60)
    tl = P(sc, 'Bookmark_Tassels', 'cloth_red')
    for i in range(5):
        tl.tube([(ob[0] - .02 + i * .012, .068, ob[2] + .018), (ob[0] - .02 + i * .012, .045, ob[2] + .02)], .0015, .0008, 4)
    tl.finish(split=60)
    done(sc, 'Souvenirs.fbx')


# ---------------------------------------------------------------------------------------------------------------- pendant, sign
def pendant():
    sc = new('Pendant_Parts')
    gy = 0.0
    g = P(sc, 'Pendant_Glass', 'pendant_glass')
    g.lathe([(0, gy - .075), (.03, gy - .071), (.055, gy - .058), (.071, gy - .035), (.077, gy), (.072, gy + .035), (.056, gy + .058), (.034, gy + .072), (.024, gy + .078)], (0, 0, 0), 28)
    g.finish(split=0)
    c = P(sc, 'Pendant_Fitter', 'steel_dark')
    c.lathe([(.022, gy + .074), (.026, gy + .082), (.026, gy + .1), (.02, gy + .106), (.01, gy + .108), (0, gy + .108)], (0, 0, 0), 16)
    c.lathe([(0, .286), (.032, .286), (.032, .298), (.016, .302), (0, .302)], (0, 0, 0), 16)          # canopy at the ceiling
    c.tube([(0, gy + .106, 0), (0, gy + .2, 0), (0, .29, 0)], .0035, .0035, 6)
    c.finish(split=60)
    done(sc, 'Pendant.fbx')


def sign():
    sc = new('Sign_Parts')
    b = P(sc, 'Sign_Board', 'wood_mid')
    b.box((0, 0, 0), (.026, .19, .58), bevel=.004)
    b.finish(split=40)
    f = P(sc, 'Sign_Frame', 'wood_dark')
    f.box((.0, .098, 0), (.034, .012, .61), bevel=.003)
    f.box((.0, -.098, 0), (.034, .012, .61), bevel=.003)
    for sz in (-1, 1):
        f.box((0, 0, sz * .3), (.034, .2, .012), bevel=.003)
        f.box((.0, 0, sz * .272), (.03, .17, .006), bevel=.002)
    f.box((.0, .084, 0), (.03, .004, .55), bevel=.001)
    f.box((.0, -.084, 0), (.03, .004, .55), bevel=.001)
    f.finish(split=40)
    br = P(sc, 'Sign_Eyes', 'brass')
    for s in (-1, 1):
        br.tube(circle((0, .112, s * .26), .008, 'yz', 10, 0, 2 * math.pi), .0018, .0018, 5)
        br.tube([(0, .104, s * .26), (0, .098, s * .26)], .002, .002, 5)
    br.finish(split=60)
    cd = P(sc, 'Sign_Cords', 'cord')
    for s in (-1, 1):
        cd.tube([(0, .12, s * .26), (0, .22, s * .24), (0, .37, s * .22)], .0034, .0034, 6)
    cd.finish(split=60)
    done(sc, 'Sign.fbx')


# ---------------------------------------------------------------------------------------------------------------- luggage rack, wheel
def luggage_rack():
    sc = new('Rack_Parts')
    X0, X1, Z0, Z1, SY = -.225, .225, -.75, .75, .55
    s = P(sc, 'Rack_Frame', 'rack_steel')
    for z in (Z0 + .03, 0, Z1 - .03):
        for x in (X0 + .02, X1 - .02):
            s.tube([(x, 0, z), (x, SY + .42, z)], .015, .015, 12)
    for x in (X0 + .02, X1 - .02):
        s.tube([(x, SY, Z0 + .03), (x, SY, Z1 - .03)], .014, .014, 12)
    for i in range(7):
        z = Z0 + .06 + i * .23
        s.tube([(X0 + .02, SY + .014, z), (X1 - .02, SY + .014, z)], .011, .011, 10)
    s.tube([(X0 + .02, SY + .30, Z0 + .03), (X0 + .02, SY + .30, Z1 - .03)], .013, .013, 12)
    s.tube([(X1 - .02, SY + .42, Z0 + .03), (X1 - .02, SY + .42, Z1 - .03)], .012, .012, 12)
    for z in (Z0 + .03, Z1 - .03):
        s.tube([(X0 + .02, SY, z), (X0 + .02, SY + .30, z)], .011, .011, 10)
        s.tube([(X0 + .02, SY + .30, z), (X1 - .02, SY + .42, z)], .009, .009, 8)         # end braces to the wall bar
        s.sphere((X0 + .02, SY + .30, z), .014, (1, 1, 1), 10, 6)
    s.finish(split=60)
    pl = P(sc, 'Rack_Wall_Plates', 'steel_dark')
    for z in (Z0 + .03, 0, Z1 - .03):
        pl.box((X1 - .004, SY + .42, z), (.008, .09, .06), bevel=.002)
        pl.box((X1 - .004, SY, z), (.008, .06, .06), bevel=.002)
    pl.finish(split=50)
    bl = P(sc, 'Rack_Plate_Blank', 'plate_blank')
    bl.box((X0 + .021, SY + .30, Z1 - .26), (.004, .06, .16))
    bl.finish(split=60)
    done(sc, 'LuggageRack.fbx')


def running_wheel():
    sc = new('Wheel_Parts')
    R, WY = .20, .23
    rm = P(sc, 'Wheel_Rim', 'wheel_wood')
    for x in (-.055, .055):
        rm.tube(circle((x, WY, 0), R, 'yz', 36), .011, .011, 8)
    rm.finish(split=60)
    rg = P(sc, 'Wheel_Rungs', 'rack_steel')
    for k in range(16):
        a = 2 * math.pi * k / 16
        rg.tube([(-.055, WY + R * math.cos(a), R * math.sin(a)), (.055, WY + R * math.cos(a), R * math.sin(a))], .0035, .0035, 5)
    for x in (-.055, .055):
        for k in range(6):
            a = math.pi * k / 6
            rg.tube([(x, WY + R * .93 * math.cos(a), R * .93 * math.sin(a)), (x, WY - R * .93 * math.cos(a), -R * .93 * math.sin(a))], .0035, .0035, 5)
    rg.tube([(-.085, WY, 0), (.085, WY, 0)], .007, .007, 8)
    rg.finish(split=60)
    st = P(sc, 'Wheel_Stand', 'steel_dark')
    for x in (-.075, .075):
        st.tube([(x, WY, 0), (x, .0, -.08)], .006, .006, 6)
        st.tube([(x, WY, 0), (x, .0, .08)], .006, .006, 6)
        st.sphere((x, WY, 0), .012, (1, 1, 1), 8, 6)
    st.finish(split=60)
    bs = P(sc, 'Wheel_Base', 'wood_mid')
    bs.box((0, .006, 0), (.18, .012, .22), bevel=.003)
    bs.finish(split=40)
    done(sc, 'RunningWheel.fbx')


# ---------------------------------------------------------------------------------------------------------------- lamps (each lamp is its own model)
def shelf_lamp():
    """linear under-shelf light bar, length 1.0 along z, hung under the upper shelf; origin = centre of the housing."""
    sc = new('ShelfLamp_Parts')
    h = P(sc, 'ShelfLamp_Housing', 'brass_dark')
    h.box((0, 0, 0), (.046, .022, .96), bevel=.005)
    for sz in (-1, 1):
        h.box((0, 0, sz * .485), (.052, .028, .014), bevel=.004)                        # end caps
        h.box((.0, .02, sz * .34), (.012, .02, .03), bevel=.002)                         # little mounting lugs up to the shelf
    h.finish(split=40)
    d = P(sc, 'ShelfLamp_Diffuser', 'lamp_glow')
    d.box((0, -.0125, 0), (.032, .005, .92), bevel=.0015)
    d.finish(split=40)
    done(sc, 'ShelfLamp.fbx')


def case_lamp():
    """slim bar inside the display-case roof, length 0.6 along z; origin = housing centre."""
    sc = new('CaseLamp_Parts')
    h = P(sc, 'CaseLamp_Housing', 'brass_dark')
    h.box((0, 0, 0), (.030, .014, .62), bevel=.003)
    for sz in (-1, 1):
        h.box((0, 0, sz * .31), (.034, .018, .008), bevel=.002)
    h.finish(split=40)
    d = P(sc, 'CaseLamp_Diffuser', 'lamp_glow')
    d.box((0, -.008, 0), (.02, .004, .58), bevel=.001)
    d.finish(split=40)
    done(sc, 'CaseLamp.fbx')


def sconce():
    """small brass wall sconce with a frosted glass shell; wall plane at x = 0, light toward +x; origin = plate centre."""
    sc = new('Sconce_Parts')
    ax = lambda x, y, z: (y, x, z)           # lathe axis y -> x
    b = P(sc, 'Sconce_Brass', 'brass')
    b.lathe([(0, 0), (.045, 0), (.047, .004), (.04, .012), (.018, .02), (.012, .024), (0, .024)], (0, 0, 0), 20, xf=ax)       # wall plate (domed)
    b.tube([(.02, 0, 0), (.06, 0, 0), (.085, .02, 0), (.095, .05, 0)], .0075, .0075, 8)                                    # curled arm
    b.lathe([(0, 0), (.026, 0), (.03, .006), (.026, .012), (0, .012)], (.09, .05, 0), 16, xf=lambda x, y, z: (x, y, z))       # cup holder
    b.finish(split=60)
    g = P(sc, 'Sconce_Shell', 'lamp_glow')
    g.lathe([(.024, .0), (.034, .02), (.044, .05), (.042, .085), (.03, .108), (.012, .118), (0, .12)], (.09, .056, 0), 20, cap_open=False)
    g.finish(split=0)
    done(sc, 'Sconce.fbx')


if __name__ == '__main__':
    for fn in (counter, display_case, bento, urn, fridge, bottle, shelves, tin, jar, cup, paper_cups, chopstick_holder, change_box, souvenirs, pendant, sign, luggage_rack, running_wheel, shelf_lamp, case_lamp, sconce):
        fn()
    print('COUNTERPROPS_OK')
