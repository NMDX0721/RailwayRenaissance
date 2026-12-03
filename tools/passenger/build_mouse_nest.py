"""Detailed mouse nest (after the approved reference picture): woven flat straw ribbons, knotted twigs, wheat ears, a stitched linen blanket,
a gingham scrap and torn paper. About 30 cm across. Writes Assets/Models/Cab/Mouse/MouseNestRich.fbx and its small textures.
Local frame (Unity frame): x across, y up (floor = 0), z towards the viewer. Object names are "<Label>__<materialKey>" (see MouseNestBuild.cs).
Run: blender --background --python tools/passenger/build_mouse_nest.py
"""
import math
import random
import struct
import zlib
from pathlib import Path

import bmesh
import bpy

ROOT_DIR = Path(__file__).resolve().parents[2]
OUT_DIR = ROOT_DIR / 'Assets/Models/Cab/Mouse'
TEX_DIR = OUT_DIR / 'NestTextures'
TEX_DIR.mkdir(parents=True, exist_ok=True)
TAU = 2 * math.pi
rnd = random.Random(41)


def T(p):
    return (-p[0], -p[2], p[1])


def add(a, b): return (a[0] + b[0], a[1] + b[1], a[2] + b[2])
def sub(a, b): return (a[0] - b[0], a[1] - b[1], a[2] - b[2])
def mul(a, s): return (a[0] * s, a[1] * s, a[2] * s)
def cross(a, b): return (a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0])


def norm(a):
    length = math.sqrt(sum(c * c for c in a)) or 1.0
    return mul(a, 1.0 / length)


# ------------------------------------------------------------------ textures (plain PNG writer, no third-party modules)
def png(name, w, h, fn):
    raw = bytearray()
    for y in range(h):
        raw.append(0)
        for x in range(w):
            raw.extend(max(0, min(255, int(c))) for c in fn(x, y))

    def chunk(tag, data):
        return struct.pack('>I', len(data)) + tag + data + struct.pack('>I', zlib.crc32(tag + data) & 0xffffffff)

    (TEX_DIR / name).write_bytes(b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', w, h, 8, 2, 0, 0, 0))
                                 + chunk(b'IDAT', zlib.compress(bytes(raw), 9)) + chunk(b'IEND', b''))


