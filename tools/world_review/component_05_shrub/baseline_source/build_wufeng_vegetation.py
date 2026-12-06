"""巫峰线地面植被套件：每种一丛的实体模型，供 WufengGrassField 实例化。

顶点约定（AnimeGrass 着色器读取）：
  uv.x  叶片/部件随机数      uv.y  自根到梢 0..1
  color.r 花瓣(1) 花心(0.5) 簇叶(0.15，按模型法线打光)   color.g 枯黄程度   color.b 1=石头（不随风） 0.5=木头   color.a 0=泥土（用地面同色）
命名：VEG_<种类>_<变体>_L<细节级 0..2>

用法：blender --background --python tools/world_assets/build_wufeng_vegetation.py -- [--preview out.png]
"""
import math
import random
import sys
from pathlib import Path

import bpy
from mathutils import Vector, noise

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets" / "Resources" / "Vegetation" / "WF_Veg_Kit.fbx"
UP = Vector((0, 0, 1))


class Build:
    def __init__(self):
        self.v, self.f, self.uv, self.col = [], [], [], []
        self.n = {}                       # 顶点序号 → 指定法线（簇叶按所在叶团的朝向打光）

    def vert(self, p, rid, h, petal=0.0, dry=0.0, stone=0.0, soil=0.0, normal=None):
        if normal is not None:
            self.n[len(self.v)] = Vector(normal).normalized()
        self.v.append(Vector(p))
        self.uv.append((rid, h))
        self.col.append((petal, dry, stone, 1.0 - soil))
        return len(self.v) - 1

    def object(self, name, smooth=True):
        me = bpy.data.meshes.new(name)
        me.from_pydata(self.v, [], self.f)
        uvl = me.uv_layers.new(name="UVMap")
        cl = me.color_attributes.new(name="Col", type="FLOAT_COLOR", domain="CORNER")
        for poly in me.polygons:
            poly.use_smooth = smooth
            for li in poly.loop_indices:
                vi = me.loops[li].vertex_index
                uvl.data[li].uv = self.uv[vi]
                cl.data[li].color = self.col[vi]
        if self.n:
            me.update()
            auto = [v.normal.copy() for v in me.vertices]
            me.normals_split_custom_set_from_vertices([self.n.get(i, auto[i]) for i in range(len(auto))])
        ob = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(ob)
        return ob


def spine(root, out, length, start, droop, segs):
    """从根部起的拱形中脉：起始仰角 start，沿长度累计下垂 droop（弧度）。"""
    p = Vector(root)
    pts, dirs = [p.copy()], []
    for s in range(segs):
        t = (s + 0.5) / segs
        ang = start - droop * t ** 1.5
        d = out * math.cos(ang) + UP * math.sin(ang)
        dirs.append(d)
        p = p + d * (length / segs)
        pts.append(p.copy())
    dirs.append(dirs[-1])
    return pts, dirs


def blade(b, rng, root, azimuth, length, width, start, droop, segs, fold, dry, twist=0.0):
    """细长草叶：中脉下凹的 V 形截面（segs>2 时），梢部收尖并略扭转。"""
    out = Vector((math.cos(azimuth), math.sin(azimuth), 0))
    side = out.cross(UP).normalized()
    pts, dirs = spine(root, out, length, start, droop, segs)
    rid = rng.random()
    folded = fold and segs > 2
    rows = []
    for s in range(segs):
        t = s / segs
        w = width * 0.5 * min(1.0, 0.45 + 2.2 * t) * (1.0 - t ** 2.2)
        face = side.cross(dirs[s]).normalized()
        a = twist * t
        sd = side * math.cos(a) + face * math.sin(a)
        d = min(1.0, dry + (t * t * 0.6 if dry > 0 else 0.0))
        if folded:
            rows.append((b.vert(pts[s] - sd * w, rid, t, dry=d),
                         b.vert(pts[s] - face * w * 0.7, rid, t, dry=d),
                         b.vert(pts[s] + sd * w, rid, t, dry=d)))
        else:
            rows.append((b.vert(pts[s] - sd * w, rid, t, dry=d), b.vert(pts[s] + sd * w, rid, t, dry=d)))
    tip = b.vert(pts[segs], rid, 1.0, dry=min(1.0, dry * 1.6))
    for s in range(segs - 1):
        lo, hi = rows[s], rows[s + 1]
        for k in range(len(lo) - 1):
            b.f.append((lo[k], lo[k + 1], hi[k + 1], hi[k]))
    last = rows[-1]
    for k in range(len(last) - 1):
        b.f.append((last[k], last[k + 1], tip))


