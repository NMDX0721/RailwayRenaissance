"""巫峰线灌木套件：低矮匍匐型、自然开展型阔叶、不规则密生型、疏枝透光型、开花型，五种结构各两个变体，供 WufengGroundScatter 实例化。
树、草、石块不在这里（build_wufeng_vegetation.py / build_wufeng_grass.py / build_wufeng_rocks.py）。

结构：根部几根主枝 → 次级枝 → 细枝 → 一片片单独的叶子（叶团只是叶子聚出来的，没有任何实心球面做内芯）。
枝条先整体长好，三个细节层级共用同一副骨架和同一批叶位，只是留的叶子数、叶子大小、枝条边数不同，远近切换时轮廓一致。

顶点约定（AnimeShrub 着色器读取）：
  uv0 = (叶子随机数, 高度 0..1)           uv1 = (冠内深度 0 外缘 .. 1 深处, 沿叶长 0..1)
  color = (种类, 枯黄程度, 色调偏移, 1)    种类：0.05 木质  0.20 叶  0.50 花心  0.85 花瓣
命名：VEG_shrub_<形态字母><序号>_L<细节级 0..2>。形态字母：c 匍匐  o 开展  d 密生  g 疏枝  f 开花

用法：blender --background --python-exit-code 1 --python tools/world_assets/build_wufeng_shrub.py
"""
import math
import os
import random
from pathlib import Path

import bpy
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets" / "Resources" / "Vegetation" / "WF_Shrub_Kit.fbx"
UP = Vector((0, 0, 1))
WOOD, LEAF, HEART, PETAL = 0.05, 0.20, 0.50, 0.85
GOLDEN = 2.399963

# 各细节级：留叶比例、叶面积补偿、叶片分段、枝条边数、保留到第几级枝
LOD_KEEP = (1.0, 0.36, 0.14)
LOD_SCALE = tuple(k ** -0.38 for k in LOD_KEEP)
LOD_SEGS = (4, 2, 1)
LOD_MID = (True, False, False)        # 只有最近一级叶片带中脉折痕
LOD_SIDES = ((6, 4, 3), (4, 3, 3), (3, 3, 3))
LOD_LEVELS = (9, 1, 0)


class Build:
    def __init__(self):
        self.v, self.f, self.uv, self.uv1, self.col, self.n = [], [], [], [], [], {}

    def vert(self, p, rid, h, depth=0.0, along=0.0, kind=LEAF, dry=0.0, tone=0.0, normal=None):
        if normal is not None:
            self.n[len(self.v)] = Vector(normal).normalized()
        self.v.append(Vector(p))
        self.uv.append((rid, min(1.0, max(0.0, h))))
        self.uv1.append((min(1.0, max(0.0, depth)), along))
        self.col.append((kind, dry, tone, 1.0))
        return len(self.v) - 1

    def object(self, name):
        me = bpy.data.meshes.new(name)
        me.from_pydata(self.v, [], self.f)
        for n in ("UVMap", "UVDepth"):
            me.uv_layers.new(name=n)
        l0, l1 = me.uv_layers["UVMap"], me.uv_layers["UVDepth"]
        cl = me.color_attributes.new(name="Col", type="FLOAT_COLOR", domain="CORNER")
        pv = me.color_attributes.new(name="Preview", type="FLOAT_COLOR", domain="CORNER") if os.environ.get("SHRUB_PREVIEW") else None
        for poly in me.polygons:
            poly.use_smooth = True
            for li in poly.loop_indices:
                vi = me.loops[li].vertex_index
                l0.data[li].uv = self.uv[vi]
                l1.data[li].uv = self.uv1[vi]
                cl.data[li].color = self.col[vi]
                if pv is not None:
                    kind, dry, tone, _ = self.col[vi]
                    r0 = self.uv[vi][0]
                    if kind < 0.1:
                        c = (0.30, 0.22, 0.16, 1)
                    elif kind > 0.8:
                        c = (0.95, 0.90, 0.92, 1)
                    elif kind > 0.4:
                        c = (0.9, 0.7, 0.1, 1)
                    else:
                        g = 0.30 + 0.25 * r0
                        c = (0.18 + 0.30 * dry + 0.12 * r0, g + 0.1 * (1 - dry), 0.10, 1)
                    pv.data[li].color = c
        if pv is not None:
            me.color_attributes.active_color = pv
            me.color_attributes.render_color_index = list(me.color_attributes.keys()).index("Preview")
        if self.n:
            me.update()
            auto = [v.normal.copy() for v in me.vertices]
            me.normals_split_custom_set_from_vertices([self.n.get(i, auto[i]) for i in range(len(auto))])
        ob = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(ob)
        return ob


