"""Seat-back tray adverts modelled and rendered in Blender (fictional in-world brands): small 3D set pieces + real text objects,
rendered with Cycles to Assets/Art/Materials/Detail/ads/tray_ad_N.png (1024x600).
Run: blender --background --python tools/passenger/render_tray_ads.py [-- 0 3 5]   (indices optional)"""
import math
import sys
import random
import bpy
from pathlib import Path
from mathutils import Vector

OUT = Path(__file__).resolve().parents[2] / 'Assets/Art/Materials/Detail/ads'
OUT.mkdir(parents=True, exist_ok=True)
ONLY = [int(a) for a in sys.argv[sys.argv.index('--') + 1:]] if '--' in sys.argv else list(range(8))
FB = 'C:/Windows/Fonts/msyhbd.ttc'
FR = 'C:/Windows/Fonts/msyh.ttc'


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.device = 'CPU'
    sc.cycles.samples = 64
    sc.cycles.use_denoising = True
    sc.render.resolution_x, sc.render.resolution_y = 1024, 600
    sc.view_settings.view_transform = 'Standard'
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam'))
    bpy.context.collection.objects.link(cam)
    cam.data.type = 'ORTHO'
    cam.data.ortho_scale = 10.24
    cam.location = (0, 0, 10)
    sc.camera = cam
    sun = bpy.data.objects.new('sun', bpy.data.lights.new('sun', 'SUN'))
    bpy.context.collection.objects.link(sun)
    sun.data.energy = 3.2
    sun.data.use_shadow = False
    sun.rotation_euler = (math.radians(35), math.radians(-25), 0)
    sc.world = bpy.data.worlds.new('w')
    sc.world.use_nodes = True
    sc.world.node_tree.nodes['Background'].inputs['Strength'].default_value = .9
    return sc


def M(rgb, rough=.55, emit=0.0):
    m = bpy.data.materials.new('m')
    m.use_nodes = True
    b = m.node_tree.nodes['Principled BSDF']
    b.inputs['Base Color'].default_value = (*[c / 255 for c in rgb], 1)
    b.inputs['Roughness'].default_value = rough
    if emit:
        b.inputs['Emission Color'].default_value = (*[c / 255 for c in rgb], 1)
        b.inputs['Emission Strength'].default_value = emit
    return m


def put(o, rgb, rough=.55, emit=0.0):
    o.data.materials.append(M(rgb, rough, emit))
    return o


def prim(kind, loc, scale=(1, 1, 1), rgb=(200, 200, 200), rot=(0, 0, 0), rough=.55, emit=0.0, **kw):
    getattr(bpy.ops.mesh, 'primitive_%s_add' % kind)(location=loc, **kw)
    o = bpy.context.active_object
    o.scale = scale
    o.rotation_euler = [math.radians(r) for r in rot]
    if kind in ('uv_sphere', 'cylinder', 'cone', 'torus'):
        bpy.ops.object.shade_smooth()
    return put(o, rgb, rough, emit)


def rbox(loc, size, rgb, rad=.12, rot=(0, 0, 0), rough=.5, emit=0.0):
    o = prim('cube', loc, (size[0] / 2, size[1] / 2, size[2] / 2), rgb, rot, rough, emit)
    bv = o.modifiers.new('b', 'BEVEL')
    bv.width = rad
    bv.segments = 4
    bv.limit_method = 'NONE'
    return o


def text(s, x, y, size, rgb, bold=True, z=1.4, rot=0, align='LEFT'):
    c = bpy.data.curves.new('t', 'FONT')
    c.body = s
    c.font = bpy.data.fonts.load(FB if bold else FR)
    c.size = size
    c.extrude = .02
    c.align_x = align
    o = bpy.data.objects.new('t', c)
    bpy.context.collection.objects.link(o)
    o.location = (x, y, z)
    o.rotation_euler = (0, 0, math.radians(rot))
    o.data.materials.append(M(rgb, .5))
    return o


