"""巫峰线生态乔木原型：香樟（幼树 / 壮年开展 / 老树）。独立于旧 WF_Veg_Kit（旧版仍是回滚基线）。

结构（按级生长，没有任何实心椭球做冠芯）：
  主干（leader，带根颈外扩与不规则截面） → 主枝（4–11 根，黄金角错开、不对称） → 次级枝 → 末级细枝 → 一片片单独的叶子。
  根：从主干的根颈鼓包里长出去，沿地面浅埋，粗细逐渐收细，鼓包与根在同一曲面上连续（不是贴上去的三角楔）。
  枝条逐级收细、弯曲、分叉角和长度随机；末端收成圆锥尖，枝梢上有叶，不会出现平切口，也不会有悬空叶（每片叶都从枝上长出来）。
  叶片三个细节级共用同一副骨架和叶位，只是留叶比例、叶面积补偿、枝条边数和保留的枝级不同。

顶点约定（AnimeTree 着色器读取）：
  叶：uv0 = (叶随机数, 高度 0..1)            uv1 = (冠内深度 0 外缘..1 深处, 沿叶长 0..1)
  木：uv0 = (绕周长方向的米数, 高度 0..1)     uv1 = (苔藓量 0..1, 沿枝条的弧长米数)    ——纹理沿枝条方向，纵向树皮纹理是顺着枝走的
  color = (种类 0.05 木 / 0.20 叶, 枯黄或树皮浅深, 色调偏移, 1)
命名：VEG_camphor_<young|mature|old>_L<0..2>

用法：blender --background --python-exit-code 1 --python tools/world_assets/build_wufeng_camphor.py
环境变量：CAMPHOR_OUT 指定输出 fbx；CAMPHOR_ONLY=young,mature 只出部分。
"""
import math
import os
import random
from pathlib import Path

import bpy
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets" / "Models" / "World" / "CamphorProto" / "WF_Camphor_Kit.fbx"
UP = Vector((0, 0, 1))
WOOD, LEAF = 0.05, 0.20
GOLDEN = 2.399963

# 细节级：留叶比例、叶片分段、木质边数（主干/主枝/次级/末级）、保留的枝级
LOD_KEEP = (1.0, 0.20, 0.06)
LOD_SEGS = (3, 2, 1)
LOD_SIDES = {0: (28, 8, 6, 3), 1: (16, 6, 4, 3), 2: (9, 4, 3, 3)}
ROOT_SIDES = (10, 6, 4)


def vnoise(x, y, z):
    def h(i, j, k):
        n = math.sin(i * 127.1 + j * 311.7 + k * 74.7) * 43758.5453
        return n - math.floor(n)

    xi, yi, zi = math.floor(x), math.floor(y), math.floor(z)
    xf, yf, zf = x - xi, y - yi, z - zi
    sm = lambda t: t * t * (3 - 2 * t)
    xf, yf, zf = sm(xf), sm(yf), sm(zf)
    out = 0.0
    for dx in (0, 1):
        for dy in (0, 1):
            for dz in (0, 1):
                w = (xf if dx else 1 - xf) * (yf if dy else 1 - yf) * (zf if dz else 1 - zf)
                out += w * h(xi + dx, yi + dy, zi + dz)
    return out


class Build:
    def __init__(self):
        self.v, self.f, self.uv, self.uv1, self.col, self.n = [], [], [], [], [], {}

    def vert(self, p, a0, h, a1=0.0, a2=0.0, kind=LEAF, dry=0.0, tone=0.0, normal=None):
        if normal is not None:
            self.n[len(self.v)] = Vector(normal).normalized()
        self.v.append(Vector(p))
        self.uv.append((a0, min(1.0, max(0.0, h))))
        self.uv1.append((a1, a2))
        self.col.append((kind, dry, tone, 1.0))
        return len(self.v) - 1

    def tris(self):
        return sum(len(f) - 2 for f in self.f)

    def object(self, name):
        me = bpy.data.meshes.new(name)
        me.from_pydata(self.v, [], self.f)
        for n in ("UVMap", "UVDepth"):
            me.uv_layers.new(name=n)
        l0, l1 = me.uv_layers["UVMap"], me.uv_layers["UVDepth"]
        cl = me.color_attributes.new(name="Col", type="FLOAT_COLOR", domain="CORNER")
        for poly in me.polygons:
            poly.use_smooth = True
            for li in poly.loop_indices:
                vi = me.loops[li].vertex_index
                l0.data[li].uv = self.uv[vi]
                l1.data[li].uv = self.uv1[vi]
                cl.data[li].color = self.col[vi]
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


