"""巫峰线草本植被套件：短草、长草、耐旱草、阔叶杂草、抽穗草和野花，供 WufengGrassField 实例化。
树、灌木、石子、土块、落叶仍在 build_wufeng_vegetation.py 的套件里，这里不动它们。

顶点约定（AnimeMeadow 着色器读取）：
  uv0 = (叶片随机数, 自根到梢 0..1)
  uv1 = (半宽向量 x, y)  uv2 = (半宽向量 z, 横向位置 -1..1)    半宽向量用 Unity 的物体坐标，着色器靠它把细叶撑到至少一个像素
  color = (花瓣 1 / 花心 0.5, 枯黄程度, 露天程度 0 丛心根部 .. 1 外缘, 1)
命名：VEG_<种类>_<变体>_L<细节级 0..2>

用法：blender --background --python-exit-code 1 --python tools/world_assets/build_wufeng_grass.py
"""
import math
import os
import random
from pathlib import Path

import bpy
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets" / "Resources" / "Vegetation" / "WF_Grass_Kit.fbx"
UP = Vector((0, 0, 1))
LEAN = Vector((1, 0, 0))
# 近景资产两档：普通细节层级 0 沿用第二轮的面数预算；微观档（老鼠视角，将来按需加载）可以更精细。
# MICRO_KINDS：哪些种类这一次按微观档做（默认空；环境变量 GRASS_MICRO_KINDS 逗号分隔，或 all）
MICRO_KINDS = set()
CURRENT = ""


def M(lod):
    return lod == 0 and CURRENT in MICRO_KINDS
          # 整丛偏向 +X，游戏里按一片地的走向转，草就顺着一个大方向长


def to_unity(v):
    return (-v.x, v.z, -v.y)


class Build:
    def __init__(self):
        self.v, self.f, self.uv, self.side, self.col = [], [], [], [], []

    def vert(self, p, rid, h, side=Vector((0, 0, 0)), across=0.0, petal=0.0, dry=0.0, open_=1.0):
        self.v.append(Vector(p))
        self.uv.append((rid, h))
        self.side.append((to_unity(side), across))
        self.col.append((petal, dry, open_, 1.0))
        return len(self.v) - 1

    def object(self, name):
        me = bpy.data.meshes.new(name)
        me.from_pydata(self.v, [], self.f)
        for n in ("UVMap", "UVSide", "UVAcross"):
            me.uv_layers.new(name=n)
        layers = [me.uv_layers[n] for n in ("UVMap", "UVSide", "UVAcross")]
        cl = me.color_attributes.new(name="Col", type="FLOAT_COLOR", domain="CORNER")
        for poly in me.polygons:
            poly.use_smooth = True
            for li in poly.loop_indices:
                vi = me.loops[li].vertex_index
                s, across = self.side[vi]
                layers[0].data[li].uv = self.uv[vi]
                layers[1].data[li].uv = (s[0], s[1])
                layers[2].data[li].uv = (s[2], across)
                cl.data[li].color = self.col[vi]
        ob = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(ob)
        return ob


def arch(root, out, length, start, droop, segs, kink=0.0, swing=0.0):
    """拱形中脉：起始仰角 start，累计下垂 droop；kink 让叶片在中段折一下，swing 让走向偏转。"""
    p = Vector(root)
    pts, dirs = [p.copy()], []
    for s in range(segs):
        t = (s + 0.5) / segs
        angle = start - droop * t ** 1.8 - (kink * min(1.0, (t - 0.55) * 5.0) if t > 0.55 else 0.0)
        turn = swing * t * t
        flat = Vector((out.x * math.cos(turn) - out.y * math.sin(turn), out.x * math.sin(turn) + out.y * math.cos(turn), 0))
        d = flat * math.cos(angle) + UP * math.sin(angle)
        dirs.append(d)
        p = p + d * (length / segs)
        p.z = max(p.z, 0.006)
        pts.append(p.copy())
    dirs.append(dirs[-1])
    return pts, dirs