def curve(points, rgb, r=.06, z=.4):
    c = bpy.data.curves.new('c', 'CURVE')
    c.dimensions = '3D'
    c.bevel_depth = r
    c.bevel_resolution = 4
    sp = c.splines.new('BEZIER')
    sp.bezier_points.add(len(points) - 1)
    for p, bp in zip(points, sp.bezier_points):
        bp.co = (p[0], p[1], z)
        bp.handle_left_type = bp.handle_right_type = 'AUTO'
    o = bpy.data.objects.new('c', c)
    bpy.context.collection.objects.link(o)
    o.data.materials.append(M(rgb, .5))
    return o


def bg(rgb, z=-1.0):
    return prim('plane', (0, 0, z), (7, 4.2, 1), rgb, rough=.9)


def mountain(x, y, h, w, col=(40, 90, 110), snow=(240, 247, 250)):
    prim('cone', (x, y + h / 2, 0), (w, w * .6, h / 2), col, vertices=5, rot=(-90, 0, 0), radius1=1, depth=2)
    prim('cone', (x, y + h * .84, .05), (w * .3, w * .2, h * .16), snow, vertices=5, rot=(-90, 0, 0), radius1=1, depth=2)


def train(x, y, s, body, stripe, win, rot=0):
    rbox((x, y, .2), (4.2 * s, .9 * s, .6), body, .22 * s)
    rbox((x, y - .17 * s, .52), (4.22 * s, .14 * s, .1), stripe, .04)
    for i in range(7):
        rbox((x - 1.7 * s + i * .56 * s, y + .17 * s, .52), (.38 * s, .26 * s, .06), win, .05, rough=.2)
    for dx in (-1.7, 1.7):
        prim('cylinder', (x + dx * s, y - .5 * s, .3), (.18 * s, .18 * s, .1), (30, 30, 34), (90, 0, 0), vertices=24)
    prim('cylinder', (x + 2.12 * s, y - .05 * s, .35), (.1 * s, .1 * s, .06), (255, 245, 200), (90, 0, 0), emit=3, vertices=24)


def ad0():
    bg((20, 88, 94))
    for x, h, w in ((1.5, 3.2, 2.2), (3.6, 2.4, 1.7), (-0.2, 1.8, 1.5)):
        mountain(x, -3, h, w, (28, 70, 88))
    prim('cylinder', (-2.9, -.5, .5), (.95, .95, .6), (246, 242, 230), (90, 0, 0), vertices=48, rough=.25)
    prim('cylinder', (-2.9, -.2, 1.1), (.8, .8, .02), (150, 86, 36), (90, 0, 0), vertices=48, rough=.2)
    prim('torus', (-1.95, -.5, .5), (1, 1, 1), (246, 242, 230), (0, 0, 0), rough=.25, major_radius=.38, minor_radius=.11)
    for i, x in enumerate((-3.3, -2.9, -2.5)):
        curve([(x + 1.2, .3), (x + 1.4, .9 + i * .1), (x + 1.0, 1.4), (x + 1.3, 1.9)], (236, 246, 246), .07)
    text('雾峰雪茶', -4.75, 1.65, 1.15, (255, 250, 235))
    text('一杯回暖', .5, -2.55, .8, (252, 236, 190))
    text('WUFENG SNOW TEA', .55, -2.85, .3, (210, 232, 228), False)


def ad1():
    bg((232, 240, 248))
    rbox((0, 2.35, -.5), (10.4, 1.7, .2), (26, 62, 128), .0)
    text('百越联运', -4.85, 1.95, 1.0, (255, 255, 255))
    text('一票到底', 1.2, 1.95, .75, (255, 214, 120))
    curve([(-4.5, -.5), (-1.5, -.5), (1.5, -.5), (4.5, -.5)], (26, 62, 128), .09)
    for x in (-4.5, -2.25, 0, 2.25, 4.5):
        prim('cylinder', (x, -.5, .2), (.3, .3, .1), (255, 255, 255), (90, 0, 0), vertices=32)
        prim('torus', (x, -.5, .25), (1, 1, 1), (26, 62, 128), major_radius=.3, minor_radius=.07)
    train(0, .55, 1.0, (232, 58, 48), (255, 255, 255), (60, 100, 150))
    text('换乘更近 · 全线通票', -4.85, -2.35, .55, (26, 62, 128))
    text('BAIYUE THROUGH TICKET', -4.85, -2.75, .26, (90, 110, 150), False)


