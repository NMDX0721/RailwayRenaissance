"""巫峰线生态乔木 R4（在 R3 上重做根系/冠层分层/L2 亮度/面数精简；R3 文件原样保留）：香樟（幼树 / 壮年开展 / 老树 + 坡地根系测试）。独立于 R2（build_wufeng_camphor.py 与 WF_Camphor_Kit.fbx 原样保留）和旧 WF_Veg_Kit。

R3 相对 R2：根部重写（独立根脊、沉入土中、不再有裙摆/尖爪）、坡地、树冠加密+叶片缩小、叶簇成团、按覆盖率自动补偿的 LOD、独立阴影代理（_SH）、周期性树皮 UV 周长（color.a）。

结构（按级生长，没有任何实心椭球做冠芯）：
  主干（leader，带根颈外扩与不规则截面） → 主枝（4–11 根，黄金角错开、不对称） → 次级枝 → 末级细枝 → 一片片单独的叶子。
  根：从主干的根颈鼓包里长出去，沿地面浅埋，粗细逐渐收细，鼓包与根在同一曲面上连续（不是贴上去的三角楔）。
  枝条逐级收细、弯曲、分叉角和长度随机；末端收成圆锥尖，枝梢上有叶，不会出现平切口，也不会有悬空叶（每片叶都从枝上长出来）。
  叶片三个细节级共用同一副骨架和叶位，只是留叶比例、叶面积补偿、枝条边数和保留的枝级不同。

顶点约定（AnimeTree 着色器读取）：
  叶：uv0 = (叶随机数, 高度 0..1)            uv1 = (冠内深度 0 外缘..1 深处, 沿叶长 0..1)
  木：uv0 = (绕周长方向的米数, 高度 0..1)     uv1 = (苔藓量 0..1, 沿枝条的弧长米数)    ——纹理沿枝条方向，纵向树皮纹理是顺着枝走的
  color = (种类 0.05 木 / 0.20 叶, 枯黄或树皮浅深, 色调偏移, 1)
命名：VEG_camphorR6_<young|mature|old|mature_slope|old_slope>_L<0..2> / _SH（阴影代理） / GROUND_<name>（坡地测试地面）
  color.a = 木质周长（米）/16，供着色器做可循环的绕周噪声。

用法：blender --background --python-exit-code 1 --python tools/world_assets/build_wufeng_camphor.py
环境变量：CAMPHOR_OUT 指定输出 fbx；CAMPHOR_ONLY=young,mature 只出部分。
"""
import math
import os
import random
from pathlib import Path

import bpy
import numpy as np
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets" / "Models" / "World" / "CamphorProto" / "WF_Camphor_R6.fbx"
UP = Vector((0, 0, 1))
WOOD, LEAF = 0.05, 0.20
GOLDEN = 2.399963

# 细节级：留叶比例、叶片分段、木质边数（主干/主枝/次级/末级）、保留的枝级
LOD_SIDES = {0: (36, 8, 6, 3), 1: (12, 5, 3, 3), 2: (6, 4, 3, 3), 3: (6, 4, 3, 3)}
ROOT_SIDES = (14, 7, 4, 4)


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

    def vert(self, p, a0, h, a1=0.0, a2=0.0, kind=LEAF, dry=0.0, tone=0.0, normal=None, ca=1.0):
        if normal is not None:
            self.n[len(self.v)] = Vector(normal).normalized()
        self.v.append(Vector(p))
        self.uv.append((a0, min(1.0, max(0.0, h))))
        self.uv1.append((a1, a2))
        self.col.append((kind, dry, tone, ca))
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
def tube(b, pts, radii, sides, hmax, shade, dry, moss_fn=None, lobe_fn=None, cap=True, ellipse=None, sink_cap=0.0):
    n = len(pts)
    tang = [(pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]).normalized() for i in range(n)]
    arc = [0.0]
    for i in range(1, n):
        arc.append(arc[-1] + (pts[i] - pts[i - 1]).length)
    ref = Vector((1, 0, 0)) if abs(tang[0].x) < 0.9 else Vector((0, 1, 0))
    if ellipse is not None:
        ref = UP if abs(tang[0].z) < 0.9 else Vector((1, 0, 0))     # 椭圆截面：u 水平（宽），v 竖直（扁）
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
    ca = min(1.0, circ / 16.0)
    ea, eb = (1.0, 1.0) if (ellipse is None or callable(ellipse)) else ellipse
    rings = []
    for i, p in enumerate(pts):
        u, v = frames[i]
        if callable(ellipse):
            ea, eb, rl = ellipse(i / max(1, n - 1))
            u, v = u * math.cos(rl) + v * math.sin(rl), v * math.cos(rl) - u * math.sin(rl)
        r = radii[i]
        j0, j1 = max(i - 1, 0), min(i + 1, n - 1)
        slope = (radii[j1] - radii[j0]) / max(1e-6, arc[j1] - arc[j0])
        ring = []
        for j in range(sides + 1):
            th = (j % sides) * math.tau / sides
            c, s = math.cos(th), math.sin(th)
            rad = u * c + v * s
            sc = lobe_fn(rad, p, i / (n - 1)) if lobe_fn else 1.0
            pos = p + (u * (c * ea) + v * (s * eb)) * (r * sc)
            nrm = ((u * (c * eb) + v * (s * ea)).normalized() - tang[i] * slope).normalized()
            m = moss_fn(pos, nrm) if moss_fn else 0.0
            ring.append(b.vert(pos, j / sides * circ, pos.z / hmax, m, arc[i], WOOD, dry, shade, normal=nrm, ca=ca))
        rings.append(ring)
    for i in range(n - 1):
        for j in range(sides):
            b.f.append((rings[i][j], rings[i][j + 1], rings[i + 1][j + 1], rings[i + 1][j]))
    if cap:
        tip = pts[-1] + tang[-1] * radii[-1] * (1.35 + sink_cap)
        apex = b.vert(tip, 0.0, tip.z / hmax, 0.0, arc[-1] + radii[-1], WOOD, dry, shade, normal=tang[-1], ca=ca)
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
ROWS = {1: (0.5,), 2: (0.30, 0.68), 3: (0.20, 0.48, 0.78), 4: (0.14, 0.36, 0.60, 0.82), 5: (0.10, 0.26, 0.44, 0.64, 0.84)}