def leaf(b, rng, base, azimuth, length, width, tilt, droop, segs, dry=0.0, rid=None, lift=0.0):
    """阔叶：卵形、带中脉折痕与叶缘起伏。h 自叶柄 lift 起算。"""
    out = Vector((math.cos(azimuth), math.sin(azimuth), 0))
    side = out.cross(UP).normalized()
    pts, dirs = spine(base, out, length, tilt, droop, segs)
    rid = rng.random() if rid is None else rid
    rows = []
    for s in range(segs + 1):
        t = s / segs
        w = width * 0.5 * math.sin(math.pi * min(0.97, 0.08 + 0.9 * t)) ** 0.8
        face = side.cross(dirs[s]).normalized()
        wave = math.sin(t * 11.0 + rid * 20.0) * width * 0.05
        h = min(1.0, lift + t * (1.0 - lift))
        rows.append((b.vert(pts[s] - side * w + face * (w * 0.28 + wave), rid, h, dry=dry),
                     b.vert(pts[s], rid, h, dry=dry),
                     b.vert(pts[s] + side * w + face * (w * 0.28 - wave), rid, h, dry=dry)))
    for s in range(segs):
        lo, hi = rows[s], rows[s + 1]
        b.f.append((lo[0], lo[1], hi[1], hi[0]))
        b.f.append((lo[1], lo[2], hi[2], hi[1]))


def stem(b, rng, pts, radius, rid, h0, h1, dry=0.0, sides=3, wood=0.0):
    rings = []
    for i, p in enumerate(pts):
        t = i / (len(pts) - 1)
        r = radius * (1.0 - 0.55 * t)
        h = h0 + (h1 - h0) * t
        rings.append([b.vert(p + Vector((math.cos(k * math.tau / sides) * r, math.sin(k * math.tau / sides) * r, 0)),
                             rid, h, dry=dry, stone=wood) for k in range(sides)])
    for i in range(len(pts) - 1):
        for k in range(sides):
            j = (k + 1) % sides
            b.f.append((rings[i][k], rings[i][j], rings[i + 1][j], rings[i + 1][k]))


def disc_point(rng, radius):
    a, r = rng.random() * math.tau, math.sqrt(rng.random()) * radius
    return Vector((math.cos(a) * r, math.sin(a) * r, 0)), a


# ---------------------------------------------------------------- 各种类。lod: 0 近 1 中 2 远
def tussock(seed, lod, dry_bias=0.12, tall=1.0):
    rng = random.Random(seed)
    b = Build()
    count, segs, widen = ((120, 5, 1.0), (34, 3, 2.3), (11, 2, 4.4))[lod]
    for i in range(count):
        root, a = disc_point(rng, 0.085)
        spread = root.length / 0.085
        az = a + rng.uniform(-0.9, 0.9)
        length = rng.uniform(0.13, 0.36) * tall * (1.0 - 0.25 * spread * rng.random())
        start = math.radians(rng.uniform(62, 88) - 18 * spread)
        droop = math.radians(rng.uniform(25, 125))
        dry = rng.uniform(0.55, 1.0) if rng.random() < dry_bias else (rng.uniform(0.05, 0.3) if rng.random() < 0.3 else 0.0)
        blade(b, rng, root, az, length, rng.uniform(0.0036, 0.0070) * widen, start, droop, segs, lod == 0, dry,
              twist=rng.uniform(-1.4, 1.4))
    return b


def mat(seed, lod):
    """贴地矮草垫：大量短叶，铺开、半卧。"""
    rng = random.Random(seed)
    b = Build()
    count, segs, widen = ((150, 3, 1.0), (40, 2, 2.2), (14, 2, 3.8))[lod]
    for i in range(count):
        root, a = disc_point(rng, 0.20)
        dry = rng.uniform(0.4, 0.9) if rng.random() < 0.16 else 0.0
        blade(b, rng, root, rng.random() * math.tau, rng.uniform(0.045, 0.125), rng.uniform(0.0040, 0.0075) * widen,
              math.radians(rng.uniform(30, 82)), math.radians(rng.uniform(20, 90)), segs, False, dry)
    return b


def broadleaf(seed, lod):
    """车前草一类的莲座阔叶。"""
    rng = random.Random(seed)
    b = Build()
    count, segs = ((13, 6), (8, 3), (5, 2))[lod]
    for i in range(count):
        az = i * 2.39996 + rng.uniform(-0.3, 0.3)
        inner = i / count
        leaf(b, rng, (0, 0, 0.004 + inner * 0.012), az, rng.uniform(0.07, 0.15) * (1.0 - inner * 0.35),
             rng.uniform(0.032, 0.058) * (1.0 - inner * 0.25), math.radians(14 + 55 * inner), math.radians(rng.uniform(18, 55)), segs)
    return b