def angdiff(a, b):
    d = (a - b + math.pi) % math.tau - math.pi
    return d


# ---------------------------------------------------------------- 木质
def tube(b, pts, radii, sides, hmax, shade, dry, moss_fn=None, lobe_fn=None, cap=True):
    n = len(pts)
    tang = [(pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]).normalized() for i in range(n)]
    arc = [0.0]
    for i in range(1, n):
        arc.append(arc[-1] + (pts[i] - pts[i - 1]).length)
    ref = Vector((1, 0, 0)) if abs(tang[0].x) < 0.9 else Vector((0, 1, 0))
    u = tang[0].cross(ref).normalized()
    frames = []
    for i in range(n):
        d = tang[i]
        u = u - d * u.dot(d)
        if u.length < 1e-4:
            u = d.orthogonal()
        u.normalize()
        frames.append((u, d.cross(u).normalized()))
    circ = math.tau * max(1e-3, sum(radii) / n)
    rings = []
    for i, p in enumerate(pts):
        u, v = frames[i]
        r = radii[i]
        j0, j1 = max(i - 1, 0), min(i + 1, n - 1)
        slope = (radii[j1] - radii[j0]) / max(1e-6, arc[j1] - arc[j0])
        ring = []
        for j in range(sides + 1):
            th = (j % sides) * math.tau / sides
            c, s = math.cos(th), math.sin(th)
            rad = u * c + v * s
            sc = lobe_fn(rad, p, i / (n - 1)) if lobe_fn else 1.0
            pos = p + rad * (r * sc)
            nrm = (rad - tang[i] * slope).normalized()
            m = moss_fn(pos, nrm) if moss_fn else 0.0
            ring.append(b.vert(pos, j / sides * circ, pos.z / hmax, m, arc[i], WOOD, dry, shade, normal=nrm))
        rings.append(ring)
    for i in range(n - 1):
        for j in range(sides):
            b.f.append((rings[i][j], rings[i][j + 1], rings[i + 1][j + 1], rings[i + 1][j]))
    if cap:
        tip = pts[-1] + tang[-1] * radii[-1] * 1.35
        apex = b.vert(tip, 0.0, tip.z / hmax, 0.0, arc[-1] + radii[-1], WOOD, dry, shade, normal=tang[-1])
        for j in range(sides):
            b.f.append((rings[-1][j], rings[-1][j + 1], apex))


def resample(pts, radii, keep_idx):
    return [pts[i] for i in keep_idx], [radii[i] for i in keep_idx]


# ---------------------------------------------------------------- 叶
SHAPES = {
    "camphor": (0.50, 0.40, 0.72),      # 卵形、尖端渐尖
    "broad": (0.58, 0.42, 0.68),
    "narrow": (0.40, 0.44, 0.74),
}
ROWS = {1: (0.5,), 2: (0.30, 0.68), 3: (0.20, 0.48, 0.78)}


def jitter(rng):
    return (rng.uniform(0.86, 1.20), rng.uniform(-0.07, 0.07), rng.gauss(0, 0.42), rng.uniform(-0.14, 0.14), rng.uniform(-0.13, 0.13), rng.uniform(0.55, 1.6))


def leaf(b, st, scale, segs, hmax, mid, spec):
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
    shade = (nrm * spec["n_leaf"] + st["out_lobe"] * spec["n_lobe"] + st["out_crown"] * spec["n_crown"] + UP * spec["n_up"]).normalized()
    fold = spec["fold"]
    droop = spec["curl"] * jc
    base = st["at"]
    rid, dry, tone, depth = st["rid"], st["dry"], st["tone"], st["depth"]
    if segs < 3:     # 远处细节级：留下的多是外缘大叶，向成熟叶靠拢，切换时不至于整株变亮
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