def blade(b, rng, root, azimuth, length, width, start, droop, segs, folded, dry=0.0, open_=1.0, twist=0.0, kink=0.0,
          swing=0.0, belly=0.35):
    """一片草叶：根部略窄、中下段最宽、梢部收尖；近处带中脉折痕。"""
    out = Vector((math.cos(azimuth), math.sin(azimuth), 0))
    side = out.cross(UP).normalized()
    pts, dirs = arch(root, out, length, start, droop, segs, kink, swing)
    rid = rng.random()
    rows = []
    for s in range(segs):
        t = s / segs
        # 窄根、中下段最宽、整段缓缓收成尖：不是一条等宽的纸带
        w = width * 0.5 * (0.55 + 0.45 * math.sin(math.pi * 0.5 * min(1.0, t / 0.30))) * (1.0 - t ** 1.6) ** 0.85
        face = side.cross(dirs[s]).normalized()
        a = twist * t
        sd = side * math.cos(a) + face * math.sin(a)
        d = min(1.0, dry + (t * t * 0.45 if dry > 0.05 else 0.0))
        o = open_ * (0.60 + 0.40 * min(1.0, t * 1.9))                     # 根部挤在一起，见天少
        if folded:
            rows.append((b.vert(pts[s] - sd * w, rid, t, -sd * w, -1, dry=d, open_=o),
                         b.vert(pts[s] - face * w * 0.55 * (1.0 - 0.6 * t), rid, t, dry=d, open_=o * 0.92),
                         b.vert(pts[s] + sd * w, rid, t, sd * w, 1, dry=d, open_=o)))
        else:
            rows.append((b.vert(pts[s] - sd * w, rid, t, -sd * w, -1, dry=d, open_=o),
                         b.vert(pts[s] + sd * w, rid, t, sd * w, 1, dry=d, open_=o)))
    tip = b.vert(pts[segs], rid, 1.0, dry=min(1.0, dry * 1.5), open_=open_)
    for s in range(segs - 1):
        lo, hi = rows[s], rows[s + 1]
        for k in range(len(lo) - 1):
            b.f.append((lo[k], lo[k + 1], hi[k + 1], hi[k]))
    for k in range(len(rows[-1]) - 1):
        b.f.append((rows[-1][k], rows[-1][k + 1], tip))


def disc(rng, radius):
    a, r = rng.random() * math.tau, math.sqrt(rng.random()) * radius
    return Vector((math.cos(a) * r, math.sin(a) * r, 0)), a


def grain(rng, azimuth, pull):
    """把叶片朝向往整丛的走向拉一点。"""
    d = Vector((math.cos(azimuth), math.sin(azimuth), 0)) + LEAN * pull * rng.random()
    return math.atan2(d.y, d.x)


def tuft(b, rng, centre, count, radius, length, width, start, droop, segs, folded, dry_share, pull, open_=1.0, bent=0.06):
    for i in range(count):
        root, a = disc(rng, radius)
        spread = min(1.0, root.length / radius)
        az = grain(rng, a + rng.uniform(-1.0, 1.0), pull)
        reach = rng.uniform(*length) * (1.0 - 0.28 * spread * rng.random())
        dry = rng.uniform(0.45, 0.95) if rng.random() < dry_share else 0.0
        wide = rng.uniform(*width) * (1.35 if rng.random() < 0.16 else 1.0)      # 宽窄不一
        blade(b, rng, centre + root, az, reach, wide, math.radians(rng.uniform(*start) - 22 * spread),
              math.radians(rng.uniform(*droop)), segs, folded, dry, open_ * (0.62 + 0.38 * spread),
              twist=rng.uniform(-0.9, 0.9), kink=rng.uniform(0.3, 0.6) if rng.random() < bent else 0.0,
              swing=rng.uniform(-0.55, 0.55))


def long_grass(seed, lod):
    """自然弯曲的长草：一丛里有直立的、拱垂的、折下来的，根部垫一圈短叶。"""
    rng = random.Random(seed)
    b = Build()
    count, segs, widen = (((62, 8, 1.0) if M(lod) else (70, 6, 1.0)), (26, 3, 2.1), (10, 2, 3.9))[lod]
    tuft(b, rng, Vector((0, 0, 0)), count, 0.06 if M(lod) else 0.068, (0.15, 0.39), (0.0068 * widen, 0.0118 * widen), (55, 88), (20, 135),
         segs, lod == 0, 0.07, 0.8, bent=0.015)
    if lod < 2:                                                   # 丛脚铺开的短叶：接住地面，不露出一排光杆
        tuft(b, rng, Vector((0, 0, 0)), (44, 10)[lod], 0.13, (0.05, 0.15), (0.0065 * widen, 0.0105 * widen), (14, 62), (15, 80),
             2, False, 0.20, 0.3, open_=0.9)
    return b