def jitter(rng):
    return (rng.uniform(0.86, 1.20), rng.uniform(-0.07, 0.07), rng.gauss(0, 0.42), rng.uniform(-0.14, 0.14), rng.uniform(-0.13, 0.13), rng.uniform(0.55, 1.6))


def leaf(b, st, scale, segs, hmax, mid, spec, dbias=0.0):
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
    rid, dry, tone, depth = st["rid"], st["dry"], st["tone"], min(1.0, st["depth"] + dbias)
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
        left = b.vert(c - side * wl + lift, rid, h, depth, t, LEAF, dry, tone, normal=(shade - side * 0.40 + fwd * (0.30 - 0.55 * t)).normalized())
        right = b.vert(c + side * wr + lift, rid, h, depth, t, LEAF, dry, tone, normal=(shade + side * 0.40 + fwd * (0.30 - 0.55 * t)).normalized())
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


# ---------------------------------------------------------------- 覆盖率（纯 numpy 正交光栅，用来校准 LOD 补偿；不是屏幕渲染）
VIEWS = ((0, 8), (90, 8), (45, 30), (135, 20), (0, 90))
PX = 0.07


def view_basis(az, el):
    a, e = math.radians(az), math.radians(el)
    f = np.array([math.cos(e) * math.cos(a), math.cos(e) * math.sin(a), math.sin(e)])
    right = np.array([-math.sin(a), math.cos(a), 0.0])
    return right, np.cross(f, right)


def tri_arrays(b):
    V = np.array([[v.x, v.y, v.z] for v in b.v], dtype=np.float64).reshape(-1, 3)
    T = []
    for f in b.f:
        for k in range(1, len(f) - 1):
            T.append((f[0], f[k], f[k + 1]))
    return V, np.array(T, dtype=np.int64).reshape(-1, 3)


def make_frame(V):
    fr = []
    for az, el in VIEWS:
        r, u = view_basis(az, el)
        x, y = V @ r, V @ u
        ox, oy = float(x.min()) - 0.8, float(y.min()) - 0.8
        fr.append((ox, oy, int((x.max() - x.min() + 1.6) / PX) + 2, int((y.max() - y.min() + 1.6) / PX) + 2))
    return fr


def raster(V, T, frame):
    out = []
    if len(T) == 0:
        return [np.zeros((H, W), bool) for (_, _, W, H) in frame]
    for (az, el), (ox, oy, W, H) in zip(VIEWS, frame):
        r, u = view_basis(az, el)
        X = ((V @ r - ox) / PX).tolist()
        Y = ((V @ u - oy) / PX).tolist()
        img = np.zeros((H, W), bool)
        for a, b_, c in T.tolist():
            ax, ay, bx, by, cx, cy = X[a], Y[a], X[b_], Y[b_], X[c], Y[c]
            x0 = max(0, int(min(ax, bx, cx))); x1 = min(W - 1, int(max(ax, bx, cx)))
            y0 = max(0, int(min(ay, by, cy))); y1 = min(H - 1, int(max(ay, by, cy)))
            if x1 < x0 or y1 < y0:
                continue
            if x1 - x0 <= 1 and y1 - y0 <= 1:
                img[y0:y1 + 1, x0:x1 + 1] = True
                continue
            den = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy)
            if abs(den) < 1e-9:
                continue
            gx, gy = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
            l1 = ((by - cy) * (gx - cx) + (cx - bx) * (gy - cy)) / den
            l2 = ((cy - ay) * (gx - cx) + (ax - cx) * (gy - cy)) / den
            m = (l1 >= -0.02) & (l2 >= -0.02) & (1 - l1 - l2 >= -0.02)
            img[y0:y1 + 1, x0:x1 + 1] |= m
        out.append(img)
    return out


def areas(imgs):
    return [float(i.sum()) * PX * PX for i in imgs]


def smooth(t, a, b):
    x = min(1.0, max(0.0, (t - a) / (b - a)))
    return x * x * (3 - 2 * x)


