"""地表散件第一批：碎石、岩片、层状岩、砂砾、自然石堆（第二轮：风化形体）。

形体做法：细分球体 → 一组大断裂面削切（边缘按不均匀半径倒角）→ 沿棱线局部崩角 → 浅蚀坑与起伏 → 减面。
层状岩是一整块岩体：每层厚薄、进退不一，层缝时深时合，再切一道错位断口，不是几块石板叠放。
顶点约定（Assets/Models/World/Scatter/AnimeRock.shader）：
  uv.x 每块石头的随机数；uv.y 离资产地面的高度（米）；
  color.r 允许长苔的程度（小石子为 0）；color.g 岩性（0 冷灰、0.5 暖灰、1 风化砂岩）；
  color.b 凹凸（<0.5 凹处，>0.5 凸棱）；color.a 石头半宽（米，上限 1）。
命名：SCT_<种类>_<变体>_L<细节级 0..2>。输出在 Assets/Models/World/Scatter（不在 Resources，验收通过前不进正式版本）。

用法：blender --background --python tools/world_assets/build_wufeng_rocks.py
"""
import math
import random
from pathlib import Path

import bmesh
import bpy
from mathutils import Euler, Vector, noise
from mathutils.bvhtree import BVHTree
from mathutils.interpolate import poly_3d_calc
from mathutils.kdtree import KDTree

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / "Assets" / "Models" / "World" / "Scatter" / "WF_Scatter_Stones.fbx"

COOL, WARM, SAND = 0.0, 0.5, 1.0
# 每级细节的目标三角面数：大块石、中型石、小石子
ROUND = ROOT / "Assets" / "Resources" / "Vegetation" / "WF_Rock_Round.fbx"      # 游戏里的圆润风化岩块
GAME = ROOT / "Assets" / "Resources" / "Vegetation" / "WF_Rock_Game.fbx"        # 游戏里的棱角岩、片岩、苔藓岩
TRIS = {"round": (2600, 760, 180), "cobble": (420, 150, 56), "block": (2600, 760, 200), "mid": (900, 300, 90), "small": (110, 56, 24), "hero": (7000, 1500, 320)}
# 主岩石（cluster 第一变体）单独塑形。方向按验收机位定：R 画面右、F 朝相机、U 向上
HERO_R, HERO_F, HERO_U = Vector((1, 0.055, 0)).normalized(), Vector((0.055, -1, 0)).normalized(), Vector((0, 0, 1))
CLOCK = {}

def ico(subdivisions):
    if subdivisions not in CLOCK:
        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=subdivisions, radius=1.0)
        bm.verts.ensure_lookup_table()
        CLOCK[subdivisions] = ([v.co.copy() for v in bm.verts], [tuple(v.index for v in f.verts) for f in bm.faces])
        bm.free()
    return CLOCK[subdivisions]


def smooth01(t):
    t = min(1.0, max(0.0, t))
    return t * t * (3.0 - 2.0 * t)


def reduce(verts, faces, target):
    """减面（保形塌边），返回新的顶点与三角面。"""
    if len(faces) <= target:
        return verts, faces
    me = bpy.data.meshes.new("tmp")
    me.from_pydata(verts, [], faces)
    ob = bpy.data.objects.new("tmp", me)
    bpy.context.scene.collection.objects.link(ob)
    mod = ob.modifiers.new("d", "DECIMATE")
    mod.ratio = target / len(faces)
    ev = ob.evaluated_get(bpy.context.evaluated_depsgraph_get())
    low = ev.to_mesh()
    low.calc_loop_triangles()
    out_v = [v.co.copy() for v in low.vertices]
    out_f = [tuple(t.vertices) for t in low.loop_triangles]
    ev.to_mesh_clear()
    bpy.data.objects.remove(ob)
    bpy.data.meshes.remove(me)
    return out_v, out_f


def exposure(verts, faces):
    """每个顶点的凹凸：相对周围顶点沿法线凸出为正。"""
    near = [set() for _ in verts]
    normal = [Vector() for _ in verts]
    for f in faces:
        n = (verts[f[1]] - verts[f[0]]).cross(verts[f[2]] - verts[f[0]])
        for i, a in enumerate(f):
            normal[a] += n
            near[a].update((f[(i + 1) % 3], f[(i + 2) % 3]))
    out = []
    for i, v in enumerate(verts):
        if not near[i] or normal[i].length == 0:
            out.append(0.5)
            continue
        mean = sum((verts[j] for j in near[i]), Vector()) / len(near[i])
        edge = sum((verts[j] - v).length for j in near[i]) / len(near[i])
        out.append(min(1.0, max(0.0, 0.5 + 2.2 * (v - mean).dot(normal[i].normalized()) / max(edge, 1e-6))))
    return out


def seat(out, sink, deepest):
    """埋入深度：大多数方向上石面都已经不再向外鼓的高度才露出地面，倒扣的部分留在土里。不改变露出部分的形状。"""
    low = min(p.z for p in out)
    high = max(p.z for p in out)
    middle_x = sum(p.x for p in out) / len(out)
    middle_y = sum(p.y for p in out) / len(out)
    bands, sectors = 20, 16
    reach = [[0.0] * sectors for _ in range(bands)]
    for p in out:
        b = min(bands - 1, int((p.z - low) / max(high - low, 1e-5) * bands))
        k = int((math.atan2(p.y - middle_y, p.x - middle_x) / math.tau % 1.0) * sectors) % sectors
        reach[b][k] = max(reach[b][k], math.hypot(p.x - middle_x, p.y - middle_y))
    turns = sorted(next(i for i in range(bands) if reach[i][k] >= 0.9 * max(r[k] for r in reach)) for k in range(sectors))
    level = turns[int(sectors * 0.7)] / bands                    # 十个方向里七个在这个高度以上不再倒扣
    return min(deepest, max(sink, level))