def ad2():
    bg((14, 20, 56))
    rnd = random.Random(2)
    for _ in range(55):
        prim('uv_sphere', (rnd.uniform(-5, 5), rnd.uniform(.4, 2.9), -.3), (.03, .03, .03), (255, 250, 230), emit=4, segments=8, ring_count=6)
    prim('uv_sphere', (3.7, 1.6, -.2), (.75, .75, .75), (250, 240, 200), emit=2.5)
    prim('uv_sphere', (4.0, 1.75, 0), (.7, .7, .7), (14, 20, 56))
    mountain(-3.0, -3, 2.4, 2.4, (18, 26, 58), (100, 110, 150))
    mountain(2.2, -3, 1.9, 2.0, (18, 26, 58), (100, 110, 150))
    rbox((0, -1.6, -.2), (11, 1.4, .3), (10, 12, 28), 0)
    train(.6, -.95, 1.0, (52, 74, 134), (242, 202, 92), (255, 222, 132))
    text('夜行专列', -4.8, 1.6, 1.05, (255, 236, 192))
    text('山河夜话', -4.8, .6, .7, (255, 192, 142))
    text('今夜，让铁路带你回家', -4.8, -2.7, .5, (240, 222, 204), False)


def ad3():
    bg((250, 238, 212))
    rbox((-2.4, -.1, 0), (4.6, 3.1, .5), (120, 62, 32), .2)
    rbox((-2.4, -.1, .28), (4.2, 2.7, .2), (250, 240, 222), .14)
    rbox((-2.4, -.1, .42), (.1, 2.7, .08), (120, 62, 32), .02)
    rbox((-3.4, -.1, .42), (2.0, .1, .08), (120, 62, 32), .02)
    prim('cylinder', (-3.4, .65, .5), (.75, .75, .08), (252, 252, 250), vertices=40)
    prim('uv_sphere', (-3.4, .65, .55), (.28, .28, .1), (200, 48, 40))
    rbox((-3.4, -.8, .52), (1.6, .9, .12), (60, 122, 52), .12)
    prim('cylinder', (-1.7, .6, .5), (.7, .55, .1), (232, 152, 42), vertices=32)
    prim('cylinder', (-1.7, -.7, .5), (.65, .5, .1), (200, 90, 50), vertices=32)
    for dx in (0, .4):
        rbox((.9 + dx, .1, .2), (.14, 4.6, .14), (160, 100, 50), .06, rot=(0, 0, 8 + dx * 12))
    text('站台', 1.9, 1.2, 1.2, (150, 60, 30))
    text('小店', 1.9, -.2, 1.2, (150, 60, 30))
    text('便当·热汤', 1.5, -1.5, .55, (170, 90, 40))
    text('每日现做 · 第三站台', 1.5, -2.2, .38, (170, 90, 40))
    text('PLATFORM KITCHEN', -4.8, -2.7, .28, (160, 110, 60), False)


def ad4():
    bg((130, 205, 196))
    mountain(-3.0, -.3, 2.5, 2.3, (62, 128, 128))
    mountain(3.2, -.3, 2.2, 2.0, (62, 128, 128))
    prim('plane', (0, -1.9, 0), (6, 1.4, 1), (54, 148, 170), rough=.15)
    for k in range(4):
        for x in range(-5, 6, 2):
            prim('torus', (x + k * .5, -1.2 - k * .45, .1), (1, .3, 1), (222, 246, 250), (90, 0, 0), major_radius=.7, minor_radius=.06)
    for x in (-.5, .2, .9):
        curve([(x, -1.0), (x + .25, -.1), (x - .25, .8), (x + .1, 1.5)], (252, 252, 252), .09)
    text('百越温泉', -4.8, 1.8, 1.1, (255, 255, 255))
    text('沿线一站', 1.0, 2.1, .6, (30, 84, 94))
    text('BAIYUE HOT SPRING · 凭票八折', -4.8, -2.85, .3, (30, 70, 80), False)