def clover(seed, lod):
    rng = random.Random(seed)
    b = Build()
    count, segs = ((34, 3), (14, 2), (6, 2))[lod]
    for i in range(count):
        root, _ = disc_point(rng, 0.15)
        height = rng.uniform(0.035, 0.095)
        lean, a = disc_point(rng, 0.025)
        top = root + lean + UP * height
        rid = rng.random()
        if lod == 0:
            stem(b, rng, [root, root + lean * 0.35 + UP * height * 0.55, top], 0.0014, rid, 0.0, 0.7)
        size = rng.uniform(0.016, 0.028) * (1.0 if lod == 0 else 1.5 if lod == 1 else 2.2)
        turn = rng.random() * math.tau
        for k in range(3):
            leaf(b, rng, top, turn + k * math.tau / 3, size, size * 1.15, math.radians(rng.uniform(-4, 20)),
                 math.radians(12), segs, rid=rid, lift=0.7)
    return b


def seedhead(seed, lod):
    """抽穗的高草茎，底部带几片长叶。"""
    rng = random.Random(seed)
    b = Build()
    base, bsegs, widen = ((34, 5, 1.0), (14, 3, 1.8), (6, 2, 3.0))[lod]
    for i in range(base):
        root, a = disc_point(rng, 0.05)
        blade(b, rng, root, a + rng.uniform(-0.8, 0.8), rng.uniform(0.10, 0.27), rng.uniform(0.0038, 0.0065) * widen,
              math.radians(rng.uniform(55, 84)), math.radians(rng.uniform(40, 120)), bsegs, lod == 0, 0.0)
    for i in range((13, 7, 4)[lod]):
        root, a = disc_point(rng, 0.05)
        out = Vector((math.cos(a), math.sin(a), 0))
        length = rng.uniform(0.32, 0.55)
        pts, dirs = spine(root, out, length, math.radians(rng.uniform(76, 89)), math.radians(rng.uniform(8, 40)), 5 if lod == 0 else 3)
        rid = rng.random()
        dry = rng.uniform(0.35, 0.8)
        stem(b, rng, pts, 0.0017 * (1.0, 1.6, 2.4)[lod], rid, 0.0, 0.9, dry=dry * 0.6)
        side = out.cross(UP).normalized()
        for k in range((16, 6, 3)[lod]):
            t = k / (16, 6, 3)[lod]
            at = pts[-1] - dirs[-1] * (0.085 * (1.0 - t))
            w = 0.0055 * (1.0 - t * 0.5) * (1.0, 1.7, 2.6)[lod]
            sgn = 1 if k % 2 == 0 else -1
            tipp = at + dirs[-1] * 0.017 + side * sgn * w * 1.6 + Vector((0, 0, rng.uniform(-0.003, 0.003)))
            p0 = b.vert(at, rid, 0.93, dry=dry)
            p1 = b.vert(at.lerp(tipp, 0.5) + side * sgn * w * 0.2 + dirs[-1] * w, rid, 0.97, dry=dry)
            p2 = b.vert(tipp, rid, 1.0, dry=dry)
            p3 = b.vert(at.lerp(tipp, 0.5) + side * sgn * w * 0.8 - dirs[-1] * w * 0.6, rid, 0.97, dry=dry)
            b.f.append((p0, p1, p2, p3))
    return b


def straw(seed, lod):
    """上一季的枯草：贴地倒伏。"""
    rng = random.Random(seed)
    b = Build()
    count, segs, widen = ((55, 4, 1.0), (18, 3, 2.2), (7, 2, 3.8))[lod]
    for i in range(count):
        root, a = disc_point(rng, 0.07)
        blade(b, rng, root, a + rng.uniform(-1.2, 1.2), rng.uniform(0.09, 0.24), rng.uniform(0.0030, 0.0058) * widen,
              math.radians(rng.uniform(12, 62)), math.radians(rng.uniform(15, 75)), segs, False,
              rng.uniform(0.75, 1.0), twist=rng.uniform(-2.0, 2.0))
    return b