def area_normals(verts, faces):
    out = [Vector() for _ in verts]
    for f in faces:
        n = (verts[f[1]] - verts[f[0]]).cross(verts[f[2]] - verts[f[0]])
        for a in f:
            out[a] += n
    return [n.normalized() if n.length else Vector((0, 0, 1)) for n in out]


def hard_normals(verts, faces, soft, keep=0.945, mix=0.2):
    """按角度分组的硬表面法线：夹角小于约 19° 的相邻面合在一起，超过的保持棱线；掺一点原网格法线压住减面碎面。"""
    area = [(verts[f[1]] - verts[f[0]]).cross(verts[f[2]] - verts[f[0]]) for f in faces]
    unit = [n.normalized() for n in area]
    around = [[] for _ in verts]
    for i, f in enumerate(faces):
        for a in f:
            around[a].append(i)
    out = []
    for i, f in enumerate(faces):
        corners = []
        for k, a in enumerate(f):
            hard = sum((area[j] for j in around[a] if unit[j].dot(unit[i]) >= keep), Vector()).normalized()
            extra = soft[i][k] if soft[i][k].dot(unit[i]) >= keep else hard
            corners.append(hard.lerp(extra, mix).normalized())
        out.append(corners)
    return out


def carry_normals(dense, dense_faces, normals, low, low_faces, crease):
    """减面后的每个面角从原来的高密度网格取法线：大断面保持一个平面的受光，减面的三角形不显出波纹。"""
    tree = BVHTree.FromPolygons(dense, dense_faces)

    def sample(point):
        hit, _, index, _ = tree.find_nearest(point)
        ids = dense_faces[index]
        weights = poly_3d_calc([dense[j] for j in ids], hit)
        return sum((normals[j] * w for j, w in zip(ids, weights)), Vector()).normalized()

    # 同一个顶点在各面上用同一条法线（面与面之间才连续）；只有跨棱线的面角单独取自己这一侧的
    shared = [sample(p) for p in low]
    out = []
    for f in low_faces:
        a, b, c = (low[i] for i in f)
        flat = (b - a).cross(c - a).normalized()
        middle = (a + b + c) / 3
        corners = []
        for i in f:
            n = shared[i]
            if n.dot(flat) < crease:
                n = sample(low[i].lerp(middle, 0.3))
            corners.append(n if n.dot(flat) > (crease if crease > 0.9 else 0.6) else flat)
        out.append(corners)
    return out


def toward(r, f, u):
    return (HERO_R * r + HERO_F * f + HERO_U * u).normalized()


def pull_in(p, n, cut):
    """把顶点沿它到石心（原点）的连线收进去，让它在法线 n 方向退 cut 米。切出的面和沿 n 直压相同，
    但顶点不会挤到一起翻折：直压在棱角处会叠出成千对互相穿插的细三角，减面后就是黑色梳齿条纹。"""
    along = p.dot(n)
    if along > 1e-6:
        p *= max(0.2, (along - cut) / along)


def sculpt(out, off):
    """主岩石：几道不对称的大断面、几处崩角、两块片状剥落、两条带错台的节理。
    返回每个顶点的凹凸提示（新鲜断面略亮）和到两条节理的距离（裂缝画在几何的槽里）。"""
    heart = sum(out, Vector()) / len(out)
    reach = lambda n: max((p - heart).dot(n) for p in out)

    def far(n):
        return max(out, key=lambda p: (p - heart).dot(n)).copy()

    fresh = [0.0] * len(out)
    # 大断面：沿方向 n 削掉 depth 米
    for r, f, u, depth in ((-0.8, 0.3, 0.55, 0.105), (0.05, 0.55, 0.83, 0.065), (0.62, 0.78, 0.05, 0.095), (0.92, 0.18, -0.12, 0.060),
                           (0.72, -0.55, 0.42, 0.095), (-0.6, 0.78, -0.08, 0.060), (-0.35, -0.7, 0.62, 0.075), (-0.18, 0.94, 0.30, 0.030)):
        n = toward(r, f, u)
        d = reach(n) - depth
        for p in out:
            over = (p - heart).dot(n) - d
            if over > -0.004:
                pull_in(p, n, over if over > 0.004 else (over + 0.004) ** 2 / 0.016)
    # 崩角：只在 radius 内削
    # 崩角只开在石身中上部：贴地的崩角会在石脚留下发黑的方口
    for r, f, u, depth, radius in ((0.38, 0.6, 0.72, 0.058, 0.15), (1.0, 0.35, 0.18, 0.048, 0.17), (-0.85, 0.5, 0.12, 0.055, 0.17),
                                   (-0.2, 0.45, 0.88, 0.036, 0.11)):
        n = toward(r, f, u)
        c = far(n)
        d = (c - heart).dot(n) - depth
        side = n.orthogonal().normalized()
        for i, p in enumerate(out):
            span = (p - c).length * (1.0 + noise.noise(p * 5.0 + off) * 0.16)
            over = (p - heart).dot(n) + (p - c).dot(side) * 0.04 - d
            if span < radius and over > 0:
                pull_in(p, n, over * smooth01((radius - span) / (radius * 0.13)))
                fresh[i] = 1.0
    # 片状剥落：沿一个面揭掉薄薄一层，留下一道台阶（端头那块贴地的台阶会发黑成方口，不开）
    for face, edge, depth, radius in (((-0.2, 0.96, 0.18), (0.35, 0.0, -0.94), 0.026, 0.27),):
        n, e = toward(*face), toward(*edge)
        c = far(n)
        d = (c - heart).dot(n) - depth
        for i, p in enumerate(out):
            line = (p - c).dot(e) + noise.noise(p * 5.0 + off) * 0.010 + abs(noise.noise(p * 3.0 - off)) * 0.022
            over = (p - heart).dot(n) - d
            if over > 0 and (p - c).length < radius and line > -0.01:
                pull_in(p, n, over * smooth01((line + 0.01) / 0.034) * smooth01((radius - (p - c).length) / 0.04))
                fresh[i] = 1.0
    # 节理：浅槽加一侧错台
    normals_now = [p.normalized() for p in out]
    joints = [[9.0, 9.0] for _ in out]
    for k, (normal, spot, depth, width, step, near) in enumerate((
            ((0.88, 0.12, 0.46), (0.02, 0.75, 0.66), 0.012, 0.024, 0.007, 0.24),
            ((0.05, 0.28, 0.96), (0.95, 0.30, 0.15), 0.007, 0.022, 0.011, 0.24))):
        m = toward(*normal)
        c = far(toward(*spot))
        for i, p in enumerate(out):
            d = (p - c).dot(m) + noise.noise(p * 4.5 + off * (k + 2)) * 0.020 + abs(noise.noise(p * 9.0 - off)) * 0.004
            span = (p - c).length
            mask = smooth01((near - span) / (near * 0.45))
            if k == 1:                                   # 端头这条节理到石脚前收掉，否则贴地处挤出一个黑口
                mask *= smooth01((p.z - 0.04) / 0.08)
            if mask > 0:
                dip = max(0.0, 1.0 - abs(d) / width) * depth + smooth01(d / 0.024) * step * max(0.0, 1.0 - d / 0.12)
                p -= normals_now[i] * dip * mask
            joints[i][k] = d if mask > 0.3 else 9.0     # 范围外一律给同号大值，插值不会凭空画出缝
    return fresh, joints


