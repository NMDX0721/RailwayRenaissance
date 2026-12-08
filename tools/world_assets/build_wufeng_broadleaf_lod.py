"""Meshy 阔叶树（Broadleaf）重新生成游戏 LOD：原始模型与贴图不改，只读 WF_Meshy_Broadleaf_Tree_LOD0.fbx，输出新的 *_G_LOD0/1/2.fbx（同目录，旧文件保留可回滚）。

做法（不是整体按比例减面）：
  1. 按 UV 把面分成“木质”（贴图左下象限）和“叶”；木质单独做塌陷减面（管状结构，减面代价小）。
  2. 叶片按连通块拆开：小块（单片/小叶簇）和大壳（Meshy 烘出来的叶团外壳）。
  3. LOD1/LOD2：小叶块按“冠外缘优先 + 随机”挑留一部分，留下的以自身中心放大补偿面积；这样冠幅与外缘叶团仍在，内部先稀。
  4. 叶合并后做带顶点组权重的塌陷减面：权重 = 离冠中心的归一化距离，轮廓（外缘）顶点权重高，最后才被合并；内部先合并。
  5. 木 + 叶合并，输出；目标 LOD0 40k–80k、LOD1 8k–15k、LOD2 1k–4k。
用法：blender --background --python-exit-code 1 --python tools/world_assets/build_wufeng_broadleaf_lod.py
"""
import math
import os
import random
from pathlib import Path

import bmesh
import bpy
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[2]
SRC = ROOT / "Assets" / "Models" / "World" / "MeshyFoliage" / "WF_Meshy_Broadleaf_Tree_LOD0.fbx"
OUTDIR = Path(os.environ["BL_OUT"]) if os.environ.get("BL_OUT") else SRC.parent
# (叶小块保留比例, 小块放大指数, 木质目标面数, 叶目标面数)
LODS = [(1.0, 0.0, 9000, 52000), (0.32, 0.36, 2200, 9500), (0.14, 0.34, 600, 2900)]


def islands(bm, face_ok):
    seen, out = set(), []
    for f in bm.faces:
        if not face_ok(f) or f.index in seen:
            continue
        st, fs = [f], []
        seen.add(f.index)
        while st:
            x = st.pop()
            fs.append(x)
            for e in x.edges:
                for g in e.link_faces:
                    if g.index not in seen and face_ok(g):
                        seen.add(g.index)
                        st.append(g)
        out.append(fs)
    return out


def tri_count(me):
    return sum(len(p.vertices) - 2 for p in me.polygons)


def collapse_try(ob, target):
    """塌陷减面（保形最好）：先备份带 UV 的网格，去 UV、按位置合点后减面，再把 UV 从源网格最近面转印回来。叶团壳/细枝会让它在一半处卡死（实测 Meshy 叶团最低到 ~135k），到不了目标时返回 False，由顶点聚类补。"""
    cur = tri_count(ob.data)
    if cur <= target:
        return True
    srcob = ob.copy()
    srcob.data = ob.data.copy()
    bpy.context.scene.collection.objects.link(srcob)
    me = ob.data
    while me.uv_layers:
        me.uv_layers.remove(me.uv_layers[0])
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
    bm.to_mesh(me)
    bm.free()
    m = ob.modifiers.new("dec", "DECIMATE")
    m.decimate_type = "COLLAPSE"
    m.ratio = max(0.001, target / max(1, tri_count(me)))
    m.use_collapse_triangulate = True
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    bpy.ops.object.modifier_apply(modifier=m.name)
    ok = tri_count(ob.data) <= target * 1.12
    if ok:
        me.uv_layers.new(name="UVMap")
        t = ob.modifiers.new("uvt", "DATA_TRANSFER")
        t.object = srcob
        t.use_loop_data = True
        t.data_types_loops = {"UV"}
        t.loop_mapping = "POLYINTERP_NEAREST"
        bpy.ops.object.modifier_apply(modifier=t.name)
        bpy.data.objects.remove(srcob)
        return True
    # 失败：恢复源网格
    ob.data = srcob.data
    bpy.data.objects.remove(srcob)
    return False