def short_grass(seed, lod):
    """低矮短草：几小撮挨着，撮间露地，不是一张均匀的毯子。"""
    rng = random.Random(seed)
    b = Build()
    count, segs, widen = ((21, 3, 1.0), (7, 2, 2.2), (3, 2, 3.8))[lod]
    for k in range(7):
        centre, _ = disc(rng, 0.19)
        tuft(b, rng, centre, int(count * rng.uniform(0.7, 1.35)), 0.045, (0.045, 0.12), (0.0058 * widen, 0.0098 * widen),
             (45, 85), (20, 110), segs, lod == 0, 0.10, 0.5)
    return b


def drought(seed, lod):
    """耐旱草（变体 0）：矮而硬的灰黄绿丛；枯草（变体 1）：上一季倒伏的草。"""
    rng = random.Random(seed)
    b = Build()
    if seed == 61:
        count, segs, widen = ((62, 4, 1.0), (22, 3, 1.9), (9, 2, 3.4))[lod]
        for i in range(count):
            root, a = disc(rng, 0.065)
            blade(b, rng, root, grain(rng, a + rng.uniform(-0.7, 0.7), 0.4), rng.uniform(0.09, 0.23),
                  rng.uniform(0.0048, 0.0075) * widen, math.radians(rng.uniform(42, 84)), math.radians(rng.uniform(8, 55)),
                  segs, False, rng.uniform(0.3, 0.8), 0.9, twist=rng.uniform(-1.5, 1.5))
    else:
        count, segs, widen = ((46, 4, 1.0), (17, 3, 1.9), (7, 2, 3.4))[lod]
        for i in range(count):
            root, a = disc(rng, 0.08)
            blade(b, rng, root, grain(rng, a + rng.uniform(-1.1, 1.1), 1.2), rng.uniform(0.09, 0.23),
                  rng.uniform(0.0045, 0.0072) * widen, math.radians(rng.uniform(12, 55)), math.radians(rng.uniform(15, 70)),
                  segs, False, rng.uniform(0.75, 1.0), 0.85, twist=rng.uniform(-2.0, 2.0))
    return b


def leaf(b, rng, base, azimuth, length, width, tilt, droop, segs, shape="oval", dry=0.0, rid=None, lift=0.0, open_=1.0):
    """阔叶：卵形、披针形或心形小叶，带中脉折痕和叶缘起伏。"""
    out = Vector((math.cos(azimuth), math.sin(azimuth), 0))
    side = out.cross(UP).normalized()
    pts, dirs = arch(base, out, length, tilt, droop, segs)
    rid = rng.random() if rid is None else rid
    rows = []
    for s in range(segs + 1):
        t = s / segs
        if shape == "heart":                      # 三叶草小叶：端部宽而内凹
            w = width * 0.5 * math.sin(math.pi * min(0.97, 0.05 + 0.92 * t)) ** 0.55          # 圆润的心形小叶，不是多边形
        elif shape == "lance":
            w = width * 0.5 * math.sin(math.pi * min(0.985, 0.05 + 0.93 * t)) ** 1.1
        else:
            w = width * 0.5 * math.sin(math.pi * min(0.96, 0.07 + 0.9 * t)) ** 0.72
        face = side.cross(dirs[s]).normalized()
        wave = math.sin(t * 11.0 + rid * 20.0) * width * (0.10 if shape == "heart" else 0.05)
        h = min(1.0, lift + t * (1.0 - lift))
        o = open_ * (0.45 + 0.55 * min(1.0, t * 2.0))
        notch = (0.11 if s == segs else 0.035 if s == segs - 1 else 0.0) if shape == "heart" else 0.0     # 叶端中间的小凹口
        at = pts[s] - dirs[s] * length * notch
        cup = 0.62 if shape == "heart" else 0.24                      # 三叶草小叶：两边向上卷起，像浅勺
        rows.append((b.vert(pts[s] - side * w + face * (w * cup + wave), rid, h, -side * w, -1, dry=dry, open_=o),
                     b.vert(at, rid, h, dry=dry, open_=o * 0.92),
                     b.vert(pts[s] + side * w + face * (w * cup - wave), rid, h, side * w, 1, dry=dry, open_=o)))
    for s in range(segs):
        lo, hi = rows[s], rows[s + 1]
        b.f.append((lo[0], lo[1], hi[1], hi[0]))
        b.f.append((lo[1], lo[2], hi[2], hi[1]))