# ---------------------------------------------------------------- 树
class Tree:
    def __init__(self, spec, seed):
        self.s = spec
        self.rng = random.Random(seed)
        self.slope_t = math.tan(math.radians(spec["slope"]))
        self.az0 = self.rng.uniform(0, math.tau)           # 冠偏向的主方向：整株不对称
        self.moss_az = self.rng.uniform(0, math.tau)
        self.pieces = []        # dict(kind, pts, radii, level, shade, dry)
        self.sites = []
        self.dead = []
        self.root_shoulders = []
        self.junctions = []
        self.tips = []
        self.grow_trunk()
        self.grow_roots()
        self.grow_limbs()
        self.crown_stats()
        self.fill_twigs()
        self.mark_leaves()
        self.plans = {}

    def gz(self, x, y):
        """地面高度：下坡方向 +X（坡地测试），平地为 0。"""
        a = math.radians(self.s.get("slope_az", 0.0))
        return -self.slope_t * (x * math.cos(a) + y * math.sin(a))

    # ---- 主干
    def grow_trunk(self):
        s, rng = self.s, self.rng
        H = s["height"]
        self.H = H
        lean_az = rng.uniform(0, math.tau)
        zs = [-0.12, 0.0, 0.06, 0.14, 0.26, 0.42, 0.62, 0.9, 1.25, 1.7]
        zmin = -0.12 - self.slope_t * (s["R0"] * 1.6 + 0.3) * 1.0
        if zmin < -0.13:
            zs = [zmin, (zmin - 0.12) * 0.5] + zs
        z = 1.7
        step = 0.75
        top = s["leader"]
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

    # ---- 根（R3 重写）
    def root_path(self, x0, y0, head, L, r0, sway, ph, hump, segs=12, lift=0.0, dive=0.0):
        """R6：三维根曲线。根肩连续、粗细连续衰减（末端仍保留约 0.6 r0 的直径），中心线从根脊开始持续下潜
        （dive = 每米根长下潜的米数），因此根端是“带着直径钻进土里”，而不是水平伸出去再被钝切；
        坡面下坡侧地面比建模平面低时，根仍是向下扎进去的姿态，不会变成悬空木板。"""
        pts, radii = [], []
        x, y, a = x0, y0, head
        step = L / segs
        nz = self.rng.uniform(0, 100)
        for k in range(segs + 1):
            t = k / segs
            r = r0 * (0.60 + 0.40 * (1.0 - t) ** 1.2) * (1.0 + 0.08 * math.sin(t * 7.0 + ph))
            sink = smooth(t, 0.22, 0.80)
            und = 0.15 * math.sin(t * 9.0 + ph * 1.3) * (1.0 - sink)
            dv = dive * L * (smooth(t, 0.06, 1.0) ** 1.1)
            zc = self.gz(x, y) + r * (0.28 + lift * (1.0 - t) ** 1.5 + und + hump * math.sin(math.pi * min(1.0, t * 1.1)) * (1.0 - sink) - 1.1 * sink) - dv
            pts.append(Vector((x, y, zc)))
            radii.append(r)
            a += sway / segs + 0.18 * math.sin(t * 5.0 + ph) + 0.07 * math.sin(t * 12.0 + nz)
            x += math.cos(a) * step
            y += math.sin(a) * step
        return pts, radii

    def root_ellipse(self, ph, base_tall):
        def f(t):
            wide = 1.02 + 0.07 * math.sin(t * 6.0 + ph)                       # R6：近圆截面，不再出现扁平板根
            tall = (1.0 + 0.6 * base_tall * (1.0 - t) ** 2) * (1.0 + 0.06 * math.sin(t * 8.0 + ph * 0.7))
            roll = 0.12 * math.sin(t * 4.0 + ph * 1.9)
            return wide, tall, roll
        return f

    def grow_roots(self):
        s, rng = self.s, self.rng
        n, R0 = s["roots"], s["R0"]
        a0 = rng.uniform(0, math.tau)
        self.root_ell = []
        for i in range(n):
            az = a0 + (i + rng.uniform(-0.65, 0.65)) * math.tau / n
            lf = min(1.8, max(0.40, rng.lognormvariate(0.0, 0.42)))
            if i == 0:
                lf = max(lf, 1.25)
            L = s["root_len"] * lf * 0.95
            r0 = R0 * s["root_r"] * rng.uniform(0.65, 1.10) * (0.75 + 0.40 * lf)
            sway = rng.uniform(-1.3, 1.3)
            ph = rng.uniform(0, math.tau)
            dive = 0.50 + 0.35 * ((math.sin(ph * 12.9898 + i * 78.233) * 43758.5453) % 1.0)   # R6：每根下潜率 0.50–0.85（不用 rng，保持与 R5 同一随机序列，冠层不变）
            hump = rng.uniform(-0.10, 0.28)
            sd0 = 0.50 * R0
            lift = s["root_lift"] * 0.50 * rng.uniform(0.6, 1.3)
            pts, radii = self.root_path(math.cos(az) * sd0, math.sin(az) * sd0, az, L + 0.45 * R0, r0, sway, ph, hump, lift=lift, dive=dive)
            ell = self.root_ellipse(ph, s["root_lift"] * 0.9)
            self.pieces.append(dict(kind="root", pts=pts, radii=radii, level=0, shade=rng.random(), dry=0.35, ell=ell))
            self.root_shoulders.append((az, min(1.0, max(0.30, 1.30 * r0 / R0)), 0.32 * r0 / R0, r0 * 1.6 + 0.06))
            self.junctions.append(Vector((math.cos(az) * R0, math.sin(az) * R0, self.gz(math.cos(az) * R0, math.sin(az) * R0) + 0.2)))
            fork_roll, side, kfork = rng.random(), rng.choice((-1, 1)), rng.randint(4, 7)
            dh, lb_f, rb_f = rng.uniform(0.45, 0.85), rng.uniform(0.8, 1.3), rng.uniform(0.50, 0.72)
            if fork_roll < s["root_fork"]:
                hb = az + sway * kfork / 12.0 + side * dh
                p2, r2 = self.root_path(pts[kfork].x, pts[kfork].y, hb, (L + 0.45 * R0) * (1 - kfork / 12.0) * lb_f, radii[kfork] * rb_f,
                                        -sway * 0.6, ph + 1.7, hump * 0.5, segs=9, lift=lift * 0.3, dive=dive * 0.9)
                # 分叉根从母根里长出来：起点放进母根的截面内，避免露出缝
                p2[0] = p2[0].lerp(pts[kfork], 0.5)
                self.pieces.append(dict(kind="root", pts=p2, radii=r2, level=0, shade=rng.random(), dry=0.35, ell=self.root_ellipse(ph + 1.7, 0.0)))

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
            prof = s["crown_prof"](t) * (1.0 + s["tier"] * math.sin(math.tau * 2.0 * t + self.phase[0]))
            length = s["spread"] * prof * side * rng.uniform(0.82, 1.18)
            el = math.radians(s["el0"] + (s["el1"] - s["el0"]) * t + rng.uniform(-9, 9))
            d = Vector((math.cos(az) * math.cos(el), math.sin(az) * math.cos(el), math.sin(el)))
            r0 = max(0.03, r_leader * rng.uniform(*s["limb_ratio"]) * (1.0 - 0.35 * t))
            self.limb(at, d, length, r0, az, t, i)
        top, rtop = self.trunk_pts[-1], self.trunk_r[-1]
        d = (UP * 0.9 + unit(rng) * 0.25).normalized()
        self.limb(top, d, s.get("top_len", s["spread"] * 0.55), max(0.03, rtop * 0.85), self.az0, 1.0, 99, leader=True)

    def limb(self, at, d, length, r0, az, t, idx, leader=False):
        s, rng = self.s, self.rng
        self.junctions.append(at.copy())
        segs = rng.choice((6, 7, 7, 8))
        pts = self.path(at, d, length, segs, s["wobble"] * rng.uniform(0.7, 1.6), s["trop"] * rng.uniform(0.6, 1.3), s["grav"] * rng.uniform(0.5, 1.5), s["zmax"])
        radii = [r0 * (1.0 - 0.80 * (i / segs) ** 0.85) + 0.008 for i in range(segs + 1)]
        radii[0] *= 1.28
        if len(radii) > 1:
            radii[1] *= 1.10
        self.pieces.append(dict(kind="limb", pts=pts, radii=radii, level=1, shade=rng.random(), dry=0.40))
        broken = (not leader) and rng.random() < s["broken"] and t < 0.6
        if broken:
            cut = rng.randint(3, 4)
            self.pieces[-1] = dict(kind="limb", pts=pts[: cut + 1], radii=radii[: cut + 1], level=1, shade=rng.random(), dry=0.30)
            return
        self.tips.append(pts[-1])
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
            out.z = out.z * 0.55 + 0.22
            fk = math.radians(s["fork"] + rng.uniform(-14, 14))
            nd = (along * math.cos(fk) + out.normalized() * math.sin(fk)).normalized()
            kl = length * rng.uniform(0.28, 0.52) * (1 - 0.45 * u) * s["sec_len"]
            self.secondary(base, nd, kl, rad * rng.uniform(0.42, 0.62), t, rng.random() < s["dead"])

    def secondary(self, at, d, length, r0, t, dead):
        s, rng = self.s, self.rng
        segs = rng.choice((4, 5, 5))
        pts = self.path(at, d, length, segs, s["wobble"] * 1.3, s["trop"] * 0.7, s["grav"] * 0.8, s["zmax"])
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
        self.terminal(pts[-1], (pts[-1] - pts[-2]).normalized(), rng.uniform(*s["term_len"]) * 0.9)

    def terminal(self, at, d, length):
        s, rng = self.s, self.rng
        segs = 3
        pts = self.path(at, d, length, segs, s["wobble"] * 1.5, 0.12, s["grav"] * 0.75, s["zmax"])
        radii = [max(0.006, 0.020 * (1.0 - 0.72 * (i / segs))) for i in range(segs + 1)]
        radii[0] *= 1.15
        self.pieces.append(dict(kind="term", pts=pts, radii=radii, level=3, shade=rng.random(), dry=0.65, keep=rng.random() < s["term_keep"]))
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
        self.lobes = [p for p in self.tips]
        self.gaps = []
        for _ in range(s["gaps"]):
            q = unit(rng)
            q = Vector((q.x * self.cr.x * 0.8, q.y * self.cr.y * 0.8, q.z * self.cr.z * 0.6)) + self.cc
            self.gaps.append((q, rng.uniform(*s["gap_r"])))

    def fill_twigs(self):
        """补叶：冠内凡是半径 0.9 m 内没有任何末梢的格子，就从最近的次级枝/主枝上长一根细枝伸过去（每片叶仍然长在枝上）。
        目的是让叶量分布到整个冠体而不是只挤在枝梢，丰满度来自结构，而不是实心填充或放大叶片。"""
        s, rng = self.s, self.rng
        if s["fill"] <= 0:
            return
        tw = [q for pts in getattr(self, "sites_pending", []) for q in pts]
        P = np.array([[q.x, q.y, q.z] for q in tw])
        anchors = []
        for pc in self.pieces:
            if pc["kind"] in ("sec", "limb") and pc["pts"] not in self.dead:
                anchors += [q for q in pc["pts"][1:]]
        A = np.array([[q.x, q.y, q.z] for q in anchors])
        cell = 0.7
        cc, cr = self.cc, self.cr
        cands = []
        for x in np.arange(cc.x - cr.x, cc.x + cr.x, cell):
            for y in np.arange(cc.y - cr.y, cc.y + cr.y, cell):
                for z in np.arange(cc.z - cr.z, cc.z + cr.z, cell):
                    q = Vector((x + rng.uniform(-0.2, 0.2), y + rng.uniform(-0.2, 0.2), z + rng.uniform(-0.2, 0.2)))
                    if q.z < s["fork_z"] + 0.8 or self.crown_depth(q) < 0.04:
                        continue
                    if any((q - g).length < gr for g, gr in self.gaps):
                        continue
                    cands.append(q)
        rng.shuffle(cands)
        limit = int(len(cands) * s["fill"])
        made = 0
        newp = []
        for q in cands:
            if made >= limit:
                break
            v = np.array([q.x, q.y, q.z])
            if np.sqrt(((P - v) ** 2).sum(1).min()) < 0.8:
                continue
            if newp and np.sqrt(((np.array(newp) - v) ** 2).sum(1).min()) < 0.8:
                continue
            da = np.sqrt(((A - v) ** 2).sum(1))
            j = int(da.argmin())
            if da[j] > 2.8:
                continue
            at = anchors[j]
            d = (q - at)
            L = min(2.0, d.length * 1.05 + 0.2)
            self.terminal(at, d.normalized(), L)
            newp.append((q.x, q.y, q.z))
            made += 1
        self.filled = made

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
            # 叶簇成团：每根末梢的叶数随位置噪声忽多忽少（团心密、团缝疏），但不用实心体填充
            dens = 0.50 + s["clump"] * vnoise(pts[0].x * 0.55, pts[0].y * 0.55, pts[0].z * 0.55)
            total = max(3, int(round(s["per_twig"] * s["twig_k"] * (1 + rng.uniform(-0.2, 0.25)) * dens)))
            phase = rng.uniform(0, math.tau)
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
                lobe_tone = vnoise(lobe.x * 1.3, lobe.y * 1.3, lobe.z * 1.3) * 2.0 - 1.0     # 叶簇一块一块的叶龄/色相差异，而不是每片独立噪点
                tone = max(-1.0, min(1.0, 0.65 * lobe_tone + 0.35 * rng.uniform(-1, 1)))
                self.sites.append(dict(at=at, fwd=fwd, size=size, shape=s["shape"], dry=0.0, rid=rng.random(), u=rng.random(), tone=tone,
                                       depth=depth, jit=jitter(rng), out_lobe=out_lobe, out_crown=out_crown))
        self.make_clumps()
        if s["lowtrim"] > 0:       # 老树：主干下部（低于树高 45%）靠近树干的枝叶大幅减少，露出粗壮主干和主枝
            zc = self.top * 0.45
            keep = []
            for st in self.sites:
                at = st["at"]
                if at.z < zc and math.hypot(at.x, at.y) < s["spread"] * 0.75 and rng.random() < s["lowtrim"] * (1.0 - at.z / zc * 0.5):
                    continue
                keep.append(st)
            self.sites = keep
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
        if s["cull"] > 0:          # 精简冠内不可见叶：被周围叶片围住的深处叶，按概率去掉（外缘与受光叶全部保留）
            self.sites = [st for st in self.sites if not (st["depth"] > 0.62 and rng.random() < s["cull"])]
        if s.get("deep_trim", 0.0) > 0:   # R6.1：老树 LOD0 小幅减面——只去掉被围得最深的内层叶；用位置哈希而不是 rng，保证其余随机流/树冠不变
            def _h(st):
                v = math.sin(st["at"].x * 12.9898 + st["at"].y * 78.233 + st["at"].z * 37.719) * 43758.5453
                return v - math.floor(v)
            self.sites = [st for st in self.sites if not (st["depth"] > s["deep_depth"] and _h(st) < s["deep_trim"])]

    def add_site(self, at, fwd, size, tone_src=None, depth=None, shell=0.0):
        s, rng = self.s, self.rng
        fwd = fwd.normalized()
        fwd.z -= s["leaf_droop"] * rng.uniform(0.4, 1.0)
        fwd.normalize()
        dcrown = self.crown_depth(at)
        depth = dcrown if depth is None else max(dcrown, depth)
        lobe = tone_src if tone_src is not None else self.nearest_lobe(at)
        out_lobe = (at - lobe + Vector((0, 0, 0.001)))
        out_lobe = out_lobe.normalized() if out_lobe.length > 0.05 else UP
        out_crown = (at - self.cc).normalized() if (at - self.cc).length > 0.05 else UP
        lobe_tone = vnoise(lobe.x * 1.3, lobe.y * 1.3, lobe.z * 1.3) * 2.0 - 1.0
        tone = max(-1.0, min(1.0, 0.65 * lobe_tone + 0.35 * rng.uniform(-1, 1)))
        size = size * (1 - 0.16 * dcrown) * (1.0 + 0.12 * shell)
        self.sites.append(dict(at=at, fwd=fwd, size=size, shape=s["shape"], dry=0.0, rid=rng.random(), u=rng.random(), tone=tone,
                               depth=depth, jit=jitter(rng), out_lobe=out_lobe, out_crown=out_crown))

    def make_clumps(self):
        """R5：叶簇。冠层由三级叶簇组成：主冠（主枝端大簇）、次冠（次级枝端中簇）、末端叶团（细枝端小簇）。
        簇内叶片分布在一个压扁椭球里，外壳较密、核心较疏且偏暗；簇与簇之间留出自然空隙。不使用实心体填充。"""
        s, rng = self.s, self.rng
        if s["clump_n"][0] <= 0:
            return
        cl = []
        for pc in self.pieces:
            if pc["kind"] in ("limb", "sec") and pc["pts"] not in self.dead and len(pc["pts"]) > 1:
                d = (pc["pts"][-1] - pc["pts"][-2]).normalized()
                if pc["kind"] == "limb":
                    cl.append((pc["pts"][-1] - d * 0.40 + UP * 0.25, rng.uniform(*s["clump_r"][0]), 0, d))
                else:
                    cl.append((pc["pts"][-1] - d * 0.10 + UP * 0.10, rng.uniform(*s["clump_r"][1]), 1, d))
        for k, pts in enumerate(getattr(self, "sites_pending", [])):
            if rng.random() < s["tuft_p"]:
                d = (pts[-1] - pts[-2]).normalized()
                cl.append((pts[-1], rng.uniform(*s["clump_r"][2]), 2, d))
        for (c, rc, tier, d) in cl:
            ref = 0.5 * (s["clump_r"][tier][0] + s["clump_r"][tier][1])
            dens = 0.55 + 0.9 * vnoise(c.x * 0.6 + 9.0, c.y * 0.6, c.z * 0.6)
            n = max(2, int(round(s["clump_n"][tier] * (rc / ref) ** 2 * dens)))
            for _ in range(n):
                q = unit(rng)
                r = rc * (rng.random() ** 0.42)                       # 偏向外壳
                off = Vector((q.x * r, q.y * r, q.z * r * 0.62))
                at = c + off
                if at.z < s["fork_z"] + 0.6:
                    continue
                if any((at - g).length < gr for g, gr in self.gaps):
                    continue
                local = 1.0 - min(1.0, off.length / max(rc, 1e-3))     # 0=外壳 1=簇心
                outv = (off.normalized() if off.length > 1e-3 else UP)
                fwd = outv * 0.62 + d * 0.28 + unit(rng) * 0.34
                self.add_site(at, fwd, rng.uniform(*s["leaf"]) * 1.18, tone_src=c, depth=local * s["core_dark"], shell=1.0 - local)

    # ---- 苔藓：背阴侧、低处、枝杈夹角与根颈凹处更多，呈斑块而不是均匀涂层
    def moss_fn(self, kind):
        s = self.s
        ma = self.moss_az
        jn = self.junctions

        def f(pos, nrm):
            n = vnoise(pos.x * 2.1, pos.y * 2.1, pos.z * 2.1) * 0.65 + vnoise(pos.x * 7.0, pos.y * 7.0, pos.z * 7.0) * 0.35
            side = max(0.0, nrm.x * math.cos(ma) + nrm.y * math.sin(ma))
            cr = 0.0
            for j in jn:
                d2 = (pos - j).length_squared
                if d2 < 0.6:
                    cr = max(cr, math.exp(-d2 / 0.16))
            if kind == "trunk":
                low = max(0.0, 1.0 - pos.z / s["moss_h"])
                m = (n - 0.42) * 3.0 * (0.25 + 0.75 * side) * (0.35 + low) + 0.8 * cr * (0.3 + 0.7 * n)
            elif kind == "root":
                m = (n - 0.40) * 3.4 * (0.5 + 0.5 * max(0.0, nrm.z)) + 0.5 * cr
            else:
                m = (n - 0.52) * 3.0 * max(0.0, nrm.z) * s["moss_branch"] + 0.7 * cr * (0.3 + 0.7 * n)
            return max(0.0, min(1.0, m * s["moss"]))
        return f

    def lobe_fn(self):
        s = self.s
        p1, p2 = self.phase
        R0 = s["R0"]
        shoulders = self.root_shoulders

        def f(rad, p, t):
            th = math.atan2(rad.y, rad.x)
            z = max(0.0, p.z - self.gz(p.x + rad.x * R0, p.y + rad.y * R0))
            sc = 1.0 + 0.05 * math.sin(3 * th + p1 + p.z * 0.6) + 0.035 * math.sin(5 * th + p2 - p.z * 0.9)
            sc += s["flute"] * (0.6 * math.sin(7 * th + p1 * 1.7 + p.z * 0.35) + 0.4 * math.sin(11 * th + p2 * 1.3 - p.z * 0.55))
            for az, w, amp, zh in shoulders:
                d = angdiff(th, az)
                sc += amp * math.exp(-(d / w) ** 2) * math.exp(-(z / zh) ** 1.6)
            sc += s["flare_all"] * math.exp(-z / 0.45)
            return sc
        return f

    # ---- 发出网格
    def wood(self, lod):
        b = Build()
        hmax = max(self.top, 1.0)
        sd = LOD_SIDES[lod]

        def thin(pts, radii, step):
            idx = list(range(0, len(pts), step))
            if idx[-1] != len(pts) - 1:
                idx.append(len(pts) - 1)
            return resample(pts, radii, idx)
        for pc in self.pieces:
            kind, pts, radii = pc["kind"], pc["pts"], pc["radii"]
            if kind == "trunk":
                if lod >= 1:
                    pts, radii = thin(pts, radii, 2 if lod == 1 else 3)
                tube(b, pts, radii, sd[0], hmax, pc["shade"], pc["dry"], self.moss_fn("trunk"), self.lobe_fn())
            elif kind == "root":
                if lod == 1 and len(pts) > 6:
                    pts, radii = resample(pts, radii, list(range(0, len(pts), 2)) + ([len(pts) - 1] if (len(pts) - 1) % 2 else []))
                elif lod >= 2:
                    continue
                tube(b, pts, radii, ROOT_SIDES[lod], hmax, pc["shade"], pc["dry"], self.moss_fn("root"), ellipse=pc["ell"], sink_cap=-0.20)
            elif kind == "limb":
                if lod >= 1:
                    pts, radii = thin(pts, radii, 2 if lod == 1 else 3)
                tube(b, pts, radii, sd[1], hmax, pc["shade"], pc["dry"], self.moss_fn("limb"))
            elif kind == "sec":
                if lod >= 2:
                    continue
                if lod == 1:
                    pts, radii = resample(pts, radii, [0, len(pts) - 1])
                tube(b, pts, radii, sd[2], hmax, pc["shade"], pc["dry"], None)
            elif kind == "term":
                if lod >= 1 or not pc.get("keep", True):
                    continue
                tp, tr = resample(pc["pts"], pc["radii"], [0, 2, 3])
                tube(b, tp, tr, sd[3], hmax, pc["shade"], pc["dry"], None)
        return b

    def plan(self, lod, n_keep):
        """LOD 叶位选择与按叶簇的面积补偿：外缘/轮廓叶优先保留，被去掉的叶的面积按“可见度权重”交给最近的保留叶。"""
        key = (lod, n_keep)
        if key in self.plans:
            return self.plans[key]
        sites = self.sites
        N = len(sites)
        P = np.array([[st["at"].x, st["at"].y, st["at"].z] for st in sites])
        dep = np.array([st["depth"] for st in sites])
        thr = max(0.75, float(np.quantile(dep, min(1.0, 2.0 * n_keep / max(1, N)))))
        pool = np.nonzero(dep <= thr)[0]
        k = max(8, min(len(pool), n_keep))
        # 最远点采样：保留的叶在冠体上均匀分布（轮廓/外缘优先：只从较外层 75% 里选），再把被去掉的叶的面积交给最近的保留叶
        pp = P[pool]
        ch = [int(np.argmin(dep[pool]))]
        dmin = ((pp - pp[ch[0]]) ** 2).sum(1)
        for _ in range(k - 1):
            j = int(dmin.argmax())
            ch.append(j)
            dmin = np.minimum(dmin, ((pp - pp[j]) ** 2).sum(1))
        kept = np.array(sorted(pool[ch].tolist()), dtype=np.int64)
        A = np.array([st["size"] ** 2 for st in sites])
        Wt = np.array([0.35 + 0.65 * (1.0 - min(1.0, st["depth"])) for st in sites])
        mask = np.ones(N, bool)
        mask[kept] = False
        rem = np.nonzero(mask)[0]
        acc = np.zeros(N)
        PK = P[kept]
        for c0 in range(0, len(rem), 1200):
            ch = rem[c0:c0 + 1200]
            d = ((P[ch][:, None, :] - PK[None, :, :]) ** 2).sum(-1)
            np.add.at(acc, kept[d.argmin(1)], Wt[ch] * A[ch])
        out = (kept, acc[kept] / A[kept])
        self.plans[key] = out
        return out

    def leaves(self, lod, n_keep=None, kappa=1.0, b=None):
        s = self.s
        b = b or Build()
        hmax = max(self.top, 1.0)
        if lod == 0:
            for st in self.sites:
                leaf(b, st, 1.0, 5 if (st["depth"] < 0.10 and st["size"] > 0.36) else 4 if (st["depth"] < 0.14 and st["size"] > 0.30) else (3 if st["depth"] < 0.32 else 2), hmax, False, s)
            return b
        kept, comp = self.plan(lod, n_keep)
        segs = 1
        for idx, c in zip(kept.tolist(), comp.tolist()):
            sc = min(3.2 if lod == 1 else 4.5, math.sqrt(1.0 + kappa * c))
            sc = min(sc, s.get("lod_cap", {}).get(lod, 99.0))
            sc *= s.get("lod_gain", {}).get(lod, 1.0)   # R6.1：young 的 L1/L2 在评审相机下比 L0 覆盖大 8–9%，按实测反向收缩叶尺寸
            leaf(b, self.sites[idx], sc, segs, hmax, False, s, dbias=(s["l2dim"] if lod == 2 else 0.0))
        return b

    def n_keep_for(self, lod, wood_tris):
        per = 2
        return max(8, int((self.s["tgt"][lod] - wood_tris) / per))