def cluster(ob, target, outer_fn, interior_scale=2.4):
    """顶点聚类减面：位置相近的点合并（按位置距离，面角点各自保留 UV）。内部（outer 小）合并半径大，外缘（轮廓）合并半径小；二分搜索合并半径达到目标面数。"""
    me = ob.data
    base = bmesh.new()
    base.from_mesh(me)
    lo, hi, best = 1e-4, 1.5, None
    for _ in range(14):
        d = math.sqrt(lo * hi)
        bm = base.copy()
        inner = [v for v in bm.verts if outer_fn(v.co) < 0.55]
        if inner:
            bmesh.ops.remove_doubles(bm, verts=inner, dist=d * interior_scale)
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=d)
        bmesh.ops.triangulate(bm, faces=bm.faces)
        n = len(bm.faces)
        if n > target:
            lo = d
        else:
            hi = d
            if best is not None:
                best.free()
            best = bm
            continue
        bm.free()
    if best is None:
        best = base.copy()
    best.to_mesh(me)
    best.free()
    base.free()


def collapse_keepuv(ob, target):
    """木质专用：不去 UV、不预合点，直接塌陷减面（Blender 会插值 UV）；再检查面的 UV 仍在木质象限（用最近面转印会把树干贴到叶子的绿色区域）。"""
    me = ob.data
    keep = ob.data.copy()
    m = ob.modifiers.new("decw", "DECIMATE")
    m.decimate_type = "COLLAPSE"
    m.ratio = max(0.001, target / max(1, tri_count(me)))
    m.use_collapse_triangulate = True
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    bpy.ops.object.modifier_apply(modifier=m.name)
    uvl = me.uv_layers.active
    bad = 0
    for p in me.polygons:
        u = sum(uvl.data[i].uv.x for i in p.loop_indices) / p.loop_total
        v = sum(uvl.data[i].uv.y for i in p.loop_indices) / p.loop_total
        if not (u < 0.5 and v < 0.5):
            bad += 1
    print(f"WOOD_DECIMATE tris={tri_count(me)} bad_uv={bad}")
    if tri_count(me) > target * 1.12 or bad > 0.02 * max(1, len(me.polygons)):
        ob.data = keep
        return False
    return True


def reduce(ob, target, outer_fn):
    if tri_count(ob.data) <= target:
        return
    if outer_fn(Vector((0, 0, 0))) == 0.3 and collapse_keepuv(ob, target):
        return
    if not collapse_try(ob, target):
        cluster(ob, target, outer_fn)