def daisy(seed, lod):
    rng = random.Random(seed)
    b = Build()
    for i in range((22, 10, 5)[lod]):
        root, a = disc_point(rng, 0.09)
        blade(b, rng, root, a + rng.uniform(-1, 1), rng.uniform(0.07, 0.17), 0.0052 * (1.0, 2.0, 3.4)[lod],
              math.radians(rng.uniform(45, 80)), math.radians(rng.uniform(30, 90)), (4, 3, 2)[lod], False, 0.0)
    for f in range((7, 5, 3)[lod]):
        root, a = disc_point(rng, 0.10)
        lean, _ = disc_point(rng, 0.05)
        height = rng.uniform(0.12, 0.27)
        top = root + lean + UP * height
        rid = rng.random()
        stem(b, rng, [root, root + lean * 0.3 + UP * height * 0.55, top], 0.0014 * (1.0, 1.7, 2.6)[lod], rid, 0.0, 0.95)
        radius = rng.uniform(0.011, 0.018) * (1.0, 1.25, 1.6)[lod]
        petals = (11, 7, 5)[lod]
        for k in range(petals):
            ang = k * math.tau / petals
            d = Vector((math.cos(ang), math.sin(ang), 0))
            s = Vector((-d.y, d.x, 0)) * radius * 1.9 / petals
            p0 = b.vert(top, rid, 1.0, petal=1.0)
            p1 = b.vert(top + d * radius * 0.62 - s + UP * 0.0025, rid, 1.0, petal=1.0)
            p2 = b.vert(top + d * radius + UP * 0.001, rid, 1.0, petal=1.0)
            p3 = b.vert(top + d * radius * 0.62 + s + UP * 0.0025, rid, 1.0, petal=1.0)
            b.f.append((p0, p1, p2, p3))
        if lod < 2:
            c = b.vert(top + UP * 0.0065, rid, 1.0, petal=0.5)
            ring = [b.vert(top + Vector((math.cos(k * math.tau / 6), math.sin(k * math.tau / 6), 0)) * radius * 0.28 + UP * 0.003,
                           rid, 1.0, petal=0.5) for k in range(6)]
            for k in range(6):
                b.f.append((c, ring[k], ring[(k + 1) % 6]))
    return b


def pebbles(seed, lod):
    rng = random.Random(seed)
    b = Build()
    t = (1 + 5 ** 0.5) / 2
    ico = [Vector(v).normalized() for v in ((-1, t, 0), (1, t, 0), (-1, -t, 0), (1, -t, 0), (0, -1, t), (0, 1, t),
                                          (0, -1, -t), (0, 1, -t), (t, 0, -1), (t, 0, 1), (-t, 0, -1), (-t, 0, 1))]
    faces = ((0, 11, 5), (0, 5, 1), (0, 1, 7), (0, 7, 10), (0, 10, 11), (1, 5, 9), (5, 11, 4), (11, 10, 2), (10, 7, 6),
             (7, 1, 8), (3, 9, 4), (3, 4, 2), (3, 2, 6), (3, 6, 8), (3, 8, 9), (4, 9, 5), (2, 4, 11), (6, 2, 10), (8, 6, 7), (9, 8, 1))
    for i in range(11):
        centre, _ = disc_point(rng, 0.20)
        r = rng.uniform(0.007, 0.022) * (2.2 if i == 0 else 1.0)
        sx, sy, sz = rng.uniform(0.8, 1.35), rng.uniform(0.7, 1.1), rng.uniform(0.4, 0.7)
        yaw = rng.random() * math.tau
        rid = rng.random()
        ids = []
        for v in ico:
            k = 1.0 + noise.noise(v * 1.7 + Vector((rid * 31, 0, 0))) * 0.45
            x, y, z = v.x * sx * r * k, v.y * sy * r * k, v.z * sz * r * k
            p = centre + Vector((x * math.cos(yaw) - y * math.sin(yaw), x * math.sin(yaw) + y * math.cos(yaw), z + r * sz * 0.45))
            ids.append(b.vert(p, rid, max(0.0, v.z), stone=1.0))
        for f in faces:
            b.f.append(tuple(ids[i] for i in f))
    return b


# ---------------------------------------------------------------- 起伏与地上物
def ico(subdivisions):
    import bmesh
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=subdivisions, radius=1.0)
    bm.verts.ensure_lookup_table()
    verts = [v.co.copy() for v in bm.verts]
    faces = [tuple(v.index for v in f.verts) for f in bm.faces]
    bm.free()
    return verts, faces