def crown_dome(t):
    return 0.55 + 0.45 * math.sin(math.pi * min(1.0, 0.18 + 0.78 * (1.0 - t))) ** 0.8


def crown_narrow(t):
    return 0.45 + 0.55 * math.sin(math.pi * min(1.0, 0.25 + 0.6 * (1.0 - t)))


def spec_for(name):
    import re as _re
    m = _re.match(r"^(young|mature|old)(?:_s(\d+))?(?:_r(\d+))?$", name)
    kind, slope, slope_az = m.group(1), float(m.group(2) or 0), float(m.group(3) or 0)
    base = dict(term_keep=1.0, clump_n=(0, 0, 0), clump_r=((1.0, 1.5), (0.55, 0.85), (0.30, 0.45)), tuft_p=0.5, twig_k=1.0, core_dark=0.5, shape="camphor", leaf=(0.29, 0.40), n_leaf=0.20, n_lobe=0.42, n_crown=0.22, n_up=0.14, fold=0.10, curl=0.30, leaf_pitch=(25, 60), leaf_droop=0.18,
                hollow=0.26, gaps=4, gap_r=(0.45, 0.85), occ_ref=30.0, wobble=0.14, trop=0.26, grav=0.34, tier=0.0, root_lift=0.0, lowtrim=0.0, cull=0.0, l2dim=0.145, fork=48, zmax=9.5, broken=0.0, dead=0.0,
                moss=1.0, moss_h=2.4, moss_branch=0.5, flare_all=0.0, crown_prof=crown_dome, sec_len=1.0, limb_ratio=(0.50, 0.72), fork_pow=1.0,
                term_len=(0.55, 1.05), per_twig=11, fill=0.0, roots=6, root_len=1.3, root_r=0.55, root_fork=0.3, flute=0.03, slope=slope, slope_az=slope_az, clump=1.15,
                tgt={1: 6500, 2: 1500, 3: 1600})
    if kind == "young":
        s = dict(base, height=4.8, leader=3.6, R0=0.105, lean=0.10, roots=4, root_len=0.30, root_r=0.50, root_fork=0.0, flute=0.012, flare_all=0.04, limbs=7, fork_z=1.1,
                 lod_gain={1: 0.96, 2: 0.92}, lod_cap={1: 2.6, 2: 3.3}, spread=1.6, el0=42, el1=64, sec=(3, 4), term=(3, 4), leaf=(0.18, 0.26), crown_prof=crown_narrow, per_twig=10, gaps=2, gap_r=(0.30, 0.55), hollow=0.22,
                 moss=0.35, moss_h=0.9, occ_ref=18.0, root_lift=0.05, l2dim=0.145, term_len=(0.45, 0.85), sec_len=0.9, limb_ratio=(0.45, 0.65), grav=0.26, zmax=7.0, tgt={1: 2800, 2: 700, 3: 900})
    elif kind == "mature":
        s = dict(base, height=8.8, leader=5.2, R0=0.30, lean=0.28, roots=6, root_len=0.95, root_fork=0.35, flute=0.035, flare_all=0.06, limbs=10, fork_z=2.0,
                 spread=7.0, el0=6, el1=44, trop=0.20, sec=(6, 7), term=(4, 5), per_twig=8, fill=1.0, zmax=9.0, top_len=2.2, moss=0.8, moss_h=2.0,
                 limb_ratio=(0.52, 0.74), term_len=(0.55, 1.0), grav=0.30, tier=0.14, root_lift=0.45, cull=0.55, root_r=0.42,
                 term_keep=0.40, clump_n=(138, 40, 7), clump_r=((1.1, 1.7), (0.6, 0.95), (0.30, 0.46)), tuft_p=0.55, twig_k=0.42, core_dark=0.55, gaps=5, gap_r=(0.5, 1.1), occ_ref=40.0)
    else:
        s = dict(base, height=10.2, leader=6.0, R0=0.52, lean=0.45, roots=8, root_len=1.7, root_fork=0.6, flute=0.06, flare_all=0.10, limbs=12, fork_z=2.4,
                 spread=7.8, el0=5, el1=42, trop=0.18, zmax=9.8, per_twig=8, fill=0.35, top_len=2.0, sec=(6, 7), term=(4, 5), moss=1.25, moss_h=3.2, moss_branch=0.9,
                 broken=0.16, dead=0.12, gaps=6, gap_r=(0.5, 1.25), hollow=0.34, limb_ratio=(0.62, 0.82), term_len=(0.55, 1.1), wobble=0.19, fork_pow=0.9,
                 grav=0.30, tier=0.16, root_lift=0.75, lowtrim=0.78, cull=0.55, root_r=0.47, deep_trim=0.20, deep_depth=0.78,
                 term_keep=0.40, clump_n=(124, 36, 7), clump_r=((1.1, 1.7), (0.6, 0.95), (0.30, 0.46)), tuft_p=0.50, twig_k=0.42, core_dark=0.55, occ_ref=40.0)
    return s