def main():
    OUTDIR.mkdir(parents=True, exist_ok=True)
    for lod, (keep_small, expo, wood_t, leaf_t) in enumerate(LODS):
        if os.environ.get("BL_LOD") and int(os.environ["BL_LOD"]) != lod:
            continue
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=str(SRC))
        src = [o for o in bpy.data.objects if o.type == "MESH"][0]
        rng = random.Random(77 + lod)
        bm = bmesh.new()
        bm.from_mesh(src.data)
        bm.faces.ensure_lookup_table()
        uv = bm.loops.layers.uv.active

        def is_wood(f):
            u = sum(l[uv].uv.x for l in f.loops) / len(f.loops)
            v = sum(l[uv].uv.y for l in f.loops) / len(f.loops)
            return u < 0.5 and v < 0.5

        wood_flags = {f.index: is_wood(f) for f in bm.faces}
        leaf_isl = islands(bm, lambda f: not wood_flags[f.index])
        allv = [v.co for v in bm.verts]
        mn = Vector((min(v.x for v in allv), min(v.y for v in allv), min(v.z for v in allv)))
        mx = Vector((max(v.x for v in allv), max(v.y for v in allv), max(v.z for v in allv)))
        cen = (mn + mx) * 0.5
        rad = (mx - mn) * 0.5

        def outer(p):
            q = Vector(((p.x - cen.x) / rad.x, (p.y - cen.y) / rad.y, (p.z - cen.z) / rad.z))
            return min(1.0, q.length)

        small, shell = [], []
        for fs in islands_sorted(leaf_isl):
            (shell if len(fs) >= 400 else small).append(fs)
        # 小块：外缘优先 + 随机
        scored = []
        for fs in small:
            c = sum((v.co for f in fs for v in f.verts), Vector()) / sum(len(f.verts) for f in fs)
            scored.append((outer(c) * 0.7 + rng.random() * 0.5, fs, c))
        scored.sort(key=lambda t: -t[0])
        nkeep = int(round(len(scored) * keep_small))
        kept_small, drop = scored[:nkeep], scored[nkeep:]
        scale = (1.0 / max(keep_small, 1e-3)) ** expo if keep_small < 1.0 else 1.0
        drop_faces = [f for _, fs, _ in drop for f in fs]
        for _, fs, c in kept_small:
            if scale != 1.0:
                vs = {v for f in fs for v in f.verts}
                for v in vs:
                    v.co = c + (v.co - c) * scale
        bmesh.ops.delete(bm, geom=drop_faces, context="FACES")
        bm.faces.ensure_lookup_table()
        # 分木、叶两个网格
        me_w = bpy.data.meshes.new("wood")
        me_l = bpy.data.meshes.new("leaf")
        bm_w, bm_l = bm.copy(), bm
        bm_w.faces.ensure_lookup_table()
        # 注意：drop 之后面序变了，用 UV 重新判
        uv_w = bm_w.loops.layers.uv.active
        del_l = [f for f in bm_w.faces if not (sum(l[uv_w].uv.x for l in f.loops) / len(f.loops) < 0.5 and sum(l[uv_w].uv.y for l in f.loops) / len(f.loops) < 0.5)]
        bmesh.ops.delete(bm_w, geom=del_l, context="FACES")
        uv_l = bm_l.loops.layers.uv.active
        del_w = [f for f in bm_l.faces if (sum(l[uv_l].uv.x for l in f.loops) / len(f.loops) < 0.5 and sum(l[uv_l].uv.y for l in f.loops) / len(f.loops) < 0.5)]
        bmesh.ops.delete(bm_l, geom=del_w, context="FACES")
        bm_w.to_mesh(me_w)
        bm_l.to_mesh(me_l)
        bm_w.free()
        bm_l.free()
        ow = bpy.data.objects.new("wood", me_w)
        ol = bpy.data.objects.new("leaf", me_l)
        for o in (ow, ol):
            bpy.context.scene.collection.objects.link(o)
            o.rotation_euler = src.rotation_euler
            for m in src.data.materials:
                o.data.materials.append(m)
        reduce(ol, leaf_t, outer)
        reduce(ow, wood_t, lambda co: 0.3)
        bpy.ops.object.select_all(action="DESELECT")
        for o in (ow, ol):
            o.select_set(True)
        bpy.context.view_layer.objects.active = ow
        bpy.ops.object.join()
        out = bpy.context.view_layer.objects.active
        out.name = f"WF_Meshy_Broadleaf_Tree_G_LOD{lod}"
        out.data.name = out.name
        for p in out.data.polygons:
            p.use_smooth = True
        src.select_set(False)
        bpy.data.objects.remove(src)
        bpy.ops.object.select_all(action="DESELECT")
        out.select_set(True)
        path = OUTDIR / f"{out.name}.fbx"
        bpy.ops.export_scene.fbx(filepath=str(path), use_selection=True, axis_forward="-Z", axis_up="Y", apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
                                 bake_space_transform=False, object_types={"MESH"}, mesh_smooth_type="FACE", add_leaf_bones=False, bake_anim=False, path_mode="AUTO")
        d = out.dimensions
        print(f"BROADLEAF_LOD {out.name} tris={tri_count(out.data)} verts={len(out.data.vertices)} dims={d.x:.2f}x{d.y:.2f}x{d.z:.2f} small_kept={len(kept_small)}/{len(scored)} shells={len(shell)} scale={scale:.2f}")


def islands_sorted(isl):
    return sorted(isl, key=len, reverse=True)


main()
print("WUFENG_BROADLEAF_OK")