def lump(b, rng, centre, radius, squash, subdivisions, rough, stone=0.0, soil=0.0, fine=0.45):
    verts, faces = ico(subdivisions)
    rid = rng.random()
    off = Vector((rid * 37.0, rid * 11.0, rid * 5.0))
    sx, sy = rng.uniform(0.8, 1.35), rng.uniform(0.7, 1.1)
    yaw = rng.random() * math.tau
    ids = []
    for v in verts:
        k = 1.0 + noise.noise(v * 1.3 + off) * rough + noise.noise(v * 3.4 + off) * rough * fine
        x, y, z = v.x * sx * radius * k, v.y * sy * radius * k, max(v.z, -0.45) * squash * radius * k
        p = Vector(centre) + Vector((x * math.cos(yaw) - y * math.sin(yaw), x * math.sin(yaw) + y * math.cos(yaw),
                                     z + radius * squash * 0.18))
        ids.append(b.vert(p, rid, max(0.0, v.z), stone=stone, soil=soil))
    for f in faces:
        b.f.append(tuple(ids[i] for i in f))


def boulder(seed, lod):
    """圆润的卵石状岩块（新海诚式：大块面、边缘柔和），旁带小石。"""
    rng = random.Random(seed)
    b = Build()
    sub = (5, 4, 3)[lod]
    size = rng.uniform(0.32, 0.46)
    lump(b, rng, (0, 0, 0), size, rng.uniform(0.62, 0.88), sub, 0.20, stone=1.0, fine=0.12)
    for i in range(rng.randint(2, 4)):
        at, _ = disc_point(rng, size * 1.9)
        lump(b, rng, at, size * rng.uniform(0.16, 0.36), 0.70, max(2, sub - 2), 0.22, stone=1.0, fine=0.1)
    return b


def clods(seed, lod):
    rng = random.Random(seed)
    b = Build()
    for i in range((22, 12)[min(lod, 1)]):
        at, _ = disc_point(rng, 0.45)
        lump(b, rng, at, rng.uniform(0.015, 0.055), 0.65, 2 if lod == 0 else 1, 0.5, soil=1.0)
    return b


# ---------------------------------------------------------------- 圆叶、叶团、灌木、乔木、茶丛
def tube(b, pts, r0, r1, rid, h0, h1, sides, wood=0.5, light=0.55):
    """圆滑渐细的枝干：环面随走向转动，末端收口。"""
    rings = []
    ref = Vector((1, 0, 0))
    for i, p in enumerate(pts):
        t = i / (len(pts) - 1)
        d = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        u = d.cross(ref)
        if u.length < 1e-3:
            u = d.cross(Vector((0, 1, 0)))
        u.normalize()
        v = d.cross(u).normalized()
        ref = u.cross(d).normalized()
        r = r0 + (r1 - r0) * t
        rings.append([b.vert(p + (u * math.cos(k * math.tau / sides) + v * math.sin(k * math.tau / sides)) * r,
                             rid, h0 + (h1 - h0) * t, dry=light, stone=wood) for k in range(sides)])
    for i in range(len(pts) - 1):
        for k in range(sides):
            j = (k + 1) % sides
            b.f.append((rings[i][k], rings[i][j], rings[i + 1][j], rings[i + 1][k]))
    end = b.vert(pts[-1] + (pts[-1] - pts[-2]).normalized() * r1, rid, h1, dry=light, stone=wood)
    for k in range(sides):
        b.f.append((rings[-1][k], rings[-1][(k + 1) % sides], end))


def curve(a, c, bend, segs):
    """a→c 的平滑弧线。"""
    mid = a.lerp(c, 0.5) + bend
    return [a.lerp(mid, t).lerp(mid.lerp(c, t), t) for t in (i / segs for i in range(segs + 1))]


def round_leaf(b, rng, at, facing, length, width, h, normal, detail):
    """圆头叶片：椭圆轮廓、沿中脉微卷；detail 决定轮廓点数。"""
    d = facing.normalized()
    side = d.cross(normal)
    side = side.normalized() if side.length > 1e-4 else d.orthogonal().normalized()
    lift = side.cross(d).normalized()
    if lift.dot(normal) < 0:
        lift = -lift
    rid = rng.random()

    def v(along, across, up):
        return b.vert(at + d * along * length + side * across * width + lift * up * width, rid, h, petal=0.15,
                      normal=(normal + side * across * 0.7 + d * (along - 0.5) * 0.35).normalized())

    steps = (6, 4, 2)[detail]
    left, right = [], []
    for i in range(1, steps + 1):
        t = i / (steps + 1)
        w = 0.5 * math.sin(math.pi * t ** 0.82) ** 0.72
        up = 0.10 + 0.12 * math.sin(math.pi * t)
        left.append(v(t, -w, up))
        right.append(v(t, w, up))
    root, tip = v(0.0, 0.0, 0.0), v(1.0, 0.0, 0.06)
    outline = [root] + right + [tip] + left[::-1]
    mid = v(0.5, 0.0, 0.0)
    for i in range(len(outline)):
        b.f.append((mid, outline[i], outline[(i + 1) % len(outline)]))