def unit(rng):
    z = rng.uniform(-1, 1)
    a = rng.random() * math.tau
    r = math.sqrt(1 - z * z)
    return Vector((r * math.cos(a), r * math.sin(a), z))


def perp(d, rng):
    u = unit(rng).cross(d)
    if u.length < 1e-4:
        u = d.orthogonal()
    return u.normalized()


class Shrub:
    """一株的骨架与叶位（与细节级无关），再按细节级发出网格。"""

    def __init__(self, spec, seed):
        self.s = spec
        self.rng = random.Random(seed)
        self.branches = []          # (点列, 起半径, 末半径, 级别, 木色浅深)
        self.sites = []             # 叶位
        self.flowers = []
        self.litter = []
        self.top = 0.05
        self.az0 = self.rng.uniform(0, math.tau)       # 偏向的主方向：整丛不对称
        self.clusters = self.make_clusters()
        self.grow()

    def make_clusters(self):
        """叶团：几处不规则的叶密集区，叶团之间自然留出空隙（叶不是匀匀撒满整个冠）。"""
        s, rng = self.s, self.rng
        out = []
        for _ in range(s["clusters"]):
            u = unit(rng)
            u.z = abs(u.z) * 0.8 + 0.1
            m = rng.uniform(0.30, 0.92)
            c = Vector((s["cx"] + u.x * s["rx"] * m * (1.15 if rng.random() < 0.5 else 0.8), s["cy"] + u.y * s["ry"] * m, s["cz"] + (u.z - 0.45) * s["rz"] * 1.1))
            c.z = max(c.z, 0.08)
            out.append((c, rng.uniform(0.34, 0.52) * (s["rx"] + s["ry"]) * 0.5))
        return out

    def clump(self, p):
        w = 0.0
        for c, r in self.clusters:
            w = max(w, max(0.0, 1.0 - (p - c).length / r))
        return w

    # ---- 骨架
    def depth_of(self, p):
        s = self.s
        q = Vector(((p.x - s["cx"]) / s["rx"], (p.y - s["cy"]) / s["ry"], (p.z - s["cz"]) / s["rz"]))
        return max(0.0, 1.0 - q.length)

    def path(self, p, d, length, segs, bend, tropism, gravity):
        rng = self.rng
        s_zmax = self.s["zmax"]
        pts = [p.copy()]
        d = d.normalized()
        for i in range(segs):
            t = (i + 1) / segs
            d = (d + unit(rng) * bend + UP * tropism * (1 - t) - UP * gravity * t * t).normalized()
            p = p + d * (length / segs)
            if p.z > s_zmax:
                d = (d - UP * 0.6).normalized()
            if p.z < 0.012 and d.z < 0:
                d.z = abs(d.z) * 0.4
                d.normalize()
            pts.append(p.copy())
        return pts

    def grow(self):
        s, rng = self.s, self.rng
        n = s["stems"]
        for i in range(n):
            # 方位不均匀：多数朝主方向一侧，少数伸到另一侧
            az = self.az0 + rng.gauss(0, s["lean_spread"]) if rng.random() < 0.72 else rng.uniform(0, math.tau)
            side = 0.55 + 0.45 * max(0.0, math.cos(az - self.az0))
            tilt = math.radians(rng.uniform(*s["tilt"]))
            d = Vector((math.cos(az) * math.sin(tilt), math.sin(az) * math.sin(tilt), math.cos(tilt)))
            length = rng.uniform(*s["length"]) * side
            root = Vector((math.cos(az) * 0.025, math.sin(az) * 0.025, -0.03))
            self.stem(root, d, length, s["radius"] * rng.uniform(0.70, 1.45), 0, az)
        # 根部落叶与细枯枝：衔接地面
        for _ in range(s["litter"]):
            a = rng.uniform(0, math.tau)
            r = rng.uniform(0.08, 0.30) * s["spread"] * (1.0 + 0.7 * max(0.0, math.cos(a - self.az0)))
            self.litter.append((Vector((math.cos(a) * r, math.sin(a) * r, 0.012)), a + rng.uniform(-1, 1), rng.random()))

    def stem(self, p, d, length, radius, level, az):
        s, rng = self.s, self.rng
        segs = max(3, int(5 - level) + (rng.choice((-1, 0, 0, 1)) if level == 0 else 0))
        pts = self.path(p, d, length, segs, s["wobble"] * rng.uniform(0.6, 1.9), s["tropism"] * rng.uniform(0.6, 1.4) if level == 0 else s["tropism"] * 0.5, s["gravity"] * (1 + level * 0.4) * rng.uniform(0.5, 1.6))
        end_r = radius * (0.30 if level < s["levels"] else 0.18)
        self.branches.append((pts, radius, end_r, level, rng.random()))
        self.top = max(self.top, max(q.z for q in pts))
        last = level >= s["levels"]
        # 沿枝留叶位（最末两级枝上都有叶），叶位的顺序和位置与细节级无关
        if level >= max(0, s["levels"] - 2):
            self.mark(pts, level, last)
        if last:
            return
        kids = rng.randint(*s["kids"])
        for k in range(kids):
            t = rng.uniform(0.16, 0.90) if k else rng.uniform(0.80, 0.95)
            i = min(len(pts) - 2, int(t * (len(pts) - 1)))
            base = pts[i].lerp(pts[i + 1], t * (len(pts) - 1) - i)
            along = (pts[i + 1] - pts[i]).normalized()
            out = perp(along, rng)
            out.z = abs(out.z) * 0.3 + 0.1 if s["flat"] else out.z + 0.35
            fk = math.radians(s["fork"] + rng.uniform(-12, 12))
            nd = (along * math.cos(fk) + out.normalized() * math.sin(fk)).normalized()
            kl = length * rng.uniform(0.30, 0.70) * (1 - t * 0.35)
            self.stem(base, nd, kl, radius * rng.uniform(0.32, 0.62), level + 1, az)

    def mark(self, pts, level, last):
        s, rng = self.s, self.rng
        count = s["per_twig"] if last else s["per_twig"] * (0.35 if level > 0 else 0.22)
        total = max(1, int(round(count * (1 + (len(pts) - 1) * 0.25))))
        phase = rng.uniform(0, math.tau)
        for k in range(total):
            t = (k + rng.uniform(0.0, 0.8)) / total
            t = (0.12 if level > 0 else 0.48) + (0.88 if level > 0 else 0.52) * t if not last else 0.16 + 0.84 * t
            i = min(len(pts) - 2, int(t * (len(pts) - 1)))
            at = pts[i].lerp(pts[i + 1], t * (len(pts) - 1) - i)
            along = (pts[i + 1] - pts[i]).normalized()
            depth = self.depth_of(at)
            # 深处叶位按概率省掉：冠内留空
            if rng.random() < s["hollow"] * depth ** 1.2:
                continue
            if rng.random() < s["bite"](at, self.az0):
                continue
            w = self.clump(at)
            if rng.random() > s["floor"] + (1.0 - s["floor"]) * w ** 0.7:
                continue
            ang = phase + k * GOLDEN
            ref = along.orthogonal().normalized()
            radial = (ref * math.cos(ang) + along.cross(ref) * math.sin(ang)).normalized()
            pitch = math.radians(rng.uniform(*s["leaf_pitch"]))
            fwd = (along * math.sin(pitch) + radial * math.cos(pitch)).normalized()
            fwd.z -= s["leaf_droop"] * rng.uniform(0.4, 1.0)
            fwd.normalize()
            size = rng.uniform(*s["leaf"]) * (1 - 0.18 * depth) * (1.20 if rng.random() < 0.05 else 1.0)
            shape = s["shapes"][rng.randrange(len(s["shapes"]))]
            dry = rng.uniform(*s["dry"]) if rng.random() < s["dry_share"] else 0.0
            self.sites.append(dict(at=at, fwd=fwd, along=along, size=size, shape=shape, dry=dry, rid=rng.random(), u=rng.random(),
                                   tone=rng.uniform(-1, 1), depth=depth, jit=jitter(rng)))
            if s["flowers"] and last and rng.random() < s["flowers"] * (0.25 + 0.75 * w ** 1.5):
                self.flowers.append(dict(at=at + along * 0.01 + Vector((0, 0, 0.012)), size=rng.uniform(*s["flower"]), rid=rng.random(), u=rng.random(),
                                         up=(UP * 0.8 + radial * 0.5).normalized(), tone=rng.uniform(-1, 1)))
        # 枝梢上再放一小簇叶，枝尖不裸
        if last:
            tip, along = pts[-1], (pts[-1] - pts[-2]).normalized()
            for j in range(s["tip_leaves"]):
                ref = along.orthogonal().normalized()
                ang = phase + j * GOLDEN
                radial = (ref * math.cos(ang) + along.cross(ref) * math.sin(ang)).normalized()
                fwd = (along * 0.8 + radial * 0.6).normalized()
                fwd.z -= s["leaf_droop"] * 0.5
                fwd.normalize()
                self.sites.append(dict(at=tip, fwd=fwd.normalized(), along=along, size=rng.uniform(*s["leaf"]) * 0.7, shape=s["shapes"][0], dry=0.0,
                                       rid=rng.random(), u=rng.random() * 0.6, tone=rng.uniform(-1.0, 1.0), depth=self.depth_of(tip), jit=jitter(rng)))

    # ---- 发出网格
    def build(self, lod):
        """LOD0 有面数预算：超了就按叶位优先级（u）从最不重要的叶开始省，LOD1/2 用的叶位不受影响。"""
        if lod:
            return self.emit(lod, min(LOD_KEEP[lod] * self.s["lodk"], self.k0 * (0.6 if lod == 1 else 0.24)))
        lo, hi, best = 0.30, 1.0, None
        for _ in range(9):
            mid = (lo + hi) * 0.5
            b = self.emit(0, mid)
            if sum(len(f) - 2 for f in b.f) <= self.s["budget"]:
                lo, best = mid, b
            else:
                hi = mid
        self.k0 = lo if best is not None else 0.30
        return best if best is not None else self.emit(0, 0.30)

    def emit(self, lod, keep):
        s = self.s
        b = Build()
        hmax = max(self.top, 0.3)
        for pts, r0, r1, level, shade in self.branches:
            if level > LOD_LEVELS[lod]:
                continue
            tube(b, pts, r0, r1, shade, hmax, LOD_SIDES[lod][min(level, 2)], self.rng)
        for st in self.sites:
            if st["u"] >= keep:
                continue
            sg = LOD_SEGS[lod] if lod else (3 if st["depth"] < 0.55 else 2)   # 冠内被挡住的叶少分几段
            leaf(b, st, 1.0 if lod == 0 else (keep / self.k0) ** -((0.34 if s["sparse"] else 0.26) if lod == 1 else s["l2e"]), sg, hmax, s, self, LOD_MID[lod] and sg >= 3 and st["depth"] < 0.22)
        for fl in self.flowers:
            if lod < 2 and fl["u"] < (1.0 if lod == 0 else 0.55):
                flower(b, fl, hmax, 5 if lod == 0 else 3, lod)
        if lod < 2:
            for at, ang, rid in self.litter[: len(self.litter) if lod == 0 else len(self.litter) // 2]:
                fallen_leaf(b, at, ang, rid, s["leaf"][1] * (1.0 if lod == 0 else 1.6), hmax)
        return b


def tube(b, pts, r0, r1, shade, hmax, sides, rng):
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
        if i == 0:
            r *= 1.45                                   # 根部略张开，像是长在土里
        rings.append([b.vert(p + (u * math.cos(k * math.tau / sides) + v * math.sin(k * math.tau / sides)) * r, shade, p.z / hmax,
                             depth=0.0, along=t, kind=WOOD, dry=0.35 + 0.5 * (1 - t), tone=shade) for k in range(sides)])
    for i in range(len(pts) - 1):
        for k in range(sides):
            j = (k + 1) % sides
            b.f.append((rings[i][k], rings[i][j], rings[i + 1][j], rings[i + 1][k]))
    end = b.vert(pts[-1] + (pts[-1] - pts[-2]).normalized() * r1, shade, pts[-1].z / hmax, kind=WOOD, dry=0.2, tone=shade, along=1.0)
    for k in range(sides):
        b.f.append((rings[-1][k], rings[-1][(k + 1) % sides], end))


# 叶形：(长宽比, 最宽处, 圆头程度)
SHAPES = {
    "ovate": (0.62, 0.40, 0.68),
    "elliptic": (0.46, 0.50, 0.74),
    "lance": (0.26, 0.42, 0.66),
    "round": (0.84, 0.50, 0.56),
    "small": (0.62, 0.45, 0.62),
    "wide": (0.74, 0.36, 0.70),
}


ROWS = {1: (0.5,), 2: (0.30, 0.68), 3: (0.20, 0.48, 0.78), 4: (0.16, 0.38, 0.60, 0.82)}


def jitter(rng):
    """每片叶子自己的差别：长宽比、最宽处、绕叶柄的扭转、侧向弯、左右不等宽、尖端下垂量。"""
    return (rng.uniform(0.86, 1.20), rng.uniform(-0.07, 0.07), rng.gauss(0, 0.42), rng.uniform(-0.14, 0.14), rng.uniform(-0.13, 0.13), rng.uniform(0.55, 1.6))


def leaf(b, st, scale, segs, hmax, spec, shrub, mid):
    ratio, peak, blunt = SHAPES[st["shape"]]
    jr, jp, roll, bend, asym, jc = st["jit"]
    ratio *= jr
    peak = min(0.66, max(0.32, peak + jp))
    length = st["size"] * scale
    half = length * ratio * 0.5
    fwd = st["fwd"]
    side = fwd.cross(UP)
    if side.length < 1e-3:
        side = fwd.orthogonal()
    side.normalize()
    nrm = side.cross(fwd).normalized()
    if nrm.z < 0:
        nrm = -nrm
        side = -side
    cr, sr = math.cos(roll), math.sin(roll)
    side, nrm = (side * cr + nrm * sr).normalized(), (nrm * cr - side * sr).normalized()
    # 叶子的光照法线：一半取叶面，一半取所在枝簇向外的方向，避免整丛打成一个球
    out = (st["at"] - Vector((spec["cx"], spec["cy"], spec["cz"] * 0.8))).normalized()
    shade = (nrm * 0.48 + out * 0.40 + UP * 0.14).normalized()
    fold = spec["fold"]
    droop = spec["curl"] * jc
    base = st["at"]
    rid, dry, tone, depth = st["rid"], st["dry"], st["tone"], st["depth"]
    if segs < 4:   # 远处 LOD：留下的多是外缘大叶，会偏亮偏黄；向成熟叶靠拢，免得切 LOD 时整株变亮
        k = 0.55 if segs == 2 else 0.80
        tone = tone * (1.0 - 0.7 * k) - 0.25 * k
        depth = min(1.0, depth + 0.18 * k)
    rows = []
    for i in range(1, segs + 1):
        t = ROWS[segs][i - 1]
        w = half * math.sin(math.pi * (t ** (math.log(0.5) / math.log(peak)))) ** blunt
        c = base + fwd * (length * t) - nrm * (droop * length * t * t) * 0.35 + side * (bend * length * t * t)
        lift = nrm * (fold * w)
        h = c.z / hmax
        wl, wr = w * (1.0 + asym), w * (1.0 - asym)
        left = b.vert(c - side * wl + lift, rid, h, depth, t, LEAF, dry, tone, normal=(shade - side * 0.14).normalized())
        right = b.vert(c + side * wr + lift, rid, h, depth, t, LEAF, dry, tone, normal=(shade + side * 0.14).normalized())
        cen = b.vert(c - nrm * (fold * w * 0.35), rid, h, depth, t, LEAF, dry, tone, normal=shade) if mid else None
        rows.append((left, right, cen))
    root = b.vert(base, rid, base.z / hmax, depth, 0.0, LEAF, dry, tone, normal=shade)
    tip_p = base + fwd * length - nrm * (droop * length * 0.35) + side * (bend * length)
    tip = b.vert(tip_p, rid, tip_p.z / hmax, depth, 1.0, LEAF, dry, tone, normal=shade)
    if mid:
        b.f.append((root, rows[0][2], rows[0][0]))
        b.f.append((root, rows[0][1], rows[0][2]))
        for i in range(len(rows) - 1):
            l0, r0, c0 = rows[i]
            l1, r1, c1 = rows[i + 1]
            b.f.append((l0, c0, c1, l1))
            b.f.append((c0, r0, r1, c1))
        l, r, c = rows[-1]
        b.f.append((l, c, tip))
        b.f.append((c, r, tip))
    else:
        b.f.append((root, rows[0][1], rows[0][0]))
        for i in range(len(rows) - 1):
            b.f.append((rows[i][0], rows[i][1], rows[i + 1][1], rows[i + 1][0]))
        b.f.append((rows[-1][0], rows[-1][1], tip))


def fallen_leaf(b, at, ang, rid, size, hmax):
    d = Vector((math.cos(ang), math.sin(ang), 0))
    side = Vector((-d.y, d.x, 0))
    w = size * 0.28
    n = UP
    a = b.vert(at, rid, 0.0, 0.0, 0.0, LEAF, 0.85 + 0.15 * rid, 0.0, normal=n)
    l = b.vert(at + d * size * 0.45 - side * w + UP * 0.006, rid, 0.0, 0.0, 0.45, LEAF, 0.85 + 0.15 * rid, 0.0, normal=n)
    r = b.vert(at + d * size * 0.45 + side * w + UP * 0.006, rid, 0.0, 0.0, 0.45, LEAF, 0.85 + 0.15 * rid, 0.0, normal=n)
    t = b.vert(at + d * size + UP * 0.004, rid, 0.0, 0.0, 1.0, LEAF, 0.85 + 0.15 * rid, 0.0, normal=n)
    b.f.append((a, r, t, l))


def flower(b, fl, hmax, petals, lod):
    c = fl["at"]
    up = fl["up"]
    ref = up.orthogonal().normalized()
    rid = fl["rid"]
    size = fl["size"] * (1.0 if lod == 0 else 1.35)
    centre = b.vert(c + up * size * 0.12, rid, c.z / hmax, 0.0, 0.0, HEART, 0.0, fl["tone"], normal=up)
    ring = []
    for k in range(petals):
        a0 = k * math.tau / petals
        a1 = (k + 1) * math.tau / petals
        am = (a0 + a1) * 0.5
        p0 = ref * math.cos(a0) + up.cross(ref) * math.sin(a0)
        p1 = ref * math.cos(a1) + up.cross(ref) * math.sin(a1)
        pm = ref * math.cos(am) + up.cross(ref) * math.sin(am)
        v0 = b.vert(c + p0 * size * 0.55, rid, c.z / hmax, 0.0, 0.5, PETAL, 0.0, fl["tone"], normal=(up + p0 * 0.3).normalized())
        vm = b.vert(c + pm * size + up * size * 0.05, rid, c.z / hmax, 0.0, 1.0, PETAL, 0.0, fl["tone"], normal=(up + pm * 0.4).normalized())
        v1 = b.vert(c + p1 * size * 0.55, rid, c.z / hmax, 0.0, 0.5, PETAL, 0.0, fl["tone"], normal=(up + p1 * 0.3).normalized())
        b.f.append((centre, v0, vm, v1))


def bite(strength, width):
    """让冠缘留出几处缺口：不规则的轮廓，不像修剪过。"""
    def f(at, az0):
        return 0.0
    return f


def make_bite(rng, notches, radius):
    spots = [Vector((math.cos(a) * rng.uniform(0.25, 0.6), math.sin(a) * rng.uniform(0.25, 0.6), rng.uniform(0.3, 0.9))) for a in (rng.uniform(0, math.tau) for _ in range(notches))]

    def f(at, az0):
        for q in spots:
            if (Vector((at.x, at.y, at.z)) - q).length < radius:
                return 0.85
        return 0.0
    return f


def spec_for(kind, variant):
    rng = random.Random(1000 + variant * 17 + ord(kind))
    base = dict(lodk=1.0, sparse=False, budget=20000, cx=0.0, cy=0.0, litter=14, tip_leaves=3, bite=lambda at, az: 0.0, flowers=0.0, flower=(0.04, 0.06), dry=(0.0, 0.0),
                dry_share=0.0, shapes=("ovate",), fold=0.20, curl=0.36, flat=False, zmax=9.0, wobble=0.14, tropism=0.22, gravity=0.30, fork=42,
                kids=(2, 3), levels=2, leaf_droop=0.22, leaf_pitch=(38, 62), hollow=0.30, clusters=7, floor=0.22)
    if kind == "c":        # 低矮匍匐：枝几乎贴地铺开，梢头微微翘起，叶小而密集成片，低而宽
        s = dict(base, stems=11, tilt=(68, 84), length=(0.62, 1.05), radius=0.012, spread=1.0, per_twig=11, leaf=(0.088, 0.132), zmax=0.46, shapes=("small", "round", "ovate"),
                 rx=1.0, ry=1.0, rz=0.30, cz=0.17, tropism=0.10, gravity=0.10, wobble=0.18, leaf_droop=0.05, levels=2, kids=(2, 4), flat=True, hollow=0.40,
                 lean_spread=0.9, litter=18, fork=55, leaf_pitch=(30, 55), bite=make_bite(rng, 2, 0.30), clusters=9, floor=0.30, budget=15500, lodk=0.70)
    elif kind == "o":      # 自然开展的阔叶灌木：几根主枝向外斜上，叶成层，冠幅大而饱满
        s = dict(base, stems=7, tilt=(26, 52), length=(0.95, 1.45), radius=0.017, spread=1.3, per_twig=18, leaf=(0.106, 0.157), shapes=("ovate", "wide", "elliptic", "ovate"),
                 rx=0.98, ry=0.98, rz=0.72, cz=0.66, levels=3, kids=(2, 3), lean_spread=0.8, hollow=0.28, bite=make_bite(rng, 2, 0.26), fork=50, leaf_droop=0.30, clusters=8, floor=0.26, lodk=0.55, budget=17500)
    elif kind == "d":      # 不规则密生：枝多而短，叶小而稠，轮廓凸凹，带枯枝
        s = dict(base, stems=11, tilt=(12, 42), length=(0.65, 1.10), radius=0.013, spread=1.1, per_twig=9.5, leaf=(0.080, 0.120), shapes=("small", "round", "ovate", "wide"),
                 rx=0.82, ry=0.82, rz=0.68, cz=0.60, levels=3, kids=(2, 3), lean_spread=1.1, hollow=0.34, bite=make_bite(rng, 4, 0.20), fork=54, wobble=0.22,
                 dry=(0.15, 0.55), dry_share=0.06, tip_leaves=4, clusters=9, floor=0.34, lodk=0.55, budget=22000)
    elif kind == "g":      # 疏枝透光：枝细而长，叶窄而稀，枝条清楚可见，但不是幼苗：多分枝、冠幅够
        s = dict(base, stems=7, tilt=(14, 44), length=(1.0, 1.5), radius=0.011, spread=1.0, per_twig=8, leaf=(0.122, 0.168), shapes=("lance", "lance", "elliptic"),
                 rx=0.86, ry=0.86, rz=0.84, cz=0.86, levels=3, kids=(2, 3), lean_spread=0.7, hollow=0.22, bite=make_bite(rng, 2, 0.28), fork=38, wobble=0.13, tropism=0.35,
                 dry=(0.1, 0.4), dry_share=0.12, leaf_droop=0.34, leaf_pitch=(30, 55), tip_leaves=2, litter=10, clusters=6, floor=0.18, sparse=True, lodk=0.85, budget=9500)
    else:                  # f 开花：结构同开展型，枝梢成簇开花
        s = dict(base, stems=6, tilt=(22, 46), length=(0.88, 1.30), radius=0.016, spread=1.2, per_twig=12, leaf=(0.100, 0.150), shapes=("ovate", "elliptic", "wide"),
                 rx=0.90, ry=0.90, rz=0.68, cz=0.62, levels=3, kids=(2, 3), lean_spread=0.8, hollow=0.34, bite=make_bite(rng, 2, 0.26), fork=48, flowers=0.55,
                 flower=(0.050, 0.078), tip_leaves=3, clusters=8, floor=0.22, lodk=0.55, budget=16500)
    s["l2e"] = {"c": 0.26, "o": 0.28, "d": 0.22, "g": 0.30, "f": 0.30}[kind]
    return s


# 形态字母, 变体序号 → 种子
VARIANTS = [("c", 0, 5101), ("c", 1, 5102), ("o", 0, 5201), ("o", 1, 5202), ("d", 0, 5301), ("d", 1, 5302),
            ("g", 0, 5401), ("g", 1, 5402), ("f", 0, 5501), ("f", 1, 5502)]


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    only = os.environ.get("SHRUB_KINDS", "")
    out = Path(os.environ["SHRUB_OUT"]) if os.environ.get("SHRUB_OUT") else OUT
    objects = []
    for kind, variant, seed in VARIANTS:
        if only and kind not in only.split(","):
            continue
        shrub = Shrub(spec_for(kind, variant), seed)
        for lod in range(3):
            ob = shrub.build(lod).object(f"VEG_shrub_{kind}{variant}_L{lod}")
            objects.append(ob)
            dims = ob.dimensions
            print(f"SHRUB_TRIS {ob.name} {sum(len(p.vertices) - 2 for p in ob.data.polygons)} dims={dims.x:.2f}x{dims.y:.2f}x{dims.z:.2f}")
    bpy.ops.object.select_all(action="DESELECT")
    for ob in objects:
        ob.select_set(True)
    out.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=str(out), use_selection=True, axis_forward="-Z", axis_up="Y", apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL", bake_space_transform=True, object_types={"MESH"},
        mesh_smooth_type="FACE", colors_type="LINEAR", add_leaf_bones=False, bake_anim=False)
    print("WUFENG_SHRUB_OK", out)


main()