def ad4b():
    pass


def ad5():
    bg((240, 236, 226))
    rbox((0, 0, 0), (9.2, 4.4, .4), (196, 48, 44), .4)
    for y in range(-18, 19, 3):
        prim('cylinder', (2.4, y / 10 * 1.1, .25), (.09, .09, .1), (240, 236, 226), vertices=16)
    prim('cylinder', (-4.6, 0, .25), (.4, .4, .1), (240, 236, 226), vertices=32)
    prim('cylinder', (4.6, 0, .25), (.4, .4, .1), (240, 236, 226), vertices=32)
    text('复兴周游券', -4.1, 1.0, .95, (255, 245, 225))
    text('七日不限次', -4.1, -.1, .6, (255, 220, 160))
    text('RENAISSANCE RAIL PASS', -4.1, -.75, .26, (255, 222, 205), False)
    train(-2.3, -1.45, .55, (255, 236, 202), (196, 48, 44), (196, 48, 44))
    text('¥', 3.1, -.7, 2.0, (255, 245, 225))
    text('站台售票处', 2.9, -1.55, .28, (255, 230, 200), False)


def ad6():
    bg((242, 208, 112))
    for i, (x, n) in enumerate(((-4.0, 3), (-2.9, 5), (-1.8, 7), (-.7, 4))):
        for k in range(n):
            prim('cylinder', (x, -2.4 + k * .28, .1 + k * .02), (.5, .5, .1), (252, 222, 92), (90, 0, 0), rough=.25, vertices=40)
    prim('cylinder', (3.1, .2, .2), (1.7, 1.7, .25), (252, 226, 110), (90, 0, 0), rough=.2, vertices=64)
    prim('torus', (3.1, .2, .5), (1, 1, 1), (150, 100, 20), major_radius=1.65, minor_radius=.1, rough=.3)
    text('复', 2.4, -.5, 2.1, (150, 100, 20), z=.6)
    text('复兴储蓄', -4.8, 1.7, .95, (110, 60, 10))
    text('零钱存车费', -4.8, .8, .55, (130, 80, 20))
    text('RENAISSANCE SAVINGS', 1.3, -2.8, .3, (120, 70, 20), False)


def ad7():
    bg((52, 36, 104))
    rbox((-2.6, .2, 0), (5.2, 3.2, .4), (236, 231, 216), .22)
    rbox((-2.6, .65, .3), (4.4, 1.3, .12), (60, 40, 110), .14)
    for x in (-3.4, -1.8):
        prim('cylinder', (x, .65, .42), (.5, .5, .1), (236, 231, 216), vertices=40)
        prim('cylinder', (x, .65, .5), (.18, .18, .1), (60, 40, 110), vertices=24)
    rbox((-2.6, -.6, .3), (2.6, .7, .12), (200, 195, 180), .1)
    for r in (.8, 1.4, 2.0):
        prim('torus', (3.0, 1.0, .2), (1, 1, 1), (255, 200, 120), (0, 0, 0), major_radius=r, minor_radius=.07, emit=2, major_segments=48)
    text('站台电台', 1.3, -1.15, .85, (255, 225, 170))
    text('夜行路上的歌 · FM 93.5', -5.0, -2.5, .46, (232, 222, 255), False)
    text('磁带 · 电台', -5.0, 2.2, .5, (200, 190, 255))


FUNCS = [ad0, ad1, ad2, ad3, ad4, ad5, ad6, ad7]
for i in ONLY:
    sc = reset()
    FUNCS[i]()
    sc.render.filepath = str(OUT / ('tray_ad_%d.png' % i))
    bpy.ops.render.render(write_still=True)
    print('AD_OK', i)