def random_unit(rng):
    z = rng.uniform(-1, 1)
    a = rng.random() * math.tau
    r = math.sqrt(1 - z * z)
    return Vector((r * math.cos(a), r * math.sin(a), z))


def core(b, rng, centre, radius, squash, subdivisions, canopy):
    """叶团内芯：圆润起伏的实体，保证叶团厚实、轮廓柔和。"""
    verts, faces = ico(subdivisions)
    rid = rng.random()
    off = Vector((rid * 23.0, rid * 41.0, rid * 7.0))
    ids = []
    for v in verts:
        k = 1.0 + noise.noise(v * 2.3 + off) * 0.38 + abs(noise.noise(v * 5.0 + off)) * 0.30
        p = centre + Vector((v.x * radius * k, v.y * radius * k, v.z * radius * squash * k))
        n = (v + (centre - canopy).normalized() * 0.55).normalized()
        ids.append(b.vert(p, rid, min(1.0, 0.55 + v.z * 0.3), petal=0.11, normal=n))
    for f in faces:
        b.f.append(tuple(ids[i] for i in f))


def puff(b, rng, centre, radius, canopy, leaves, leaf_size, detail, core_sub, core_fill=0.68, squash=0.82):
    """一团叶：内芯 + 外层圆叶。法线取叶团与整冠的朝向，打出新海诚式的整块明暗。"""
    if core_sub:
        core(b, rng, centre, radius * core_fill, squash, core_sub, canopy)
    for i in range(leaves):
        u = random_unit(rng)
        if u.z < -0.55:
            u.z = -u.z
        r = radius * rng.uniform(0.62, 1.12)
        at = centre + Vector((u.x * r, u.y * r, u.z * r * squash))
        at.z = max(0.02, at.z)
        normal = (u * 0.8 + (at - canopy).normalized() * 0.7 + Vector((0, 0, 0.25))).normalized()
        tangent = random_unit(rng).cross(u)
        facing = (tangent.normalized() + u * 0.35 + Vector((0, 0, -0.15))).normalized()
        size = leaf_size * rng.uniform(0.75, 1.2)
        round_leaf(b, rng, at, facing, size, size * rng.uniform(0.66, 0.82), min(1.0, 0.45 + at.z * 0.5), normal, detail)


def shrub(seed, lod, dead=False):
    """圆润的丛生灌木：几根浅色细干从根部分出，梢头托着叶团。dead=True 只剩枝。"""
    rng = random.Random(seed)
    b = Build()
    height = rng.uniform(0.75, 1.25)
    canopy = Vector((0, 0, height * 0.45))
    puffs = []
    stems = rng.randint(8, 11)
    for i in range(stems):
        a = i * math.tau / stems + rng.uniform(-0.3, 0.3)
        reach = rng.uniform(0.18, 0.52) * height
        top = Vector((math.cos(a) * reach, math.sin(a) * reach, height * rng.uniform(0.42, 0.92)))
        root = Vector((math.cos(a) * 0.03, math.sin(a) * 0.03, -0.02))
        pts = curve(root, top, Vector((math.cos(a) * -0.12, math.sin(a) * -0.12, 0.14)) * height, (8, 5, 3)[lod])
        if lod < 2 or dead:
            tube(b, pts, 0.014 * height, 0.004, rng.random(), 0.0, 0.7, (8, 5, 4)[lod], light=0.9 if dead else 0.55)
        if dead:
            for k in range(3):
                j = rng.randint(2, len(pts) - 1)
                tip = pts[j] + (random_unit(rng) + Vector((0, 0, 0.8))) * height * 0.14
                tube(b, curve(pts[j], tip, Vector((0, 0, 0.03)), (4, 3, 2)[lod]), 0.005, 0.0015, rng.random(), 0.4, 0.8, 4, light=0.9)
        puffs.append((top, height * rng.uniform(0.19, 0.27)))
    if dead:
        return b
    puffs.append((Vector((0, 0, height * 0.72)), height * 0.30))
    puffs.append((Vector((0, 0, height * 0.30)), height * 0.30))
    for centre, radius in puffs:
        puff(b, rng, centre, radius, canopy, (300, 80, 16)[lod], (0.046, 0.082, 0.16)[lod], (1, 2, 2)[lod], (3, 2, 2)[lod],
             core_fill=(0.48, 0.66, 0.84)[lod])
    return b


def deadbush(seed, lod):
    return shrub(seed, lod, dead=True)


