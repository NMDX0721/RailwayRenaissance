"""Printed disposable headrest cloth (one campaign for the whole train): illustrated, Blender-rendered, 1536x591 -> ads/headcloth.png.
Reuses the scene helpers of render_tray_ads.py. Run: blender --background --python tools/passenger/render_headcloth.py"""
import sys
src = open(__file__.replace('render_headcloth.py', 'render_tray_ads.py'), encoding='utf-8').read().split('FUNCS =')[0]
sys.argv = [sys.argv[0]]
exec(src)


def peak(x, base, h, w, z, col, snow=None):
    prim('cone', (x, base + h / 2, z), (w, w * .6, h / 2), col, vertices=5, rot=(-90, 0, 0), radius1=1, depth=2)
    if snow:
        prim('cone', (x, base + h * .84, z + .05), (w * .3, w * .2, h * .16), snow, vertices=5, rot=(-90, 0, 0), radius1=1, depth=2)


def pine(x, base, k, z=-1.0):
    prim('cube', (x, base + .12 * k, z), (.05 * k, .12 * k, .05 * k), (84, 58, 44))
    for i, (r, h) in enumerate(((.42, .5), (.32, .45), (.22, .4))):
        prim('cone', (x, base + (.28 + i * .26) * k + h * k / 2, z), (r * k, r * k, h * k / 2), (30 + i * 8, 92 + i * 10, 76 + i * 6),
             vertices=7, rot=(-90, 0, 0), radius1=1, depth=2)


def cloud(x, y, k, z=-2.9):
    for dx, dy, r in ((0, 0, .5), (.45, .08, .38), (-.45, -.02, .34), (.15, .3, .3)):
        prim('uv_sphere', (x + dx * k, y + dy * k, z), (r * k * 1.3, r * k * .8, r * k * .4), (255, 252, 244), rough=1.0)


def wheel(x, y, r=.17, z=.62):
    prim('cylinder', (x, y, z), (r, r, .05), (34, 34, 40), (0, 0, 0), vertices=32)
    prim('cylinder', (x, y, z + .04), (r * .4, r * .4, .04), (180, 180, 186), (0, 0, 0), vertices=16)


def car(x, y, L, body=(238, 232, 212), stripe=(46, 112, 84)):
    rbox((x, y, .2), (L, .8, .5), body, .16)
    rbox((x, y - .13, .47), (L + .02, .12, .06), stripe, .02)
    rbox((x, y + .44, .2), (L - .12, .09, .36), (150, 150, 156), .04)
    n = max(3, int(L / .38))
    for i in range(n):
        rbox((x - L / 2 + .3 + i * (L - .6) / (n - 1), y + .14, .47), (.24, .26, .05), (62, 96, 132), .05, rough=.2)
    rbox((x, y - .5, .25), (L - .5, .1, .3), (52, 52, 58), .03)
    for dx in (-L / 2 + .42, L / 2 - .42):
        wheel(x + dx, y - .5)


def loco(x, y):
    rbox((x, y, .2), (1.9, .95, .55), (58, 112, 86), .2)
    rbox((x + .55, y + .38, .2), (.5, .5, .6), (58, 112, 86), .12)
    rbox((x + .6, y + .46, .5), (.34, .24, .05), (240, 232, 190), .05, rough=.2)
    rbox((x - .25, y + .52, .2), (1.0, .1, .4), (150, 150, 156), .04)
    for dx in (-.55, -.2, .15):
        prim('cylinder', (x + dx, y + .62, .2), (.12, .12, .06), (120, 120, 128), (90, 0, 0), vertices=16)
    rbox((x, y - .08, .5), (1.92, .12, .06), (240, 200, 70), .02)
    rbox((x, y - .22, .5), (1.92, .05, .05), (240, 232, 190), .02)
    rbox((x, y - .52, .25), (1.3, .1, .3), (52, 52, 58), .03)
    for dx in (-.6, .6):
        wheel(x + dx, y - .52, .19)
    prim('uv_sphere', (x + .96, y - .3, .5), (.07, .07, .07), (255, 244, 190), emit=4)


sc = reset()
sc.render.resolution_x, sc.render.resolution_y = 1536, 591
sc.cycles.samples = 96
for i, (y0, col) in enumerate(((1.6, (244, 190, 146)), (.8, (250, 208, 160)), (0, (253, 224, 178)), (-.8, (255, 238, 208)))):   # sky bands
    prim('plane', (0, y0, -3.2 + i * .01), (7, .5, 1), col, rough=1.0)
prim('uv_sphere', (.2, .45, -3.1), (1.7, 1.7, .05), (255, 232, 190), emit=.5)                                            # halo
prim('cylinder', (.2, .45, -3.0), (1.05, 1.05, .05), (240, 124, 62), (0, 0, 0), vertices=64, rough=.4, emit=.7)         # sun
cloud(-3.7, 1.15, .8), cloud(-.4, 1.35, .6), cloud(1.6, .95, .5)
peak(-4.2, -1.1, 2.2, 1.9, -2.6, (176, 196, 212), (252, 252, 250))
peak(-1.6, -1.1, 2.9, 2.1, -2.4, (140, 176, 192), (252, 252, 250))
peak(1.3, -1.1, 2.1, 1.7, -2.5, (176, 196, 212), (252, 252, 250))
peak(-3.2, -1.2, 1.5, 1.8, -1.8, (74, 132, 140))
peak(-.2, -1.2, 1.3, 1.6, -1.7, (60, 118, 128))
peak(2.0, -1.2, 1.6, 1.5, -1.8, (74, 132, 140))
for x, b, k in ((-4.6, -.6, 1.0), (-4.2, -.75, .8), (-2.6, -.5, 1.1), (-.9, -.45, .9), (.9, -.45, 1.0), (1.4, -.6, .8)):
    pine(x, b, k)