def stalk(b, pts, radius, rid, h0, h1, dry=0.0):
    """细茎：两片交叉的窄带，靠半宽向量保证远处不断线。"""
    for turn in (0.0, math.pi / 2):
        side = Vector((math.cos(turn), math.sin(turn), 0))
        rows = []
        for i, p in enumerate(pts):
            t = i / (len(pts) - 1)
            w = radius * (1.0 - 0.45 * t)
            h = h0 + (h1 - h0) * t
            rows.append((b.vert(p - side * w, rid, h, -side * w, -1, dry=dry, open_=0.4 + 0.6 * t),
                         b.vert(p + side * w, rid, h, side * w, 1, dry=dry, open_=0.4 + 0.6 * t)))
        for i in range(len(pts) - 1):
            b.f.append((rows[i][0], rows[i][1], rows[i + 1][1], rows[i + 1][0]))


def broadleaf(seed, lod):
    """阔叶杂草：变体 0 车前草莲座，变体 1 披针叶、略高、叶子朝一边。"""
    rng = random.Random(seed)
    b = Build()
    count, segs = ((13, 6), (8, 3), (5, 2))[lod]
    tall = seed != 31
    for i in range(count):
        az = i * 2.39996 + rng.uniform(-0.3, 0.3)
        inner = i / count
        if tall:
            leaf(b, rng, (0, 0, 0.006 + inner * 0.03), grain(rng, az, 0.5), rng.uniform(0.09, 0.19) * (1.0 - inner * 0.3),
                 rng.uniform(0.022, 0.036), math.radians(30 + 48 * inner), math.radians(rng.uniform(35, 90)), segs, "lance",
                 open_=0.6 + 0.4 * inner)
        else:
            leaf(b, rng, (0, 0, 0.004 + inner * 0.012), az, rng.uniform(0.07, 0.15) * (1.0 - inner * 0.35),
                 rng.uniform(0.036, 0.064) * (1.0 - inner * 0.25), math.radians(12 + 52 * inner), math.radians(rng.uniform(18, 55)),
                 segs, open_=0.6 + 0.4 * inner)
    return b


def clover(seed, lod):
    """三叶草一类的匍匐阔叶杂草：叶有大有小，高低错开，夹几根细草。"""
    rng = random.Random(seed)
    b = Build()
    count, segs = (((20, 8) if M(lod) else (24, 5)), (13, 2), (6, 2))[lod]
    for i in range(count):
        root, _ = disc(rng, 0.15)
        inner = 1.0 - root.length / 0.15
        height = rng.uniform(0.025, 0.06) + 0.05 * inner * rng.random()
        lean, _ = disc(rng, 0.025)
        top = root + lean + UP * height
        rid = rng.random()
        if lod == 0:
            stalk(b, [root, root + lean * 0.35 + UP * height * 0.55, top], 0.0012, rid, 0.0, 0.5)
        size = rng.uniform(0.012, 0.030) * (1.0, 1.45, 2.1)[lod]
        turn = rng.random() * math.tau
        for k in range(3):
            leaf(b, rng, top, turn + k * math.tau / 3, size, size * 1.1, math.radians(rng.uniform(-6, 22)),
                 math.radians(14), segs, "heart", rid=rid, lift=0.55, open_=0.55 + 0.45 * min(1.0, height / 0.07))
    if lod < 2:
        tuft(b, rng, Vector((0, 0, 0)), (14, 5)[lod], 0.12, (0.05, 0.12), (0.004 * (1 + lod), 0.007 * (1 + lod)), (50, 85),
             (20, 100), 2, False, 0.1, 0.5, open_=0.8)
    return b


def seedhead(seed, lod):
    """抽穗的高草：弯垂的细茎，穗由一簇簇小穗组成。"""
    rng = random.Random(seed)
    b = Build()
    base, segs, widen = ((24, 5, 1.0), (11, 3, 1.8), (5, 2, 3.0))[lod]
    tuft(b, rng, Vector((0, 0, 0)), base, 0.05, (0.10, 0.28), (0.0065 * widen, 0.011 * widen), (55, 84), (35, 120), segs,
         lod == 0, 0.05, 0.6)
    for i in range((9, 6, 4)[lod]):
        root, a = disc(rng, 0.05)
        az = grain(rng, a, 0.8)
        out = Vector((math.cos(az), math.sin(az), 0))
        pts, dirs = arch(root, out, rng.uniform(0.30, 0.52), math.radians(rng.uniform(74, 89)), math.radians(rng.uniform(10, 55)),
                         5 if lod == 0 else 3)
        rid = rng.random()
        dry = rng.uniform(0.3, 0.7)
        stalk(b, pts, 0.0013, rid, 0.0, 0.9, dry=dry * 0.6)
        side = out.cross(UP).normalized()
        n = (11, 6, 3)[lod]
        for k in range(n):
            t = k / n
            at = pts[-1] - dirs[-1] * (0.075 * (1.0 - t)) + side * rng.uniform(-0.006, 0.006) \
                + Vector((0, 0, rng.uniform(-0.005, 0.005)))
            w = rng.uniform(0.0022, 0.0038) * (1.0, 1.7, 2.6)[lod]
            tip = at + (dirs[-1] * 0.8 + side * rng.uniform(-0.6, 0.6) + UP * rng.uniform(-0.3, 0.3)).normalized() * w * 4.2
            mid = at.lerp(tip, 0.45)
            across = (tip - at).cross(out).normalized() * w
            ids = (b.vert(at, rid, 0.93, dry=dry), b.vert(mid + across, rid, 0.97, dry=dry),     # 小穗不撑宽，远处不成亮点
                   b.vert(tip, rid, 1.0, dry=dry), b.vert(mid - across, rid, 0.97, dry=dry))
            b.f.append(ids)
    return b