def tree(seed, lod):
    """新海诚式阔叶乔木：弯曲主干分出几大枝，树冠由一团团叶云堆成。"""
    rng = random.Random(seed)
    b = Build()
    height = rng.uniform(5.0, 7.2)
    lean = Vector((rng.uniform(-0.4, 0.4), rng.uniform(-0.4, 0.4), 0))
    fork = Vector((lean.x * 0.5, lean.y * 0.5, height * rng.uniform(0.36, 0.46)))
    sides = (14, 8, 5)[lod]
    trunk = curve(Vector((0, 0, -0.35)), fork, Vector((-lean.x * 0.4, -lean.y * 0.4, 0)), (10, 6, 3)[lod])
    tube(b, trunk, height * 0.042, height * 0.024, rng.random(), 0.0, 0.1, sides, light=0.7)
    if lod == 0:
        for k in range(5):                                        # 根脚
            a = k * math.tau / 5 + rng.uniform(-0.3, 0.3)
            out = Vector((math.cos(a), math.sin(a), 0))
            tube(b, curve(Vector((0, 0, 0.30)), out * height * 0.09 + Vector((0, 0, -0.12)), out * 0.05, 5),
                 height * 0.022, 0.012, rng.random(), 0.0, 0.0, 7, light=0.7)
    canopy = Vector((lean.x, lean.y, height * 0.68))
    puffs = [(canopy + Vector((0, 0, height * 0.18)), height * 0.20)]
    limbs = rng.randint(5, 7)
    for i in range(limbs):
        a = i * math.tau / limbs + rng.uniform(-0.35, 0.35)
        reach = height * rng.uniform(0.22, 0.36)
        tip = canopy + Vector((math.cos(a) * reach, math.sin(a) * reach, height * rng.uniform(-0.12, 0.13)))
        tube(b, curve(trunk[-3], tip, Vector((0, 0, height * 0.10)), (9, 5, 3)[lod]), height * 0.022, 0.02, rng.random(),
             0.1, 0.5, max(4, sides - 5), light=0.7)
        puffs.append((tip, height * rng.uniform(0.15, 0.21)))
        if rng.random() < 0.6:
            inner = fork.lerp(tip, 0.62) + Vector((0, 0, height * 0.12))
            puffs.append((inner, height * rng.uniform(0.13, 0.17)))
    for centre, radius in puffs:
        puff(b, rng, centre, radius, canopy, (430, 90, 12)[lod], (0.135, 0.27, 0.55)[lod], (1, 2, 2)[lod], (3, 2, 2)[lod],
             core_fill=(0.50, 0.70, 0.95)[lod], squash=0.74)
    return b


def teabush(seed, lod):
    """修剪过的茶垄一段（长 8 m）：圆顶连绵的茶丛。长轴沿 Y。"""
    rng = random.Random(seed)
    b = Build()
    count = 13
    for i in range(count):
        y = -4.0 + (i + 0.5) * 8.0 / count + rng.uniform(-0.08, 0.08)
        centre = Vector((rng.uniform(-0.07, 0.07), y, rng.uniform(0.34, 0.44)))
        puff(b, rng, centre, rng.uniform(0.44, 0.54), Vector((0, y, 0.0)), (320, 60, 0)[lod], (0.064, 0.12, 0.2)[lod],
             (1, 2, 2)[lod], (4, 3, 1)[lod], core_fill=(0.66, 0.82, 1.0)[lod], squash=0.72)
    return b


def fallen(seed, lod):
    """落叶：几片卷边的枯叶平躺在地上（colour r=0.35 为落叶色）。"""
    rng = random.Random(seed)
    b = Build()
    for i in range(rng.randint(3, 6)):
        at, _ = disc_point(rng, 0.38)
        a = rng.random() * math.tau
        d = Vector((math.cos(a), math.sin(a), 0))
        side = Vector((-d.y, d.x, 0))
        length = rng.uniform(0.055, 0.095)
        curl = rng.uniform(0.15, 0.45)
        rid = rng.random()
        steps = (7, 4)[min(lod, 1)]
        spine, left, right = [], [], []
        for k in range(steps + 1):
            t = k / steps
            w = 0.34 * math.sin(math.pi * min(0.999, t ** 0.8)) ** 0.8
            z = 0.012 + length * 0.12 * math.sin(math.pi * t)
            c = Vector((at[0], at[1], z)) + d * (t - 0.5) * length
            spine.append(b.vert(c, rid, 0.5, petal=0.35, normal=Vector((0, 0, 1))))
            for sign, out in ((-1, left), (1, right)):
                out.append(b.vert(c + side * sign * w * length + Vector((0, 0, curl * w * length)), rid, 0.8, petal=0.35,
                                  normal=(Vector((0, 0, 1)) - side * sign * curl).normalized()))
        for k in range(steps):
            b.f.append((spine[k], spine[k + 1], left[k + 1], left[k]))
            b.f.append((spine[k], right[k], right[k + 1], spine[k + 1]))
    return b