prim('plane', (-1.2, -1.75, -.5), (4.2, .45, 1), (74, 164, 182), rough=.12)                                              # river
prim('plane', (0, -1.9, -.6), (7, .3, 1), (78, 160, 176), rough=.15)
for j, x in enumerate((-4.6, -3.2, -1.8, -.4, 1.0)):
    prim('torus', (x, -1.62 - (j % 2) * .22, -.4), (1, .25, 1), (230, 248, 250), (90, 0, 0), major_radius=.5, minor_radius=.03)
rbox((-1.6, -.97, .08), (7.0, .14, .3), (74, 66, 72), .02)                                                               # viaduct
rbox((-1.6, -.86, .1), (7.0, .05, .32), (110, 100, 104), .0)
for x in (-4.4, -3.0, -1.6, -.2, 1.2):
    rbox((x, -1.45, 0), (.26, 1.0, .26), (86, 76, 80), .03)
    rbox((x, -.98, 0), (.42, .1, .3), (96, 86, 90), .02)
car(-3.9, -.5, 1.35), car(-2.45, -.5, 1.35), car(-1.0, -.5, 1.35)
loco(.35, -.5)
for dx, dy, r in ((.05, .8, .13), (-.15, 1.05, .17), (-.4, 1.35, .21)):                                                  # exhaust puffs
    prim('uv_sphere', (.0 + dx, dy, .35), (r, r, r * .5), (250, 248, 244), rough=1.0)
for x, y in ((-4.9, 1.1), (-4.5, 1.2), (-4.1, 1.05)):
    curve([(x, y), (x + .12, y + .1), (x + .24, y)], (70, 70, 80), .03)
rbox((0, 1.74, .9), (10.4, .46, .1), (28, 70, 140), 0)                                                                   # trim bands
rbox((0, -1.76, .9), (10.4, .44, .1), (28, 70, 140), 0)
rbox((0, 1.5, .95), (10.4, .035, .04), (240, 200, 70), 0)
rbox((0, -1.54, .95), (10.4, .035, .04), (240, 200, 70), 0)
text('RAILWAY RENAISSANCE  ·  铁路复兴', -4.95, 1.6, .3, (255, 255, 255), z=1.4)
text('请爱护座套  ·  每程洗涤更换', -4.95, -1.9, .27, (255, 255, 255), False, z=1.4)
rbox((3.5, 0, .8), (3.2, 2.9, .12), (252, 246, 230), .2)                                                                 # brand card
rbox((3.5, 1.2, .9), (2.7, .06, .04), (240, 200, 70), 0)
text('铁路复兴', 2.05, .55, .8, (28, 70, 140), z=1.4)
text('山河重启', 2.1, -.3, .6, (196, 48, 44), z=1.4)
ICON = ((230, 150, 40), (46, 140, 150), (196, 48, 44), (60, 90, 160))
W = (255, 255, 255)
for k, col in enumerate(ICON):                                                                                           # route pictograms
    x, y = 2.35 + k * .72, -1.05
    prim('cylinder', (x, y, 1.0), (.31, .31, .06), col, (0, 0, 0), vertices=40)
    if k == 0:                                                                                                           # tea cup + steam
        rbox((x - .02, y - .06, 1.12), (.22, .17, .05), W, .05)
        prim('torus', (x + .13, y - .06, 1.12), (1, 1, 1), W, (0, 0, 0), major_radius=.06, minor_radius=.02)
        curve([(x - .06, y + .08), (x - .02, y + .15), (x - .06, y + .2)], W, .015, 1.12)
        curve([(x + .04, y + .08), (x + .08, y + .15), (x + .04, y + .2)], W, .015, 1.12)
    elif k == 1:                                                                                                         # hot spring waves
        for j in range(3):
            curve([(x - .17, y - .08 + j * .08), (x - .06, y - .02 + j * .08), (x + .06, y - .1 + j * .08), (x + .17, y - .04 + j * .08)], W, .018, 1.12)
    elif k == 2:                                                                                                         # ticket
        rbox((x, y, 1.12), (.38, .22, .05), W, .03)
        prim('cylinder', (x - .19, y, 1.14), (.05, .05, .04), col, (0, 0, 0), vertices=16)
        prim('cylinder', (x + .19, y, 1.14), (.05, .05, .04), col, (0, 0, 0), vertices=16)
        rbox((x, y, 1.16), (.015, .16, .02), col, 0)
    else:                                                                                                                # radio
        rbox((x, y - .03, 1.12), (.36, .22, .05), W, .03)
        prim('cylinder', (x - .08, y - .03, 1.16), (.07, .07, .03), col, (0, 0, 0), vertices=20)
        rbox((x + .1, y - .03, 1.16), (.1, .02, .02), col, 0)
        rbox((x + .12, y + .16, 1.12), (.02, .22, .02), W, 0, rot=(0, 0, -20))
sc.render.filepath = str(OUT / 'headcloth.png')
bpy.ops.render.render(write_still=True)
print('HEADCLOTH_OK')