def flowers(seed, lod):
    """野花：变体 0 小雏菊（细长花瓣），变体 1 五瓣小花成簇。花色在着色器里按地段取白、黄、蓝。"""
    rng = random.Random(seed)
    b = Build()
    tuft(b, rng, Vector((0, 0, 0)), (20, 9, 5)[lod], 0.085, (0.06, 0.16), (0.005 * (1.0, 1.9, 3.0)[lod], 0.009 * (1.0, 1.9, 3.0)[lod]),
         (45, 82), (25, 95), (4, 3, 2)[lod], False, 0.05, 0.4, open_=0.9)
    daisy = seed == 71
    for f in range(((7, 5, 3) if daisy else (6, 4, 3))[lod]):
        root, _ = disc(rng, 0.10)
        lean, _ = disc(rng, 0.055)
        height = rng.uniform(0.10, 0.26)
        top = root + lean + UP * height
        rid = rng.random()
        if lod == 0:                                              # 花茎：二次曲线，顶端微微点头
            ctrl = root + lean * 0.15 + UP * height * 0.62
            curve = [(root * (1 - t) ** 2 + ctrl * (2 * t * (1 - t)) + top * t * t)
                     for t in ((0.0, 0.25, 0.5, 0.75, 1.0) if M(lod) else (0.0, 1 / 3, 2 / 3, 1.0))]
            stalk(b, curve, 0.0013, rid, 0.0, 0.8)
        else:
            stalk(b, [root, root + lean * 0.3 + UP * height * 0.55, top], 0.0012, rid, 0.0, 0.8)
        tip_n = (UP + Vector((rng.uniform(-0.5, 0.5), rng.uniform(-0.5, 0.5), 0))).normalized()     # 花盘各朝各的
        u = tip_n.orthogonal().normalized()
        v = tip_n.cross(u)
        heads = [(top, 1.0)] if daisy else [(top, 1.0)] + [(top + u * rng.uniform(-0.018, 0.018) + v * rng.uniform(-0.018, 0.018)
                                                              - tip_n * rng.uniform(0.0, 0.012), 0.8) for _ in range((2, 1, 0)[lod])]
        for centre, scale in heads:
            radius = rng.uniform(0.011, 0.017) * (1.0 if daisy else 0.72) * scale * (1.0, 1.25, 1.6)[lod]
            petals = (11, 7, 5)[lod] if daisy else 5
            for k in range(petals):
                ang = k * math.tau / petals + rid * 3.0
                d = u * math.cos(ang) + v * math.sin(ang)
                if lod == 0:
                    # 近处：花瓣有根、有弧度，中段最宽、尖端圆润，整朵像浅杯
                    across = tip_n.cross(d)
                    W = radius * (math.tau / petals * 0.40 if daisy else 0.56)
                    if M(lod):
                        prof = ((0.12, 0.22, 0.0), (0.45, 0.62, 0.0020), (0.78, 0.56, 0.0034), (0.95, 0.30, 0.0036)) if daisy \
                            else ((0.10, 0.18, 0.0), (0.38, 0.75, 0.0022), (0.72, 0.92, 0.0038), (0.94, 0.55, 0.0040))
                    else:                                 # 普通档：两排就够，仍有根、中段宽、尖端收圆
                        prof = ((0.42, 0.66, 0.0020), (0.80, 0.52, 0.0034)) if daisy else ((0.40, 0.78, 0.0022), (0.80, 0.86, 0.0038))
                    pairs = []
                    for r_, w_, l_ in prof:
                        base = centre + d * radius * r_ + tip_n * l_
                        pairs.append((b.vert(base - across * W * w_ + tip_n * (W * w_ * 0.10), rid, 1.0, petal=1.0),
                                      b.vert(base + across * W * w_ + tip_n * (W * w_ * 0.10), rid, 1.0, petal=1.0)))
                    tipv = b.vert(centre + d * radius + tip_n * (0.0036 if daisy else 0.0040), rid, 1.0, petal=1.0)
                    root_v = b.vert(centre + tip_n * 0.0006, rid, 1.0, petal=1.0)
                    b.f.append((root_v, pairs[0][0], pairs[0][1]))
                    for i in range(len(pairs) - 1):
                        b.f.append((pairs[i][0], pairs[i][1], pairs[i + 1][1], pairs[i + 1][0]))
                    b.f.append((pairs[-1][0], pairs[-1][1], tipv))
                    continue
                s = tip_n.cross(d) * radius * (1.9 / petals if daisy else 0.30)
                ids = (b.vert(centre, rid, 1.0, petal=1.0),
                       b.vert(centre + d * radius * (0.65 if daisy else 0.8) - s + tip_n * 0.002, rid, 1.0, petal=1.0),
                       b.vert(centre + d * radius + tip_n * 0.001, rid, 1.0, petal=1.0),
                       b.vert(centre + d * radius * (0.65 if daisy else 0.8) + s + tip_n * 0.002, rid, 1.0, petal=1.0))
                b.f.append(ids)
            if lod < 2:
                heart = radius * (0.28 if daisy else 0.2)
                dome = 0.0068 if lod == 0 else 0.0045
                c = b.vert(centre + tip_n * dome, rid, 1.0, petal=0.5)
                ring = [b.vert(centre + (u * math.cos(k * math.tau / 6) + v * math.sin(k * math.tau / 6)) * heart + tip_n * (dome * 0.62),
                               rid, 1.0, petal=0.5) for k in range(6)]
                for k in range(6):
                    b.f.append((c, ring[k], ring[(k + 1) % 6]))
            if lod == 0:
                # 花萼：花盘下面一圈绿色小尖，接到花茎
                apex = b.vert(centre - tip_n * 0.011, rid, 0.92)
                cup_ring = [b.vert(centre - tip_n * 0.0016 + (u * math.cos(k * math.tau / 5 + 0.3) + v * math.sin(k * math.tau / 5 + 0.3)) * radius * 0.34,
                                   rid, 0.97) for k in range(5)]
                for k in range(5):
                    b.f.append((apex, cup_ring[(k + 1) % 5], cup_ring[k]))
    return b