def branch(seed, lod):
    rng = random.Random(seed)
    b = Build()

    def limb(start, angle, length, radius, depth):
        pts = [Vector(start)]
        a = angle
        for s in range(4):
            a += rng.uniform(-0.35, 0.35)
            pts.append(pts[-1] + Vector((math.cos(a), math.sin(a), rng.uniform(-0.08, 0.10))) * (length / 4))
        for p in pts:
            p.z = max(radius * 0.6, p.z)
        stem(b, rng, pts, radius, rng.random(), 0.0, 0.0, sides=(7, 5, 3)[lod], wood=0.5)
        if depth > 0 and lod < 2:
            for k in range(3):
                j = rng.randint(1, 3)
                limb(pts[j], a + rng.choice((-1, 1)) * rng.uniform(0.5, 1.2), length * 0.45, radius * 0.45, depth - 1)

    limb((-0.5, 0, 0.04), rng.uniform(-0.2, 0.2), rng.uniform(0.9, 1.6), rng.uniform(0.028, 0.048), 2)
    return b


def stump(seed, lod):
    rng = random.Random(seed)
    b = Build()
    sides = (22, 12, 8)[lod]
    radius = rng.uniform(0.16, 0.24)
    height = rng.uniform(0.22, 0.40)
    rid = rng.random()
    levels = ((0.0, 1.55), (0.12, 1.15), (0.55, 1.0), (1.0, 0.94))
    rings = []
    for z, k in levels:
        ring = []
        for i in range(sides):
            a = i * math.tau / sides
            groove = 1.0 + noise.noise(Vector((math.cos(a) * 3.0, math.sin(a) * 3.0, seed))) * (0.35 if z < 0.2 else 0.14)
            jag = rng.uniform(-0.03, 0.05) if z == 1.0 else 0.0
            ring.append(b.vert((math.cos(a) * radius * k * groove, math.sin(a) * radius * k * groove, z * height + jag - 0.02),
                               rid, 0.0, stone=0.5))
        rings.append(ring)
    for r in range(len(levels) - 1):
        for i in range(sides):
            j = (i + 1) % sides
            b.f.append((rings[r][i], rings[r][j], rings[r + 1][j], rings[r + 1][i]))
    top = b.vert((0, 0, height - 0.015), rid, 0.0, dry=0.8)
    cut = [b.vert(b.v[i], rid, 0.0, dry=0.8) for i in rings[-1]]
    for i in range(sides):
        b.f.append((top, cut[i], cut[(i + 1) % sides]))
    return b


KINDS = [
    # 名称, 生成函数, 变体种子
    ("tussock", tussock, (11, 12, 13)),
    ("mat", mat, (21, 22)),
    ("broadleaf", broadleaf, (31, 32)),
    ("clover", clover, (41,)),
    ("seedhead", seedhead, (51, 52)),
    ("straw", straw, (61,)),
    ("daisy", daisy, (71,)),
    ("pebbles", pebbles, (81, 82)),
    ("boulder", boulder, (91, 92, 93)),
    ("clods", clods, (111,)),
    ("fallen", fallen, (171, 172)),
    ("shrub", shrub, (121, 122, 123)),
    ("deadbush", deadbush, (131,)),
    ("branch", branch, (141, 142)),
    ("stump", stump, (151,)),
    ("tree", tree, (201, 202, 203)),
    ("teabush", teabush, (301, 302)),
]


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    objects = []
    for name, make, seeds in KINDS:
        for variant, seed in enumerate(seeds):
            for lod in range(1 if name == "pebbles" else 3):
                ob = make(seed, lod).object(f"VEG_{name}_{variant}_L{lod}", smooth=True)
                objects.append(ob)
                print(f"{ob.name}: tris={sum(len(p.vertices) - 2 for p in ob.data.polygons)}")
    OUT.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    for ob in objects:
        ob.select_set(True)
    bpy.ops.export_scene.fbx(
        filepath=str(OUT), use_selection=True, axis_forward="-Z", axis_up="Y", apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL", bake_space_transform=True, object_types={"MESH"},
        mesh_smooth_type="FACE", colors_type="LINEAR", add_leaf_bones=False, bake_anim=False)
    print("WUFENG_VEGETATION_OK", OUT)


main()