class Build:
    def __init__(self, lod):
        self.lod = lod
        self.v, self.f, self.uv, self.col = [], [], [], []
        self.crisp = set()
        self.joint = []
        self.normals = {}                                    # 面序号 → 三个面角的法线

    def stone(self, rng, at, half, kind, tone, cuts=11, flat=False, tilt=0.0, sink=0.22, yaw=None, wedge=False,
              moss=0.0, strata=False, hero=False):
        """一块风化石头。half 三个半轴（米），sink 埋入地面的高度比例。"""
        rid = rng.random()
        shape = random.Random(rng.randrange(1 << 30))     # 各细节级用同一组削面，轮廓一致
        planes = []
        for i in range(cuts):
            n = Vector((shape.gauss(0, 1), shape.gauss(0, 1), shape.gauss(0, 1))).normalized()
            if flat:                                      # 岩片：削面多在四周
                n = Vector((n.x, n.y, n.z * 0.15)).normalized()
            planes.append((n, shape.uniform(0.54, 0.86) if flat else shape.uniform(0.42, 0.72)))
        if flat:
            planes.append((Vector((shape.uniform(-0.12, 0.12), shape.uniform(-0.12, 0.12), 1)).normalized(), 0.55))
            planes.append((Vector((0, 0, -1)), 0.55))
        if wedge:                                         # 一两道斜切：尖顶、斜面，不是圆墩
            for side in (1, -1):
                n = Vector((side * shape.uniform(0.5, 1.0), shape.uniform(-0.5, 0.5), shape.uniform(0.55, 1.0))).normalized()
                planes.append((n, shape.uniform(0.38, 0.55) if side > 0 else shape.uniform(0.52, 0.68)))
        yaw = shape.random() * math.tau if yaw is None else yaw
        turn = Euler((shape.uniform(-tilt, tilt), shape.uniform(-tilt, tilt), yaw)).to_matrix()
        off = Vector((shape.random() * 31.0, shape.random() * 17.0, shape.random() * 7.0))

        verts, faces = ico(7 if hero else 5 if kind == "block" else 4 if kind == "mid" else 2)
        detail = kind != "small"
        extra = random.Random(int(off.x * 9973) + int(off.y * 131))
        if detail and not flat and not strata:
            start = extra.random() * math.tau
            for i in range(2 if kind == "block" else 1):
                a = start + i * extra.uniform(2.0, 3.6)
                n = Vector((math.cos(a), math.sin(a), extra.uniform(0.45, 1.1))).normalized()
                planes.append((n, extra.uniform(0.47, 0.60)))

        # 大断裂面。倒角半径沿表面不均匀：有的棱锋利，有的磨圆
        out, bevel = [], []
        for v in verts:
            p = v.copy()
            k = 0.004 + 0.028 * max(0.0, noise.noise(p * 1.6 + off)) if detail else 0.008
            if hero:
                k = 0.003 + 0.007 * max(0.0, noise.noise(p * 1.6 + off))
            bevel.append(k)
            for _ in range(2):
                for n, d in planes:
                    over = p.dot(n) - d
                    if over > -k:
                        cut = over if over > k else (over + k) ** 2 / (4 * k)
                        if hero:
                            pull_in(p, n, cut)
                        else:
                            p -= n * cut
            out.append(p)

        # 崩角：在两个以上削面交会的棱线上挖掉小块
        chips = []
        if detail:
            edges = [p for p in out if sum(1 for n, d in planes if p.dot(n) - d > -0.03) >= 2]
            for _ in range(shape.randint(3, 5) if edges and not hero else 0):
                c = edges[shape.randrange(len(edges))].copy()
                n = (c.normalized() + Vector((shape.gauss(0, 0.45), shape.gauss(0, 0.45), shape.gauss(0, 0.45)))).normalized()
                depth, radius = shape.uniform(0.05, 0.15), shape.uniform(0.2, 0.42)
                d = c.dot(n) - depth
                chips.append((c, n, d, radius))
                for p in out:
                    reach = (p - c).length
                    over = p.dot(n) - d
                    if reach < radius and over > 0:
                        p -= n * over * smooth01((radius - reach) / (radius * 0.12))

        # 每个顶点落在哪些断面上：用来给平整的受光法线，也让这些面少起伏
        facing = []
        for p, k in zip(out, bevel):
            on = []
            if detail and not strata and not hero:
                for c, n, d, radius in chips:
                    if (p - c).length < radius * 0.9:
                        w = smooth01(1.0 - abs(p.dot(n) - d) / 0.012)
                        if w > 0:
                            on.append((n, w * 1.4))
                for n, d in planes:
                    w = smooth01(1.0 - abs(p.dot(n) - d) / (k + 0.006))
                    if w > 0:
                        on.append((n, w))
            facing.append(on)

        # 层理：同一块岩体里每层进退、厚薄不同，层缝时深时浅，一道错位断口
        if strata:
            bounds, z = [], -0.62
            while z < 0.62:
                z += shape.uniform(0.09, 0.3)
                bounds.append(z)
            steps = [shape.uniform(0.78, 1.14) for _ in range(len(bounds) + 1)]
            slide = [Vector((shape.uniform(-0.05, 0.05), shape.uniform(-0.05, 0.05), 0)) for _ in steps]
            fault = Vector((1, shape.uniform(-0.5, 0.5), shape.uniform(-0.2, 0.2))).normalized()
            fault_at = shape.uniform(-0.25, 0.35)
            drop = shape.uniform(0.035, 0.065)
            for p in out:
                side = p.dot(fault) - fault_at
                across = smooth01(side / 0.22 + 0.5)
                moved = p.z + drop * across
                h = moved + noise.noise(Vector((p.x * 1.8, p.y * 1.8, 0.0)) + off) * 0.09
                i = sum(1 for b in bounds if b < h)
                s = steps[i]
                shift = slide[i].copy()
                for j, b in enumerate(bounds):
                    near = abs(h - b)
                    if near < 0.055:
                        other = j if i != j else j + 1
                        mix = 0.5 - 0.5 * near / 0.055
                        s += (steps[other] - s) * mix
                        shift = shift.lerp(slide[other], mix)
                        joined = smooth01(noise.noise(p * 1.4 + off * 2) * 2.2 + 0.55)      # 0 处两层长在一起
                        s *= 1.0 - 0.17 * joined * (1.0 - near / 0.055)
                crack = max(0.0, 1.0 - abs(side) / 0.07)
                s *= 1.0 - 0.09 * crack
                p.x = p.x * s + shift.x
                p.y = p.y * s + shift.y
                p.z += drop * 0.6 * across

        # 浅蚀坑与起伏
        for p, on in zip(out, facing):
            calm = 0.04 if hero else 1.0 - 0.8 * min(1.0, sum(w for _, w in on))       # 大断面上几乎不起伏
            worn = smooth01(noise.noise(p * 1.1 - off) * 3.0) if detail else 0.0
            pit = max(0.0, 1.0 - abs(noise.noise(p * 3.7 + off)) * 2.6) ** 3 * worn if detail else 0.0
            p *= 1.0 + (noise.noise(p * 2.1 + off) * 0.014 - pit * (0.0 if hero else 0.022) + noise.noise(p * 9.0 + off) * 0.005 * worn) * calm

        out = [turn @ Vector((p.x * half[0], p.y * half[1], p.z * half[2])) * 1.3 for p in out]
        fresh = joints = None
        if hero:
            fresh, joints = sculpt(out, off)
        if detail:
            sink = seat(out, 0.58 if hero else sink + 0.04, 0.38 if flat else 0.63 if hero else 0.52)   # 扁石埋浅些，免得只露一条边# 埋到接近最宽处，不用角点着地
            smooth = area_normals(out, faces)
            for i, on in enumerate(facing):
                if on:
                    target = sum((turn @ Vector((n.x / half[0], n.y / half[1], n.z / half[2])).normalized() * w for n, w in on), Vector())
                    pull = 0.88 * min(1.0, max(w for _, w in on))
                    smooth[i] = smooth[i].lerp(target.normalized(), pull).normalized()
            dense, dense_faces = out, faces
            out, faces = reduce(out, faces, TRIS["hero" if hero else kind][self.lod])
            carried = carry_normals(dense, dense_faces, smooth, out, faces, 0.925 if hero else 0.86)
            if hero:
                carried = hard_normals(out, faces, carried)
            if hero:                                             # 减面后的顶点从原网格取新鲜度和节理距离
                tree = KDTree(len(dense))
                for i, p in enumerate(dense):
                    tree.insert(p, i)
                tree.balance()
                near = [tree.find(p)[1] for p in out]
                fresh, joints = [fresh[i] for i in near], [joints[i] for i in near]
        elif self.lod or max(half) < 0.016:               # 砂粒和远处的小石子：20 面
            low_v, faces = ico(1)
            big = [max(verts, key=lambda v: v.dot(c)) for c in low_v]
            index = {tuple(v): i for i, v in enumerate(verts)}
            out = [out[index[tuple(v)]] for v in big]
        shown = exposure(out, faces)
        low = min(p.z for p in out)
        high = max(p.z for p in out)
        lift = Vector(at) - Vector((0, 0, low + (high - low) * sink))
        base = len(self.v)
        first = len(self.f)
        width = min(1.0, max(half[0], half[1]))
        heart = sum(out, Vector()) / len(out) + lift
        sides = sorted(((turn @ n).normalized() for n, d in planes), key=lambda n: abs(abs(n.z) - 0.55))
        first_joint = sides[extra.randrange(max(1, len(sides) // 3))]
        second_joint = max(sides, key=lambda n: n.cross(first_joint).length)
        shift = (extra.uniform(-0.12, 0.12) * width, extra.uniform(-0.22, 0.22) * width)
        if hero:
            rid += 2.0                                           # 着色器据此识别主岩石
            shown = [max(e, 0.60) if f > 0.5 else e for e, f in zip(shown, fresh)]
        for i, (p, e) in enumerate(zip(out, shown)):
            q = p + lift
            self.v.append(q)
            self.uv.append((rid, q.z - at[2]))
            self.col.append((moss, tone, e, width))
            self.joint.append(tuple(joints[i]) if hero else
                              ((q - heart).dot(first_joint) - shift[0], (q - heart).dot(second_joint) - shift[1]) if detail else (9.0, 9.0))
        self.f.extend(tuple(base + i for i in f) for f in faces)
        if detail:
            self.normals.update((first + i, n) for i, n in enumerate(carried))
        else:
            self.crisp.update(range(first, len(self.f)))
        if moss >= 0.5 and detail and self.lod < 2:
            self.cushion(shape, [p + lift for p in out], faces, at[2], rid, tone, width, off, hero, lift if hero else None)
        if hero:                                                 # 脚下贴着几块崩落的碎石，打断接地的直线
            foot = [p + lift for p in out if abs(p.z + lift.z - at[2]) < 0.03]
            for r, f, s in ((-0.55, 0.8, 0.034), (-0.1, 1.0, 0.050), (0.12, 1.0, 0.024), (0.45, 0.85, 0.040), (0.8, 0.55, 0.028),
                            (-0.9, 0.35, 0.044), (1.0, 0.1, 0.036)):
                n = toward(r, f, 0.0)
                side = abs(r) >= 0.9
                c = max(foot, key=lambda p: (p - heart).dot(n)) + n * s * 2.4
                into = self if side else Build(self.lod)          # 去掉的几块照样取随机数，伴石和碎屑位置不变
                s *= 0.85                                        # 扁碎石，整体压低后半埋在脚下
                start = len(into.col)
                into.stone(rng, (c.x, c.y, at[2] - s * 0.04), (s * 1.45, s, s * 0.46), "small", tone, cuts=7, tilt=0.3, sink=0.55)
                into.col[start:] = [(m, tn, min(e, 0.36), w) for m, tn, e, w in into.col[start:]]   # 脚下碎石不发白

    def worn(self, rng, at, radius, stretch, squash, tone, main, moss):
        """圆润风化岩块：不对称的卵形整体，上面是几处磨钝的风化面、浅凹和局部崩角。"""
        off = Vector((rng.random() * 31.0, rng.random() * 17.0, rng.random() * 7.0))
        pick = random.Random(rng.randrange(1 << 30))
        verts, faces = ico(6 if main else 4)
        turn = Euler((0.0, 0.0, pick.random() * math.tau)).to_matrix()
        lean = Vector((pick.uniform(-0.16, 0.16), pick.uniform(-0.16, 0.16), 0.0))
        out = []
        for v in verts:
            k = 1.0 + noise.noise(v * 1.2 + off) * 0.17 + noise.noise(v * 2.9 + off) * 0.035
            p = Vector((v.x * stretch[0] * k, v.y * stretch[1] * k, max(v.z, -0.55) * squash * k))
            p += lean * p.z
            out.append(turn @ p * radius)
        heart = sum(out, Vector()) / len(out)

        def heading(low):
            a, z = pick.random() * math.tau, pick.uniform(low, 1.0)
            r = math.sqrt(max(0.0, 1.0 - z * z))
            return Vector((math.cos(a) * r, math.sin(a) * r, z))

        far = lambda n: max(out, key=lambda p: (p - heart).dot(n)).copy()
        fresh = [0.0] * len(out)
        # 风化面：削得浅，棱磨钝但看得出转折
        for i in range(14 if main else 8):
            n = heading(-0.15)
            d = (far(n) - heart).dot(n) - radius * pick.uniform(0.10, 0.24)
            soft = radius * pick.uniform(0.006, 0.030) if i % 4 else radius * 0.07
            for p in out:
                over = (p - heart).dot(n) - d
                if over > -soft:
                    p -= n * (over if over > soft else (over + soft) ** 2 / (4 * soft))
        if main:
            for i in range(3):                                   # 浅凹
                c = far(heading(0.0))
                reach, depth = radius * pick.uniform(0.28, 0.45), radius * pick.uniform(0.03, 0.06)
                for p in out:
                    t = (p - c).length / reach
                    if t < 1:
                        p -= (p - heart).normalized() * depth * (1 - t * t) ** 2
            for i in range(4):                                   # 崩角
                n = heading(-0.05)
                c = far(n)
                tilt = (n + heading(-0.3) * 0.55).normalized()
                d = (c - heart).dot(tilt) - radius * pick.uniform(0.07, 0.12)
                reach = radius * pick.uniform(0.28, 0.42)
                for j, p in enumerate(out):
                    span = (p - c).length * (1.0 + noise.noise(p * 5.0 + off) * 0.08)
                    over = (p - heart).dot(tilt) - d
                    if span < reach and over > 0:
                        p -= tilt * over * smooth01((reach - span) / (reach * 0.22))
                        fresh[j] = 1.0
        joints = [[9.0, 9.0] for _ in out]                       # 圆润岩块不开节理槽：低面数下槽口会成锯齿
        smooth = area_normals(out, faces)
        dense = out
        out, faces2 = reduce(out, faces, TRIS["round" if main else "cobble"][self.lod])
        carried = carry_normals(dense, faces, smooth, out, faces2, 0.94)
        tree = KDTree(len(dense))
        for i, p in enumerate(dense):
            tree.insert(p, i)
        tree.balance()
        near_dense = [tree.find(p)[1] for p in out]
        shown = [max(e, 0.60) if fresh[j] > 0.5 else e for e, j in zip(exposure(out, faces2), near_dense)]
        lift = Vector(at) + Vector((0, 0, radius * squash * 0.12))
        base, first = len(self.v), len(self.f)
        rid = pick.random() + 4.0                                # 着色器据此识别圆润岩块
        width = min(1.0, radius * max(stretch))
        for p, e, j in zip(out, shown, near_dense):
            q = p + lift
            self.v.append(q)
            self.uv.append((rid, q.z))
            self.col.append((moss, tone, e, width))
            self.joint.append(tuple(joints[j]))
        self.f.extend(tuple(base + i for i in f) for f in faces2)
        self.normals.update((first + i, n) for i, n in enumerate(carried))
        if moss >= 0.5 and self.lod < 2:
            self.cushion(pick, [p + lift for p in out], faces2, 0.0, rid, tone, width, off, "round")

    def cushion(self, shape, verts, faces, ground, rid, tone, width, off, low=False, core=None):
        """肩部或顶角上的苔藓：一层贴着石面的薄垫。color.a=0 标记苔垫，color.b 是覆盖密度——
        密处隆起 1–3 厘米，外圈贴平在石面上，由着色器按密度碎成越来越稀的小簇。"""
        normal = [Vector() for _ in verts]
        for f in faces:
            n = (verts[f[1]] - verts[f[0]]).cross(verts[f[2]] - verts[f[0]])
            for a in f:
                normal[a] += n
        a = shape.random() * math.tau
        toward = Vector((math.cos(a), math.sin(a), 0))
        centre = max(verts, key=lambda v: v.z + v.dot(toward) * 0.55)
        radius = width * shape.uniform(0.62, 0.84) * (1.0 if width < 0.42 else 0.82) * (0.9 if low else 1.0)

        def density(p, n):
            ragged = radius * (0.82 + 0.55 * noise.noise(p * (4.0 / max(width, 0.15)) + off) + 0.18 * noise.noise(p * 13.0 + off))
            t = (p - centre).length / max(ragged, 1e-4)
            return smooth01((1.45 - t) / 0.85) * smooth01((n.normalized().z - 0.30) / 0.45)

        if low is True:                                      # 主岩石：节理槽的侧壁朝向乱，苔垫法线抹平后才不会露洞
            for _ in range(3):
                spread = [n.normalized() for n in normal]
                for f in faces:
                    for a in f:
                        for b in f:
                            if a != b:
                                spread[a] += normal[b].normalized() * 0.5
                normal = spread
        verts = list(verts)
        picked = [f for f in faces if (sum((verts[i] for i in f), Vector()) / 3 - centre).length < radius * 1.9]
        middles = {}

        def middle(i, j):
            key = (min(i, j), max(i, j))
            if key not in middles:
                middles[key] = len(verts)
                verts.append((verts[i] + verts[j]) * 0.5)
                normal.append(normal[i].normalized() + normal[j].normalized())
            return middles[key]

        for _ in range(2 if self.lod == 0 and not low else 1):          # 主岩石的底网已经够细
            fine = []
            middles.clear()
            for i, j, k in picked:
                a, b, c = middle(i, j), middle(j, k), middle(k, i)
                # 只细分苔藓会出现的地方
                if (verts[i] - centre).length < radius * 1.7:
                    fine += [(i, a, c), (a, j, b), (c, b, k), (a, b, c)]
                else:
                    fine.append((i, j, k))
            picked = fine
        used = {}
        for f in picked:
            if not any(density(verts[i], normal[i] if core is None else normal[i].normalized() + (verts[i] - core).normalized() * 1.4) > 0.04 for i in f):
                continue
            tri = []
            for i in f:
                if i not in used:
                    p = verts[i]
                    d = density(p, normal[i] if core is None else normal[i].normalized() + (p - core).normalized() * 1.4)
                    body = smooth01((d - 0.45) / 0.55)
                    thick = 0.0025 + (0.010 + 0.040 * min(width, 0.5)) * body
                    thick *= 0.80 + (0.60 * max(0.0, noise.noise(p * 19.0 + off)) + 0.30 * noise.noise(p * 47.0 + off)) * body
                    if low:                                      # 主岩石：低矮、贴石面，只有细小的簇
                        bump = 0.9 + 0.35 * noise.noise(p * 55.0 + off)
                        thick = 0.002 + 0.009 * body * bump if low == "round" else 0.0012 + 0.0042 * body * bump      # 主岩石贴紧石面，棱上不翘边
                    # 主岩石沿石心向外垫：石面对石心是单值的，苔垫不会再被台阶棱戳穿
                    q = p + (normal[i] if core is None else p - core).normalized() * thick
                    used[i] = len(self.v)
                    self.v.append(q)
                    self.uv.append((rid, q.z - ground))
                    self.col.append((1.0, tone, d, 0.0))
                    self.joint.append((9.0, 9.0))
                tri.append(used[i])
            self.f.append(tuple(tri))

    def object(self, name):
        me = bpy.data.meshes.new(name)
        me.from_pydata(self.v, [], self.f)
        uvl = me.uv_layers.new(name="UVMap")
        jl = me.uv_layers.new(name="Joint")
        cl = me.color_attributes.new(name="Col", type="FLOAT_COLOR", domain="CORNER")
        for poly in me.polygons:
            poly.use_smooth = True
            for li in poly.loop_indices:
                vi = me.loops[li].vertex_index
                uvl.data[li].uv = self.uv[vi]
                jl.data[li].uv = self.joint[vi]
                cl.data[li].color = self.col[vi]
        for poly in me.polygons:
            if poly.index in self.crisp:
                poly.use_smooth = False
        loops = []                                   # 零向量 = 用默认法线（苔垫、小石子）
        for poly in me.polygons:
            loops.extend(self.normals.get(poly.index, [(0.0, 0.0, 0.0)] * poly.loop_total))
        me.normals_split_custom_set(loops)
        ob = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(ob)
        return ob


def around(rng, spread, stretch=1.0):
    a, r = rng.random() * math.tau, math.sqrt(rng.random()) * spread
    return Vector((math.cos(a) * r * stretch, math.sin(a) * r, 0))


def outside(at, radius):
    if at.length < radius:
        at *= radius / max(at.length, 1e-3)
    return at


def skirt(b, rng, radius, tone, count, downhill=0.6):
    """石脚周围的沉积碎屑：贴着石根半埋，偏向下坡 (+x)。"""
    for i in range((count, count * 2 // 3, count // 3)[b.lod]):
        a = rng.gauss(0, 1.1) if rng.random() < downhill else rng.random() * math.tau
        r = radius * (1.1 + 0.8 * rng.random() ** 2)
        s = 0.008 + 0.032 * rng.random() ** 2
        b.stone(rng, (math.cos(a) * r, math.sin(a) * r, 0), (s * 1.25, s, s * 0.65), "small", tone, cuts=6, tilt=0.5, sink=0.45)


def chunk(seed, lod):
    """中型断裂岩石（主石 30–50 厘米）。"""
    rng = random.Random(seed)
    b = Build(lod)
    size = rng.uniform(0.17, 0.25)
    tone = (WARM, SAND, COOL)[seed % 3]
    b.stone(rng, (0, 0, 0), (size * rng.uniform(1.05, 1.35), size * rng.uniform(0.75, 1.0), size * rng.uniform(0.7, 1.05)),
            "mid", tone, cuts=11, tilt=0.35, wedge=True, sink=0.26, moss=rng.choice((0.0, 0.55, 0.85)))
    lean = rng.random() * math.tau
    b.stone(rng, (math.cos(lean) * size * 1.15, math.sin(lean) * size * 1.15, 0), (size * 0.65, size * 0.46, size * 0.5),
            "mid", tone, cuts=9, tilt=0.55, wedge=True, sink=0.3)
    for i in range(rng.randint(1, 3)):
        at, s = outside(around(rng, size * 2.4), size * 1.5), rng.uniform(0.025, 0.065)
        b.stone(rng, at, (s * 1.2, s, s * 0.7), "small", tone, cuts=8, tilt=0.5, sink=0.4)
    skirt(b, rng, size, tone, 14)
    return b


def slab(seed, lod):
    """扁平岩片（5–30 厘米）。"""
    rng = random.Random(seed)
    b = Build(lod)
    size = rng.uniform(0.085, 0.12)
    tone = (SAND, WARM, COOL)[seed % 3]
    b.stone(rng, (0, 0, 0), (size * 1.3, size * 0.92, size * 0.30), "mid", tone, cuts=9, flat=True, tilt=0.12, sink=0.34)
    for i in range(rng.randint(4, 7)):
        at, s = outside(around(rng, size * 3.6), size * 1.35), size * rng.uniform(0.22, 0.6)
        b.stone(rng, at, (s * 1.3, s * 0.85, s * 0.24), "small", tone, cuts=7, flat=True, tilt=0.2, sink=0.38)
    skirt(b, rng, size, tone, 10)
    return b


def ledge(seed, lod):
    """层状岩露头（60–100 厘米）：一整块带层理的岩体，脚下崩落的碎片。"""
    rng = random.Random(seed)
    b = Build(lod)
    size = rng.uniform(0.30, 0.38)
    tone = SAND if seed % 2 else COOL
    b.stone(rng, (0, 0, 0), (size * 1.35, size * 0.9, size * 0.78), "block", tone, cuts=9, flat=True, tilt=0.07,
            sink=0.3, strata=True, moss=0.7)
    for i in range((7, 5, 2)[lod]):
        at, s = outside(around(rng, size * 2.3, 1.3), size * 1.35), size * rng.uniform(0.08, 0.24)
        b.stone(rng, at, (s * 1.3, s, s * 0.32), "small" if s < 0.06 else "mid", tone, cuts=7, flat=True, tilt=0.28, sink=0.4)
    skirt(b, rng, size * 1.35, tone, 26)
    return b


def grit(seed, lod):
    """一摊碎石与砂砾：几块 6–15 厘米的碎石、一些 2–6 厘米的小石、许多 0.5–3 厘米的砂粒，成团、有空白。"""
    rng = random.Random(seed)
    b = Build(lod)
    lean = (WARM, SAND, COOL)[seed % 3]
    heaps = [Vector((rng.gauss(0, 0.2), rng.gauss(0, 0.12), 0)) for _ in range(3)]
    for count, small, large, spread in ((5, 0.03, 0.07, 0.07), ((26, 14, 6)[lod], 0.01, 0.03, 0.1), ((90, 24, 0)[lod], 0.0028, 0.012, 0.17)):
        for i in range(count):
            at = heaps[rng.randrange(3)] + Vector((rng.gauss(0, spread), rng.gauss(0, spread * 0.7), 0))
            s = small + (large - small) * rng.random() ** 2
            b.stone(rng, at, (s * 1.25, s, s * 0.62), "small", lean if rng.random() < 0.72 else WARM, cuts=6, tilt=0.5, sink=0.42)
    return b


def cluster(seed, lod):
    """大型风化块石（约 1 米）与靠着它的中石，碎屑朝下坡 (+x) 拖开。"""
    rng = random.Random(seed)
    b = Build(lod)
    size = rng.uniform(0.36, 0.5)
    tone = (WARM, COOL, SAND)[seed % 3]
    swell = 1.14 if seed == 18 else 1.0                  # 主岩石埋得深，整体略放大
    b.stone(rng, (0, 0, 0), (size * 1.15 * swell, size * 0.95 * swell, size * 0.86 * swell), "block", tone, cuts=12, tilt=0.25, sink=0.3,
            wedge=True, moss=0.9, hero=seed == 18)
    for i in range(rng.randint(3, 4)):
        a = rng.uniform(-1.9, 1.9)
        at = Vector((math.cos(a), math.sin(a), 0)) * size * rng.uniform(1.15, 1.6)
        s = size * rng.uniform(0.24, 0.46)
        flat = rng.random() < 0.35
        if seed == 18:                                   # 主岩石旁的伴石缩小，不抢轮廓，也不露薄边
            s, flat = s * 0.55, False
        b.stone(rng, at, (s * 1.2, s * 0.9, s * (0.34 if flat else 0.72)), "mid", tone, cuts=9, flat=flat, tilt=0.4,
                sink=0.32, moss=0.5 if i == 0 else 0.0)
    for i in range((26, 16, 6)[lod]):
        reach = rng.random() ** 1.6
        at = Vector((size * (1.0 + reach * 2.8) + rng.uniform(-0.1, 0.1), rng.gauss(0, 0.1 + reach * 0.26), 0))
        if rng.random() < 0.25:
            at.x = -at.x * 0.6
        s = 0.012 + 0.055 * rng.random() ** 2 * (1.0 - reach * 0.6)
        b.stone(rng, at, (s * 1.2, s, s * 0.6), "small", tone, cuts=6, tilt=0.5, sink=0.45)
    skirt(b, rng, size * 1.15, tone, 30)
    if seed == 18:                                       # 主岩石周围的小碎屑压暗，不像散落的纸片
        b.col = [(m, tn, min(e, 0.40) if 0.0 < w < 0.08 else e, w) for m, tn, e, w in b.col]
    return b


KINDS = (("chunk", chunk, (12, 22, 47)), ("slab", slab, (6, 19, 32)), ("ledge", ledge, (7, 30)),
         ("grit", grit, (3, 13, 38)), ("cluster", cluster, (18, 40, 53)))


def boulder(seed, lod):
    """游戏里成片摆放的圆润岩块。主石大小、扁度和旁边小石的位置沿用旧版（同样的种子和取数顺序），散布规则不用改。"""
    rng = random.Random(seed)
    b = Build(lod)
    size = rng.uniform(0.32, 0.46)
    squash = rng.uniform(0.62, 0.88)
    rng.random()
    stretch = (rng.uniform(0.8, 1.35), rng.uniform(0.7, 1.1))
    rng.random()
    tone = {91: COOL, 92: WARM, 93: 0.3}[seed]
    b.worn(random.Random(seed * 7 + 1), (0, 0, 0), size, stretch, squash, tone, True, 0.9)
    for i in range(rng.randint(2, 4)):
        a, r = rng.random() * math.tau, math.sqrt(rng.random()) * size * 1.9
        s = size * rng.uniform(0.16, 0.36)
        b.worn(random.Random(seed * 31 + i), (math.cos(a) * r, math.sin(a) * r, 0), s,
               (rng.uniform(0.9, 1.3), rng.uniform(0.75, 1.1)), 0.7, tone, False, 0.4 if i % 2 == 0 else 0.0)
    return b


# 进游戏的棱角岩、片岩、苔藓岩：评审套件里的同一块石头，只留石身和贴脚碎石，整体缩放到和圆润岩块
# 差不多的占地。名字沿用 VEG_boulder_*，首字母分类（数字=圆润、a=棱角、s=片岩/层岩、m=苔藓）
GAME_ROCKS = (("a", ((chunk, 12), (chunk, 22), (chunk, 47)), 0.42),
              ("s", ((slab, 6), (slab, 19), (slab, 32), (ledge, 7), (ledge, 30)), 0.50),
              ("m", ((cluster, 18), (cluster, 40), (cluster, 53)), 0.50))


def game_rock(make, seed, lod, target):
    """游戏版只留主石和它身上的苔垫：评审场景里脚下的碎屑、伴石是按平地摆的，进游戏上了坡、放大后会悬空。"""
    first, nested, depth = {}, set(), [0]
    real = Build.stone

    def spy(self, *args, **kwargs):
        start = len(self.v)
        depth[0] += 1
        real(self, *args, **kwargs)
        depth[0] -= 1
        if depth[0] == 0:                                            # 主岩石内部还会再放脚下碎石，只认最外层
            first.setdefault("main", range(start, len(self.v)))      # 第一块就是主石（连同苔垫）
        else:
            nested.update(range(start, len(self.v)))

    Build.stone = spy
    b = make(seed, lod)
    Build.stone = real
    own = set(first["main"]) - nested
    xs, ys = [b.v[k].x for k in own], [b.v[k].y for k in own]
    centre = Vector(((min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2, 0))
    half = max(max(xs) - min(xs), max(ys) - min(ys)) / 2
    scale = min(2.4, target / half)
    keep = [i for i, f in enumerate(b.f) if all(k in own for k in f)]
    used = {}
    faces = [tuple(used.setdefault(k, len(used)) for k in b.f[i]) for i in keep]
    order = sorted(used, key=used.get)
    b.normals = {j: b.normals[i] for j, i in enumerate(keep) if i in b.normals}
    b.crisp = {j for j, i in enumerate(keep) if i in b.crisp}
    b.f = faces
    b.v = [(b.v[k] - centre) * scale for k in order]
    b.uv = [(b.uv[k][0], b.uv[k][1] * scale) for k in order]
    b.col = [(m, tone, e, w * scale if m < 1.0 or w > 0 else w) for m, tone, e, w in (b.col[k] for k in order)]
    b.joint = [tuple(d * scale if abs(d) < 8.0 else d for d in b.joint[k]) for k in order]
    return b


def export(path, objects):
    path.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    for ob in objects:
        ob.select_set(True)
    bpy.ops.export_scene.fbx(
        filepath=str(path), use_selection=True, axis_forward="-Z", axis_up="Y", apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL", bake_space_transform=True, object_types={"MESH"},
        mesh_smooth_type="FACE", colors_type="LINEAR", add_leaf_bones=False, bake_anim=False)


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    objects = []
    for name, make, seeds in KINDS:
        for variant, seed in enumerate(seeds):
            for lod in range(3):
                ob = make(seed, lod).object(f"SCT_{name}_{variant}_L{lod}")
                objects.append(ob)
                print(f"SCT_TRIS {ob.name} {sum(len(p.vertices) - 2 for p in ob.data.polygons)}")
    export(OUT, objects)
    rounded = []
    for variant, seed in enumerate((91, 92, 93)):
        for lod in range(3):
            ob = boulder(seed, lod).object(f"VEG_boulder_{variant}_L{lod}")
            rounded.append(ob)
            print(f"SCT_TRIS {ob.name} {sum(len(p.vertices) - 2 for p in ob.data.polygons)}")
    export(ROUND, rounded)
    for ob in rounded:
        bpy.data.objects.remove(ob)
    game = []
    for tag, picks, target in GAME_ROCKS:
        for variant, (make, seed) in enumerate(picks):
            for lod in range(3):
                ob = game_rock(make, seed, lod, target).object(f"VEG_boulder_{tag}{variant}_L{lod}")
                game.append(ob)
                print(f"SCT_TRIS {ob.name} {sum(len(p.vertices) - 2 for p in ob.data.polygons)} "
                      f"size {ob.dimensions.x:.2f} {ob.dimensions.y:.2f} {ob.dimensions.z:.2f}")
    export(GAME, game)
    print("WUFENG_ROCKS_OK", OUT, ROUND)


main()