KINDS = (("tussock", long_grass, (11, 12, 13)), ("mat", short_grass, (21, 22)), ("straw", drought, (61, 62)),
         ("broadleaf", broadleaf, (31, 32)), ("clover", clover, (41, 42)), ("seedhead", seedhead, (51, 52)),
         ("daisy", flowers, (71, 72)))


def main():
    global CURRENT, MICRO_KINDS
    bpy.ops.wm.read_factory_settings(use_empty=True)
    wanted = os.environ.get("GRASS_MICRO_KINDS", "")
    micro_file = os.environ.get("GRASS_MICRO_FILE") == "1"           # 另存一份只含细节层级 0 的微观档
    MICRO_KINDS = {k for k, _, _ in KINDS} if (wanted == "all" or micro_file) else {k for k in wanted.split(",") if k}
    out = (ROOT / "Assets" / "Models" / "Vegetation" / "WF_Grass_Micro.fbx") if micro_file else OUT
    objects = []
    for name, make, seeds in KINDS:
        CURRENT = name
        for variant, seed in enumerate(seeds):
            for lod in range(1 if micro_file else 3):
                ob = make(seed, lod).object(f"VEG_{name}_{variant}_L{lod}")
                objects.append(ob)
                print(f"GRASS_TRIS {ob.name} {sum(len(p.vertices) - 2 for p in ob.data.polygons)}")
    bpy.ops.object.select_all(action="DESELECT")
    for ob in objects:
        ob.select_set(True)
    bpy.ops.export_scene.fbx(
        filepath=str(out), use_selection=True, axis_forward="-Z", axis_up="Y", apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL", bake_space_transform=True, object_types={"MESH"},
        mesh_smooth_type="FACE", colors_type="LINEAR", add_leaf_bones=False, bake_anim=False)
    print("WUFENG_GRASS_OK", out)


main()