def textures():
    r = random.Random(5)
    streak = [r.uniform(.82, 1.08) for _ in range(64)]

    def straw(x, y):          # fibres along v, a pale mid rib, darker edges
        u = x / 63.0
        k = streak[x] * (0.86 + .14 * math.sin(math.pi * u)) * (1 + .05 * math.sin(y * .09 + streak[(x * 7) % 64] * 9))
        k *= 1.1 if 29 <= x <= 33 else 1.0
        return (236 * k, 224 * k, 200 * k)

    def bark(x, y):
        k = streak[(x * 3) % 64] * (1 + .16 * math.sin(y * .33 + math.sin(x * .8) * 2.5)) * r.uniform(.93, 1.05)
        return (205 * k, 180 * k, 158 * k)

    def linen(x, y):
        weave = 1.0 + (.045 if (x // 3) % 2 else -.025) + (.045 if (y // 3) % 2 else -.025) + r.uniform(-.03, .03)
        col = (232, 213, 180)
        for line in (54, 458):
            if abs(x - line) < 4 and (y // 16) % 2 == 0: col = (176, 82, 60)
            if abs(y - line) < 4 and (x // 16) % 2 == 0: col = (176, 82, 60)
        return tuple(c * weave for c in col)

    def gingham(x, y):
        a, b = (x // 32) % 2, (y // 32) % 2
        col = (109, 128, 143) if a and b else (165, 167, 160) if a or b else (222, 206, 175)
        weave = 1.0 + (.05 if (x + y) % 4 < 2 else -.04) + r.uniform(-.03, .03)
        return tuple(c * weave for c in col)

    png('nest_straw.png', 64, 256, straw)
    png('nest_bark.png', 64, 128, bark)
    png('nest_linen.png', 512, 512, linen)
    png('nest_gingham.png', 256, 256, gingham)


# ------------------------------------------------------------------ geometry
parts = {}


def part(label, key):
    return parts.setdefault(label + '__' + key, {'v': [], 'f': [], 'uv': [], 'closed': False})


def grid(p, rows, uvs, two_sided=True):
    """rows[i][j] = point, uvs[i][j] = (u, v)."""
    for flip in ((False, True) if two_sided else (False,)):
        base = len(p['v'])
        n, m = len(rows), len(rows[0])
        for row in rows:
            p['v'].extend(row)
        for i in range(n - 1):
            for j in range(m - 1):
                quad = [(i, j), (i, j + 1), (i + 1, j + 1), (i + 1, j)]
                if flip: quad.reverse()
                p['f'].append([base + a * m + b for a, b in quad])
                p['uv'].append([uvs[a][b] for a, b in quad])


def ribbon(p, path, width, across, crease=.0009, ragged=False, taper=True):
    """flat blade along `path`; `across(i, t)` gives the rough width direction. Three verts across so it catches light."""
    n = len(path)
    rows, uvs = [], []
    u0 = rnd.random() * .5
    for i, c in enumerate(path):
        t = norm(sub(path[min(i + 1, n - 1)], path[max(i - 1, 0)]))
        a = across(i, t)
        a = norm(sub(a, mul(t, sum(a[k] * t[k] for k in range(3)))))
        nrm = norm(cross(t, a))
        s = i / (n - 1)
        w = width * (min(1.0, .25 + 3.2 * min(s, 1 - s)) if taper else (.72 if i in (0, n - 1) else 1.0 - .18 * (i % 3 == 1)))
        if ragged and i == n - 1: w = width * .1
        rows.append([sub(c, mul(a, w * .5)), add(c, mul(nrm, crease)), add(c, mul(a, w * .5))])
        uvs.append([(u0, s * 1.4), (u0 + .25, s * 1.4), (u0 + .5, s * 1.4)])
    grid(p, rows, uvs)


def tube(p, pts, r0, r1, sides=7):
    n = len(pts)
    rows, uvs = [], []
    for i, c in enumerate(pts):
        t = norm(sub(pts[min(i + 1, n - 1)], pts[max(i - 1, 0)]))
        nx = norm(cross(t, (0, 1, 0) if abs(t[1]) < .9 else (1, 0, 0)))
        ny = cross(t, nx)
        rr = (r0 + (r1 - r0) * i / (n - 1)) * (1.22 if i % 3 == 2 else 1.0)           # knotty joints
        rows.append([add(c, add(mul(nx, rr * math.cos(TAU * k / sides)), mul(ny, rr * math.sin(TAU * k / sides)))) for k in range(sides + 1)])
        uvs.append([(k / sides, i * .22) for k in range(sides + 1)])
    grid(p, rows, uvs, two_sided=False)
    for end, c in ((0, pts[0]), (n - 1, pts[-1])):          # cut faces
        base = len(p['v'])
        p['v'].append(c)
        p['v'].extend(rows[end][:sides])
        for k in range(sides):
            p['f'].append([base, base + 1 + k, base + 1 + (k + 1) % sides])
            p['uv'].append([(.5, .5), (.3, .4), (.7, .4)])
    p['closed'] = True


def wall_radius(y):
    """outer radius of the bowl at height y (0 .. .115)."""
    s = max(0.0, min(1.0, y / .115))
    return .084 + .056 * math.sin(math.pi * .5 * min(1.0, s / .72)) - .016 * max(0.0, s - .72) / .28


def polar(r, y, a):
    return (r * math.cos(a), y, r * math.sin(a))


def rim_height(a):
    return .104 + .013 * math.sin(a + 2.4) + .005 * math.sin(3 * a + .7)      # a little higher at the back


def weave():
    keys = ('straw_light', 'straw_mid', 'straw_dark')
    # shell layers: inner dark, outer light
    for count, dr, chance in ((75, -.018, (0, 1, 4)), (105, -.008, (2, 5, 2)), (150, .002, (6, 4, 1))):
        for k in range(count):
            key = rnd.choices(keys, weights=chance)[0]
            a0 = rnd.random() * TAU
            span = math.radians(45 + rnd.random() * 85)
            s0 = rnd.random() ** .9
            drift = (rnd.random() - .5) * .042
            phase = rnd.random() * TAU
            path = []
            for i in range(9):
                f = i / 8
                a = a0 + span * f
                top = rim_height(a)
                y = max(.006, min(top, .006 + s0 * (top - .006) + drift * (f - .5)))
                r = wall_radius(y) + dr + .0045 * math.sin(a * 11 + phase) + (rnd.random() - .5) * .002
                path.append(polar(r, y, a))
            lean = (rnd.random() - .5) * .9
            ribbon(part('Nest_Weave_' + key[6:], key), path, .0055 + rnd.random() * .0045,
                   lambda i, t, lean=lean, path=path: (path[i][0] * lean * 3, 1.0, path[i][2] * lean * 3))
    # thick rolled rim
    for k in range(75):
        key = rnd.choices(keys, weights=(6, 3, 1))[0]
        a0 = rnd.random() * TAU
        span = math.radians(40 + rnd.random() * 75)
        off, ph, turns = rnd.random() * TAU, rnd.random() * .004, 1.5 + rnd.random() * 2
        path = []
        for i in range(9):
            f = i / 8
            a = a0 + span * f
            w = off + f * turns * 2.2
            r = wall_radius(rim_height(a)) - .008 + (.007 + ph) * math.cos(w)
            path.append(polar(r, rim_height(a) - .002 + (.006 + ph) * math.sin(w), a))
        ribbon(part('Nest_Rim_' + key[6:], key), path, .0045 + rnd.random() * .0045, lambda i, t, off=off: (math.cos(off + i * .3), .7, math.sin(off + i * .3)))
    # floor of the bowl: coiled blades, so nothing shows through
    for k in range(50):
        key = rnd.choices(keys, weights=(1, 3, 3))[0]
        a0, span, r = rnd.random() * TAU, math.radians(60 + rnd.random() * 120), .015 + rnd.random() * .075
        y = .004 + rnd.random() * .012
        path = [polar(r + .004 * math.sin(i + k), y + .002 * math.sin(i * 1.3), a0 + span * i / 9) for i in range(10)]
        ribbon(part('Nest_Floor_' + key[6:], key), path, .009, lambda i, t, path=path: (path[i][0], .1, path[i][2]))
    # dark inner shell behind the blades
    p = part('Nest_Core', 'straw_core')
    prof = [(0.0, .003), (.078, .004), (.106, .028), (.117, .056), (.116, .084), (.108, .092)]
    rows = [[polar(r, y, TAU * k / 40) for k in range(41)] for r, y in prof]
    grid(p, rows, [[(k / 8, i * .3) for k in range(41)] for i in range(len(prof))])


def loose_ends():
    keys = ('straw_light', 'straw_mid')
    for k in range(90):
        key = rnd.choices(keys, weights=(3, 1))[0]
        a = rnd.random() * TAU
        rim = k < 58
        y = rim_height(a) - rnd.random() * .016 if rim else .015 + rnd.random() * .075
        p0 = polar(wall_radius(y) - .004, y, a)
        side = 1 if rnd.random() > .5 else -1
        tang = (-math.sin(a) * side, 0, math.cos(a) * side)
        out = (math.cos(a), 0, math.sin(a))
        length = .028 + rnd.random() * (.052 if rim else .036)
        lift = (rnd.random() * .75 - .1) if rim else (rnd.random() - .62) * .8
        d = norm(add(add(mul(tang, 1.0), mul(out, .18 + rnd.random() * .45)), (0, lift, 0)))
        droop = rnd.random() * .018
        path = [add(add(p0, mul(d, length * i / 7)), (0, -droop * (i / 7) ** 2, 0)) for i in range(8)]
        path = [(q[0], max(.002, q[1]), q[2]) for q in path]
        ribbon(part('Nest_Ends_' + key[6:], key), path, .0035 + rnd.random() * .0035, lambda i, t, out=out: (out[0] * .5, .8, out[2] * .5), ragged=True)
    for k in range(9):                                  # a few blades dropped on the floor around the nest
        a = rnd.random() * TAU
        c = polar(.135 + rnd.random() * .035, .0015, a)
        h = rnd.random() * TAU
        L = .025 + rnd.random() * .03
        path = [(c[0] + math.cos(h) * L * (i / 6 - .5), .0015, c[2] + math.sin(h) * L * (i / 6 - .5)) for i in range(7)]
        ribbon(part('Nest_Dropped', 'straw_mid'), path, .004, lambda i, t: (-math.sin(h), 0, math.cos(h)), crease=.0004, ragged=True)


def twigs():
    tw = part('Nest_Twigs', 'twig')
    specs = [(a, .015 + rnd.random() * .07, (rnd.random() - .35) * .075) for a in [i * TAU / 11 + rnd.random() * .35 for i in range(11)]]
    specs += [(1.2, .102, .018), (3.5, .106, .012), (5.4, .098, .028)]
    for a0, y0, rise in specs:
        span = math.radians(55 + rnd.random() * 55)
        pts = []
        for i in range(10):
            f = i / 9
            a = a0 + span * f
            y = max(.007, min(.132, y0 + rise * f + (rnd.random() - .5) * .006))
            pts.append(polar(wall_radius(y) + .004 + (rnd.random() - .5) * .005 + .012 * max(0, f - .8), y, a))
        r = .0036 + rnd.random() * .0016
        tube(tw, pts, r, r * .65)
        for j in (rnd.randrange(2, 5), rnd.randrange(5, 8)):                  # snapped side shoots
            base = pts[j]
            d = norm((base[0] * 5 + rnd.random() - .5, rnd.random() * .8 - .1, base[2] * 5 + rnd.random() - .5))
            L = .010 + rnd.random() * .018
            tube(tw, [base, add(base, mul(d, L * .55)), add(add(base, mul(d, L)), (0, .004, 0))], r * .62, r * .3, 5)


def wheat():
    for a, y, up in ((-.55, .108, .8), (2.35, .052, .25), (4.1, .112, .65)):
        out = (math.cos(a), 0, math.sin(a))
        tang = (-math.sin(a), 0, math.cos(a))
        d = norm(add(add(mul(tang, .8), mul(out, .45)), (0, up, 0)))
        p0 = polar(wall_radius(y), y, a)
        stem = [add(p0, mul(d, .062 * i / 6)) for i in range(7)]
        tube(part('Nest_Wheat_Stem', 'wheat'), stem, .0014, .0007, 5)
        side = norm(cross(d, out))
        for g in range(9):
            s = .45 + .55 * g / 9
            base = add(p0, mul(d, .062 * s))
            sgn = 1 if g % 2 else -1
            gd = norm(add(d, mul(side, .75 * sgn if g < 8 else 0)))
            grain = [add(base, mul(gd, .0125 * i / 4)) for i in range(5)]
            ribbon(part('Nest_Wheat_Grain', 'wheat'), grain, .0052, lambda i, t, side=side, out=out: cross(t, out), crease=.0016, ragged=True)


def cloth(label, key, centre, size, yaw, height, seed, n=26):
    """a rumpled scrap with a frayed outline; height(x, z) is the surface it rests on."""
    r = random.Random(seed)
    f = [(r.uniform(35, 75), r.uniform(0, TAU), r.uniform(0, TAU)) for _ in range(3)]
    c, s = math.cos(yaw), math.sin(yaw)
    rows, uvs = [], []
    for i in range(n):
        row, uv = [], []
        for j in range(n):
            u, v = i / (n - 1), j / (n - 1)
            lx, lz = (u - .5) * size[0], (v - .5) * size[1]
            if i in (0, n - 1): lx += r.uniform(-.0045, .0045)
            if j in (0, n - 1): lz += r.uniform(-.0045, .0045)
            x, z = centre[0] + lx * c - lz * s, centre[1] + lx * s + lz * c
            d = math.hypot(x, z)
            if d > .108: x, z, d = x * .108 / d, z * .108 / d, .108
            fold = sum(math.sin((lx * math.cos(ph) + lz * math.sin(ph)) * k + ph2) for k, ph, ph2 in f) / 3
            row.append((x, height(x, z, d) + fold * .0085, z))
            uv.append((u, v))
        rows.append(row)
        uvs.append(uv)
    grid(part(label, key), rows, uvs)


def bedding():
    def bed(x, z, d):
        return .031 + .05 * (d / .108) ** 3

    cloth('Nest_Blanket', 'linen', (-.022, .012), (.145, .125), .45, lambda x, z, d: bed(x, z, d) + .004, 3)
    cloth('Nest_Blanket_Fold', 'linen', (.018, .052), (.115, .07), -.35, lambda x, z, d: bed(x, z, d) + .010 + .006 * math.sin(x * 40), 8, 18)
    cloth('Nest_Gingham', 'gingham', (.05, -.048), (.082, .068), -.7, lambda x, z, d: bed(x, z, d) + .012 + max(0, -z - .03) * .25, 12, 18)
    # torn paper strips
    p = part('Nest_Paper', 'paper')
    for k in range(24):
        a = rnd.random() * TAU
        rad = .058 + rnd.random() * .045
        h = rnd.random() * TAU
        y = bed(0, 0, rad) + .001 + rnd.random() * .006
        c = polar(rad, y, a)
        L, curl = .018 + rnd.random() * .02, (rnd.random() - .3) * .008
        path = [(c[0] + math.cos(h) * L * (i / 6 - .5), c[1] + curl * (i / 6 - .5) ** 2 * 4, c[2] + math.sin(h) * L * (i / 6 - .5)) for i in range(7)]
        path = [q if math.hypot(q[0], q[2]) < .108 else (q[0] * .108 / math.hypot(q[0], q[2]), q[1], q[2] * .108 / math.hypot(q[0], q[2])) for q in path]
        ribbon(p, path, .009 + rnd.random() * .006, lambda i, t, h=h, k=k: (-math.sin(h), .2 * math.sin(k), math.cos(h)), crease=.0004, taper=False)


def export():
    root = bpy.data.objects.new('Mouse_Nest_Rich', None)
    bpy.context.collection.objects.link(root)
    mats, tris = {}, 0
    for name, d in parts.items():
        key = name.split('__')[1]
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata([T(v) for v in d['v']], [], d['f'])
        layer = mesh.uv_layers.new(name='UVMap')
        li = 0
        for face in d['uv']:
            for uv in face:
                layer.data[li].uv = uv
                li += 1
        if d['closed']:
            bm = bmesh.new()
            bm.from_mesh(mesh)
            bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
            bm.to_mesh(mesh)
            bm.free()
        mats.setdefault(key, bpy.data.materials.new(key))
        mesh.materials.append(mats[key])
        for poly in mesh.polygons:
            poly.use_smooth = key in ('linen', 'gingham', 'twig', 'straw_core')
        tris += sum(len(f) - 2 for f in d['f'])
        ob = bpy.data.objects.new(name, mesh)
        bpy.context.collection.objects.link(ob)
        ob.parent = root
    bpy.ops.object.select_all(action='SELECT')
    bpy.context.view_layer.objects.active = root
    bpy.ops.export_scene.fbx(filepath=str(OUT_DIR / 'MouseNestRich.fbx'), use_selection=True, axis_forward='-Z', axis_up='Y', apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True, object_types={'EMPTY', 'MESH'}, mesh_smooth_type='FACE',
                             path_mode='COPY', embed_textures=False, use_mesh_modifiers=True)
    print('NEST parts', len(parts), 'tris', tris)


bpy.ops.wm.read_factory_settings(use_empty=True)
textures()
weave()
loose_ends()
twigs()
wheat()
bedding()
export()