VARIANTS = [("young", 9101), ("mature", 9202), ("old", 9303), ("mature_s10", 9202), ("mature_s20", 9202), ("mature_s32", 9202), ("old_s20", 9303), ("old_s32", 9303), ("mature_s20_r110", 9202), ("old_s20_r235", 9303)]


def ground_object(name, slope_t, az=0.0, size=16.0, n=24):
    verts, faces = [], []
    for j in range(n + 1):
        for i in range(n + 1):
            x = (i / n - 0.5) * size
            y = (j / n - 0.5) * size
            verts.append((x, y, -slope_t * (x * math.cos(math.radians(az)) + y * math.sin(math.radians(az)))))
    for j in range(n):
        for i in range(n):
            a = j * (n + 1) + i
            faces.append((a, a + 1, a + n + 2, a + n + 1))
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    me.uv_layers.new(name="UVMap")
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    only = [x for x in os.environ.get("CAMPHOR_ONLY", "").split(",") if x]
    out = Path(os.environ["CAMPHOR_OUT"]) if os.environ.get("CAMPHOR_OUT") else OUT
    objects = []
    kappas = {}
    log = []
    for name, seed in VARIANTS:
        if only and name not in only:
            continue
        base_name = name.split("_")[0]
        tree = Tree(spec_for(name), seed)
        wood = [tree.wood(l) for l in range(4)]
        b0 = tree.leaves(0)
        full = Build()
        full.v, full.f = wood[0].v + b0.v, wood[0].f + [tuple(i + len(wood[0].v) for i in f) for f in b0.f]
        V0, T0 = tri_arrays(full)
        frame = make_frame(V0)
        base_ar = areas(raster(V0, T0, frame))
        base_sum = sum(base_ar)
        tgt_cov = {1: 1.0, 2: 1.08, 3: 0.95}
        # 顶视冠幅与林冠郁闭度：顶视图中被覆盖的面积 / 外接椭圆面积
        top = raster(V0, T0, frame)[4]
        ys, xs = np.nonzero(top)
        ell = math.pi * ((xs.max() - xs.min()) / 2.0) * ((ys.max() - ys.min()) / 2.0) * PX * PX
        log.append(f"R6_STAT {name} L0 area_views={[round(a, 1) for a in base_ar]} top_closure={base_ar[4] / max(ell, 1e-6):.3f} sites={len(tree.sites)}")
        builds = {0: (wood[0], b0)}
        for lod in (1, 2, 3):
            n_keep = tree.n_keep_for(lod, wood[lod].tris())
            if only == [] and False:
                pass
            Vw, Tw = tri_arrays(wood[lod])
            wimg = raster(Vw, Tw, frame)
            key = (base_name, lod)
            if key not in kappas:
                lo, hi = 0.0, 8.0
                for _ in range(8):
                    mid = (lo + hi) / 2
                    lv = tree.leaves(lod, n_keep, mid)
                    Vl, Tl = tri_arrays(lv)
                    limg = raster(Vl, Tl, frame)
                    ratio = sum(areas([a | b for a, b in zip(wimg, limg)])) / base_sum
                    if ratio < tgt_cov[lod]:
                        lo = mid
                    else:
                        hi = mid
                kappas[key] = (lo + hi) / 2
            kappa = kappas[key]
            lv = tree.leaves(lod, n_keep, kappa)
            Vl, Tl = tri_arrays(lv)
            limg = raster(Vl, Tl, frame)
            ar = areas([a | b for a, b in zip(wimg, limg)])
            log.append(f"R6_STAT {name} LOD{lod} kept={n_keep}/{len(tree.sites)} kappa={kappa:.2f} cov_ratio_sum={sum(ar) / base_sum:.3f} per_view={[round(a / b, 3) for a, b in zip(ar, base_ar)]}")
            builds[lod] = (wood[lod], lv)
        for lod in range(4):
            w, lv = builds[lod]
            bd = Build()
            bd.v = w.v + lv.v
            off = len(w.v)
            bd.f = w.f + [tuple(i + off for i in f) for f in lv.f]
            bd.uv, bd.uv1, bd.col = w.uv + lv.uv, w.uv1 + lv.uv1, w.col + lv.col
            bd.n = dict(w.n)
            bd.n.update({k + off: v for k, v in lv.n.items()})
            nm = f"VEG_camphorR6_{name}_L{lod}" if lod < 3 else f"VEG_camphorR6_{name}_SH"
            ob = bd.object(nm)
            objects.append(ob)
            d = ob.dimensions
            log.append(f"R6_TRIS {nm} tris={bd.tris()} verts={len(bd.v)} dims={d.x:.2f}x{d.y:.2f}x{d.z:.2f}")
        if tree.s["slope"] > 0:
            objects.append(ground_object(f"GROUND_{name}", tree.slope_t, tree.s.get("slope_az", 0.0)))
    for l in log:
        print(l)
    bpy.ops.object.select_all(action="DESELECT")
    for ob in objects:
        ob.select_set(True)
    out.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=str(out), use_selection=True, axis_forward="-Z", axis_up="Y", apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL", bake_space_transform=True, object_types={"MESH"},
        mesh_smooth_type="FACE", colors_type="LINEAR", add_leaf_bones=False, bake_anim=False)
    (out.parent / (out.stem + "_stats.txt")).write_text("\n".join(log), encoding="utf-8")
    print("WUFENG_CAMPHOR_R6_OK", out)


main()