# ---------------------------------------------------------------- 树
class Tree:
    def __init__(self, spec, seed):
        self.s = spec
        self.rng = random.Random(seed)
        self.az0 = self.rng.uniform(0, math.tau)           # 冠偏向的主方向：整株不对称
        self.moss_az = self.rng.uniform(0, math.tau)
        self.pieces = []        # dict(kind, pts, radii, level, shade, dry, collar)
        self.sites = []
        self.dead = []
        self.roots_az = []
        self.tips = []
        self.grow_trunk()
        self.grow_roots()
        self.grow_limbs()
        self.crown_stats()
        self.mark_leaves()

    # ---- 主干
    def grow_trunk(self):
        s, rng = self.s, self.rng
        H = s["height"]
        self.H = H
        lean_az = rng.uniform(0, math.tau)
        zs = [-0.12, 0.0, 0.06, 0.14, 0.26, 0.42, 0.62, 0.9, 1.25, 1.7]
        z = 1.7
        step = 0.75
        top = s["leader"]                                   # 主干（leader）长到的高度，之后由主枝接替
        while z < top - 0.4:
            z += step
            zs.append(min(z, top))
        zs.append(top)
        pts, radii = [], []
        for i, z in enumerate(zs):
            t = max(0.0, z / top)
            off = s["lean"] * t ** 1.4 + 0.05 * math.sin(t * 5.0 + self.az0) * (0.5 + t)
            wob = s["lean"] * 0.4 * math.sin(t * 7.3 + 1.1)
            x = math.cos(lean_az) * off + math.cos(lean_az + 1.57) * wob
            y = math.sin(lean_az) * off + math.sin(lean_az + 1.57) * wob
            pts.append(Vector((x, y, z)))
            radii.append(s["R0"] * (1.0 - 0.60 * t ** 0.9))
        self.trunk_pts, self.trunk_r, self.trunk_top = pts, radii, top
        self.pieces.append(dict(kind="trunk", pts=pts, radii=radii, level=0, shade=rng.random(), dry=0.45))
        p1, p2 = rng.uniform(0, math.tau), rng.uniform(0, math.tau)
        self.phase = (p1, p2)

    def trunk_at(self, z):
        pts, radii = self.trunk_pts, self.trunk_r
        for i in range(len(pts) - 1):
            if pts[i + 1].z >= z:
                t = (z - pts[i].z) / max(1e-6, pts[i + 1].z - pts[i].z)
                return pts[i].lerp(pts[i + 1], t), radii[i] + (radii[i + 1] - radii[i]) * t
        return pts[-1].copy(), radii[-1]

    # ---- 根
    def grow_roots(self):
        """板根：主干根颈沿根的方位向外拉成放射的脊（在 lobe_fn 里，与树干同一曲面，连续过渡）；脊的末端再接一段细根伸入土里。"""
        s, rng = self.s, self.rng
        n = s["roots"]
        a0 = rng.uniform(0, math.tau)
        for i in range(n):
            az = a0 + (i + rng.uniform(-0.3, 0.3)) * math.tau / n
            L = s["root_len"] * rng.uniform(0.35, 0.65)
            self.roots_az.append((az, rng.uniform(0.42, 0.60), L))
            ext = s["root_len"] * rng.uniform(0.25, 0.45)
            r_out = s["R0"] + L * 0.85
            segs = 5
            pts, radii = [], []
            sway = rng.uniform(-0.3, 0.3)
            r_start = max(0.04, 0.24 * s["R0"] + 0.03)
            for k in range(segs + 1):
                t = k / segs
                sd = r_out + ext * t
                az2 = az + sway * t
                wob = rng.gauss(0, 0.04) * ext * math.sin(math.pi * t)
                pts.append(Vector((math.cos(az2) * sd - math.sin(az2) * wob, math.sin(az2) * sd + math.cos(az2) * wob, 0.04 - 0.30 * t * t)))
                radii.append(max(0.010, r_start * (1.0 - t) ** 0.8 + 0.006))
            self.pieces.append(dict(kind="root", pts=pts, radii=radii, level=0, shade=rng.random(), dry=0.35))

    # ---- 主枝 → 次级枝 → 末级细枝
    def path(self, p, d, length, segs, bend, trop, grav, zmax=99.0):
        rng = self.rng
        pts = [p.copy()]
        d = d.normalized()
        for i in range(segs):
            t = (i + 1) / segs
            d = (d + unit(rng) * bend + UP * trop * (1 - t) - UP * grav * t * t).normalized()
            p = p + d * (length / segs)
            if p.z > zmax:
                d = (d - UP * 0.5).normalized()
            pts.append(p.copy())
        return pts

    def grow_limbs(self):
        s, rng = self.s, self.rng
        n = s["limbs"]
        z0, z1 = s["fork_z"], self.trunk_top * 0.97
        zs = sorted(z0 + (z1 - z0) * ((i + rng.uniform(0.0, 0.8)) / n) ** s["fork_pow"] for i in range(n))
        az = rng.uniform(0, math.tau)
        for i, z in enumerate(zs):
            t = (z - z0) / max(1e-6, z1 - z0)
            az += GOLDEN * (1.0 + rng.uniform(-0.22, 0.22))
            at, r_leader = self.trunk_at(z)
            side = 0.62 + 0.38 * max(0.0, math.cos(az - self.az0)) + 0.18 * rng.uniform(-1, 1)
            side = max(0.45, side)
            prof = s["crown_prof"](t)
            length = s["spread"] * prof * side * rng.uniform(0.82, 1.18)
            el = math.radians(s["el0"] + (s["el1"] - s["el0"]) * t + rng.uniform(-9, 9))
            d = Vector((math.cos(az) * math.cos(el), math.sin(az) * math.cos(el), math.sin(el)))
            r0 = max(0.03, r_leader * rng.uniform(*s["limb_ratio"]) * (1.0 - 0.35 * t))
            self.limb(at, d, length, r0, az, t, i)
        # 主干顶端接替的一根直立主枝（让树冠有中心，不是平顶）
        top, rtop = self.trunk_pts[-1], self.trunk_r[-1]
        d = (UP * 0.9 + unit(rng) * 0.25).normalized()
        self.limb(top, d, s.get("top_len", s["spread"] * 0.55), max(0.03, rtop * 0.85), self.az0, 1.0, 99, leader=True)

    def limb(self, at, d, length, r0, az, t, idx, leader=False):
        s, rng = self.s, self.rng
        segs = rng.choice((6, 7, 7, 8))
        pts = self.path(at, d, length, segs, s["wobble"] * rng.uniform(0.7, 1.6), s["trop"] * rng.uniform(0.6, 1.3), s["grav"] * rng.uniform(0.5, 1.5), s["zmax"])
        radii = [r0 * (1.0 - 0.80 * (i / segs) ** 0.85) + 0.008 for i in range(segs + 1)]
        # 根部枝领：枝与主干相接处略粗，自然过渡
        radii[0] *= 1.28
        if len(radii) > 1:
            radii[1] *= 1.10
        self.pieces.append(dict(kind="limb", pts=pts, radii=radii, level=1, shade=rng.random(), dry=0.40))
        broken = (not leader) and rng.random() < s["broken"] and t < 0.6
        if broken:                                          # 折断的老枝：短粗残桩，末端收成圆头而非平切
            cut = rng.randint(3, 4)
            self.pieces[-1] = dict(kind="limb", pts=pts[: cut + 1], radii=radii[: cut + 1], level=1, shade=rng.random(), dry=0.30)
            return
        self.tips.append(pts[-1])
        # 次级枝
        nsec = rng.randint(*s["sec"])
        phase = rng.uniform(0, math.tau)
        for k in range(nsec):
            u = (k + rng.uniform(0.0, 0.85)) / nsec
            u = 0.20 + 0.78 * u
            i = min(len(pts) - 2, int(u * (len(pts) - 1)))
            f = u * (len(pts) - 1) - i
            base = pts[i].lerp(pts[i + 1], f)
            along = (pts[i + 1] - pts[i]).normalized()
            rad = radii[i] + (radii[i + 1] - radii[i]) * f
            phase += math.pi * (1.0 + rng.uniform(-0.35, 0.35))
            ref = along.orthogonal().normalized()
            out = (ref * math.cos(phase) + along.cross(ref) * math.sin(phase)).normalized()
            out.z = out.z * 0.55 + 0.22                      # 偏向水平展开并略向上：成层
            fk = math.radians(s["fork"] + rng.uniform(-14, 14))
            nd = (along * math.cos(fk) + out.normalized() * math.sin(fk)).normalized()
            kl = length * rng.uniform(0.28, 0.52) * (1 - 0.45 * u) * s["sec_len"]
            self.secondary(base, nd, kl, rad * rng.uniform(0.42, 0.62), t, rng.random() < s["dead"])

    def secondary(self, at, d, length, r0, t, dead):
        s, rng = self.s, self.rng
        segs = rng.choice((4, 5, 5))
        pts = self.path(at, d, length, segs, s["wobble"] * 1.3, s["trop"] * 0.6, s["grav"] * 1.2, s["zmax"])
        radii = [max(0.012, r0 * (1.0 - 0.78 * (i / segs) ** 0.9)) for i in range(segs + 1)]
        radii[0] *= 1.22
        self.pieces.append(dict(kind="sec", pts=pts, radii=radii, level=2, shade=rng.random(), dry=0.55 if not dead else 0.15))
        if dead:
            self.dead.append(pts)
            return
        self.tips.append(pts[-1])
        nt = rng.randint(*s["term"])
        phase = rng.uniform(0, math.tau)
        for k in range(nt):
            u = 0.14 + 0.84 * ((k + rng.uniform(0.0, 0.8)) / nt)
            i = min(len(pts) - 2, int(u * (len(pts) - 1)))
            f = u * (len(pts) - 1) - i
            base = pts[i].lerp(pts[i + 1], f)
            along = (pts[i + 1] - pts[i]).normalized()
            phase += GOLDEN * (1 + rng.uniform(-0.2, 0.2))
            ref = along.orthogonal().normalized()
            out = (ref * math.cos(phase) + along.cross(ref) * math.sin(phase)).normalized()
            out.z = out.z * 0.7 + 0.12
            fk = math.radians(rng.uniform(34, 66))
            nd = (along * math.cos(fk) + out.normalized() * math.sin(fk)).normalized()
            tl = rng.uniform(*s["term_len"]) * (1.0 - 0.2 * u)
            self.terminal(base, nd, tl)
        # 次级枝梢上再接一根末级枝，枝尖不裸
        self.terminal(pts[-1], (pts[-1] - pts[-2]).normalized(), rng.uniform(*s["term_len"]) * 0.9)

    def terminal(self, at, d, length):
        s, rng = self.s, self.rng
        segs = 3
        pts = self.path(at, d, length, segs, s["wobble"] * 1.5, 0.05, s["grav"] * 1.4, s["zmax"])
        radii = [max(0.006, 0.020 * (1.0 - 0.72 * (i / segs))) for i in range(segs + 1)]
        radii[0] *= 1.15
        self.pieces.append(dict(kind="term", pts=pts, radii=radii, level=3, shade=rng.random(), dry=0.65))
        self.sites_pending = getattr(self, "sites_pending", [])
        self.sites_pending.append(pts)

    # ---- 树冠范围、叶位
    def crown_stats(self):
        pts = self.tips + [q for pc in self.pieces if pc["kind"] in ("sec", "term") for q in pc["pts"][-1:]]
        xs = [p.x for p in pts]
        ys = [p.y for p in pts]
        zs = [p.z for p in pts]
        self.cc = Vector(((min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2, (min(zs) + max(zs)) / 2 + 0.05))
        self.cr = Vector(((max(xs) - min(xs)) / 2 + 0.3, (max(ys) - min(ys)) / 2 + 0.3, (max(zs) - min(zs)) / 2 + 0.3))
        self.top = max(zs) + 0.4
        rng, s = self.rng, self.s
        # 叶团中心（次级枝梢附近）和空隙球
        self.lobes = [p for p in self.tips]
        self.gaps = []
        for _ in range(s["gaps"]):
            q = unit(rng)
            q = Vector((q.x * self.cr.x * 0.8, q.y * self.cr.y * 0.8, q.z * self.cr.z * 0.6)) + self.cc
            self.gaps.append((q, rng.uniform(*s["gap_r"])))

    def crown_depth(self, p):
        q = Vector(((p.x - self.cc.x) / self.cr.x, (p.y - self.cc.y) / self.cr.y, (p.z - self.cc.z) / self.cr.z))
        return max(0.0, 1.0 - q.length)

    def nearest_lobe(self, p):
        best, bd = self.cc, 1e9
        for l in self.lobes:
            d = (l - p).length_squared
            if d < bd:
                best, bd = l, d
        return best

    def mark_leaves(self):
        s, rng = self.s, self.rng
        for pts in getattr(self, "sites_pending", []):
            total = max(4, int(round(s["per_twig"] * (1 + rng.uniform(-0.2, 0.25)))))
            phase = rng.uniform(0, math.tau)
            tw_len = sum((pts[i + 1] - pts[i]).length for i in range(len(pts) - 1))
            for k in range(total + 3):
                tip = k >= total
                t = 1.0 if tip else 0.10 + 0.90 * ((k + rng.uniform(0.0, 0.8)) / total)
                i = min(len(pts) - 2, int(t * (len(pts) - 1)))
                at = pts[i].lerp(pts[i + 1], t * (len(pts) - 1) - i)
                along = (pts[i + 1] - pts[i]).normalized()
                depth = self.crown_depth(at)
                if not tip:
                    if rng.random() < s["hollow"] * depth ** 1.2:
                        continue
                    if any((at - g).length < gr for g, gr in self.gaps):
                        continue
                ang = phase + k * GOLDEN
                ref = along.orthogonal().normalized()
                radial = (ref * math.cos(ang) + along.cross(ref) * math.sin(ang)).normalized()
                pitch = math.radians(rng.uniform(*s["leaf_pitch"]))
                fwd = (along * math.sin(pitch) + radial * math.cos(pitch)).normalized()
                fwd.z -= s["leaf_droop"] * rng.uniform(0.4, 1.0)
                fwd.normalize()
                size = rng.uniform(*s["leaf"]) * (1 - 0.16 * depth) * (1.18 if rng.random() < 0.05 else 1.0)
                lobe = self.nearest_lobe(at)
                out_lobe = (at - lobe + Vector((0, 0, 0.001)))
                out_lobe = out_lobe.normalized() if out_lobe.length > 0.05 else UP
                out_crown = (at - self.cc).normalized() if (at - self.cc).length > 0.05 else UP
                self.sites.append(dict(at=at, fwd=fwd, size=size, shape=s["shape"], dry=0.0, rid=rng.random(), u=rng.random(), tone=rng.uniform(-1, 1),
                                       depth=depth, jit=jitter(rng), out_lobe=out_lobe, out_crown=out_crown))
        # 冠内被别的叶位挡住的程度：邻域叶位数（格子哈希），和椭球深度取较大者
        cell = 0.8
        grid = {}
        for si, st in enumerate(self.sites):
            key = (int(math.floor(st["at"].x / cell)), int(math.floor(st["at"].y / cell)), int(math.floor(st["at"].z / cell)))
            grid.setdefault(key, []).append(si)
        nref = s["occ_ref"]
        for st in self.sites:
            kx, ky, kz = (int(math.floor(st["at"].x / cell)), int(math.floor(st["at"].y / cell)), int(math.floor(st["at"].z / cell)))
            cnt = 0
            for dx in (-1, 0, 1):
                for dy in (-1, 0, 1):
                    for dz in (-1, 0, 1):
                        for sj in grid.get((kx + dx, ky + dy, kz + dz), ()):
                            if (self.sites[sj]["at"] - st["at"]).length < cell:
                                cnt += 1
            st["depth"] = max(st["depth"] * 0.8, min(1.0, cnt / nref) * 0.9)

    # ---- 苔藓与树皮浅深
    def moss_fn(self, kind, scale=1.0):
        s = self.s
        ma = self.moss_az

        def f(pos, nrm):
            n = vnoise(pos.x * 2.1, pos.y * 2.1, pos.z * 2.1) * 0.65 + vnoise(pos.x * 7.0, pos.y * 7.0, pos.z * 7.0) * 0.35
            side = max(0.0, nrm.x * math.cos(ma) + nrm.y * math.sin(ma))      # 背阴面苔多
            if kind == "trunk":
                low = max(0.0, 1.0 - pos.z / s["moss_h"])
                m = (n - 0.42) * 3.0 * (0.25 + 0.75 * side) * (0.35 + low)
            elif kind == "root":
                m = (n - 0.40) * 3.4 * (0.5 + 0.5 * max(0.0, nrm.z))
            else:
                m = (n - 0.52) * 3.0 * max(0.0, nrm.z) * s["moss_branch"]
            return max(0.0, min(1.0, m * s["moss"]))
        return f

    def lobe_fn(self):
        s = self.s
        p1, p2 = self.phase
        R0 = s["R0"]

        def f(rad, p, t):
            th = math.atan2(rad.y, rad.x)
            sc = 1.0 + 0.055 * math.sin(3 * th + p1 + p.z * 0.6) + 0.035 * math.sin(5 * th + p2 - p.z * 0.9)
            z = max(0.0, p.z)
            zf = 0.28 + R0 * 1.1
            for az, w, L in self.roots_az:
                d = angdiff(th, az)
                sc += (L / R0) * math.exp(-(d / w) ** 2) * math.exp(-(z / zf) ** 1.7)
            sc += s["flare_all"] * math.exp(-z / 0.45)
            return sc
        return f

    # ---- 发出网格
    def build(self, lod):
        s = self.s
        b = Build()
        hmax = max(self.top, 1.0)
        sd = LOD_SIDES[lod]
        for pc in self.pieces:
            kind, pts, radii = pc["kind"], pc["pts"], pc["radii"]
            if kind == "trunk":
                tube(b, pts, radii, sd[0], hmax, pc["shade"], pc["dry"], self.moss_fn("trunk"), self.lobe_fn())
            elif kind == "root":
                if lod == 2 and len(pts) > 4:
                    pts, radii = resample(pts, radii, [0, 2, 4, len(pts) - 1])
                tube(b, pts, radii, ROOT_SIDES[lod], hmax, pc["shade"], pc["dry"], self.moss_fn("root"))
            elif kind == "limb":
                if lod == 2:
                    pts, radii = resample(pts, radii, list(range(0, len(pts), 2)) + ([len(pts) - 1] if (len(pts) - 1) % 2 else []))
                tube(b, pts, radii, sd[1], hmax, pc["shade"], pc["dry"], self.moss_fn("limb"))
            elif kind == "sec":
                if lod == 2:
                    continue
                if lod == 1:
                    pts, radii = resample(pts, radii, [0, len(pts) // 2, len(pts) - 1])
                tube(b, pts, radii, sd[2], hmax, pc["shade"], pc["dry"], None)
        keep = LOD_KEEP[lod]
        used = set()
        # 末级细枝：LOD0 全留；LOD1 只留带着叶子的、简化成一段
        for st in self.sites:
            if st["u"] >= keep:
                continue
        for si, pts in enumerate(getattr(self, "sites_pending", [])):
            pass
        for pc in self.pieces:
            if pc["kind"] != "term":
                continue
            if lod == 2:
                continue
            if lod == 1:
                if hash((round(pc["pts"][0].x, 3), round(pc["pts"][0].y, 3), round(pc["pts"][0].z, 3))) % 100 >= 30:
                    continue
                pts, radii = resample(pc["pts"], pc["radii"], [0, len(pc["pts"]) - 1])
                tube(b, pts, radii, sd[3], hmax, pc["shade"], pc["dry"], None)
            else:
                tube(b, pc["pts"], pc["radii"], sd[3], hmax, pc["shade"], pc["dry"], None)
        scale = 1.0 if lod == 0 else keep ** -(s["l1e"] if lod == 1 else s["l2e"])
        for st in self.sites:
            if st["u"] >= keep:
                continue
            sg = LOD_SEGS[lod] if lod else (3 if st["depth"] < 0.30 else 2)
            leaf(b, st, scale, sg, hmax, False, s)
        return b


def crown_dome(t):
    """主枝长度随着生高度的变化：下层最长，往上收，整体是宽而饱满的圆顶。"""
    return 0.55 + 0.45 * math.sin(math.pi * min(1.0, 0.18 + 0.78 * (1.0 - t))) ** 0.8


def crown_narrow(t):
    return 0.45 + 0.55 * math.sin(math.pi * min(1.0, 0.25 + 0.6 * (1.0 - t)))


def spec_for(name):
    base = dict(shape="camphor", leaf=(0.27, 0.38), n_leaf=0.30, n_lobe=0.38, n_crown=0.16, n_up=0.16, fold=0.12, curl=0.34, leaf_pitch=(30, 60), leaf_droop=0.20,
                hollow=0.30, gaps=5, gap_r=(0.45, 0.85), occ_ref=26.0, wobble=0.14, trop=0.30, grav=0.34, fork=48, zmax=14.0, broken=0.0, dead=0.0,
                moss=1.0, moss_h=2.4, moss_branch=0.5, flare_all=0.0, l1e=0.40, l2e=0.41, crown_prof=crown_dome, sec_len=1.0, limb_ratio=(0.50, 0.72), fork_pow=1.0,
                term_len=(0.55, 1.05), per_twig=11)
    if name == "young":
        s = dict(base, height=4.8, leader=3.6, R0=0.105, lean=0.10, roots=5, root_len=0.55, flare=0.35, flare_all=0.05, limbs=6, fork_z=1.1, spread=1.5, el0=42, el1=64,
                 sec=(3, 4), term=(3, 4), leaf=(0.22, 0.32), crown_prof=crown_narrow, per_twig=9, gaps=2, gap_r=(0.30, 0.55), hollow=0.22, moss=0.35, moss_h=0.9, occ_ref=18.0,
                 term_len=(0.45, 0.85), sec_len=0.9, limb_ratio=(0.45, 0.65), grav=0.26)
    elif name == "mature":
        s = dict(base, height=8.8, leader=5.2, R0=0.30, lean=0.28, roots=6, root_len=1.6, flare=0.70, flare_all=0.10, limbs=9, fork_z=2.0, spread=6.3, el0=10, el1=46, trop=0.20, grav=0.42, leaf=(0.36, 0.50),
                 sec=(5, 7), term=(4, 5), per_twig=8, zmax=10.0, top_len=2.6, moss=0.8, moss_h=2.0, broken=0.0, dead=0.04, limb_ratio=(0.52, 0.74), term_len=(0.55, 1.0))
    else:   # old：粗干、明显根系、分枝丰富、冠内有自然空隙
        s = dict(base, height=10.6, leader=6.0, R0=0.50, lean=0.45, roots=7, root_len=2.6, flare=1.05, flare_all=0.18, limbs=11, fork_z=2.4, spread=7.0, el0=8, el1=44, trop=0.18, grav=0.44, zmax=11.0, per_twig=8, top_len=2.8,
                 sec=(5, 7), term=(4, 5), moss=1.25, moss_h=3.2, moss_branch=0.9, broken=0.16, dead=0.12, gaps=8, gap_r=(0.55, 1.05), hollow=0.36, limb_ratio=(0.55, 0.78),
                 term_len=(0.55, 1.1), wobble=0.19, fork_pow=0.9, leaf=(0.36, 0.50))
    return s


VARIANTS = [("young", 9101), ("mature", 9202), ("old", 9303)]


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    only = [x for x in os.environ.get("CAMPHOR_ONLY", "").split(",") if x]
    out = Path(os.environ["CAMPHOR_OUT"]) if os.environ.get("CAMPHOR_OUT") else OUT
    objects = []
    for name, seed in VARIANTS:
        if only and name not in only:
            continue
        tree = Tree(spec_for(name), seed)
        for lod in range(3):
            bd = tree.build(lod)
            ob = bd.object(f"VEG_camphor_{name}_L{lod}")
            objects.append(ob)
            d = ob.dimensions
            nleaf = sum(1 for k in bd.col if k[0] == LEAF) // 3
            print(f"CAMPHOR_TRIS {ob.name} tris={bd.tris()} verts={len(bd.v)} dims={d.x:.2f}x{d.y:.2f}x{d.z:.2f} sites={len(tree.sites)}")
    bpy.ops.object.select_all(action="DESELECT")
    for ob in objects:
        ob.select_set(True)
    out.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=str(out), use_selection=True, axis_forward="-Z", axis_up="Y", apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL", bake_space_transform=True, object_types={"MESH"},
        mesh_smooth_type="FACE", colors_type="LINEAR", add_leaf_bones=False, bake_anim=False)
    print("WUFENG_CAMPHOR_OK", out)


main()
