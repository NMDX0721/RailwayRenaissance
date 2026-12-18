"""Meshy 阔叶 R3 LOD：保留 R2 新 LOD（*_G_LOD0/1/2.fbx，减面成果不动），只做“按覆盖率校准的叶块补偿”，输出 *_R3_LOD0/1/2.fbx（G 文件原样保留）。

R2 的问题：LOD1/LOD2 的屏幕覆盖只有 LOD0 的 0.86 / 0.73。R3 的做法不是统一放大所有叶片：
  - 只放大“小叶块”（连通块 < 400 面）；每个叶块按自己的中心放大，大壳（叶团外壳）和木质不动；
  - 放大系数用 numpy 正交光栅（5 个视角）二分，直到 总覆盖 / LOD0 覆盖 = 1.0；同时限制最大 2.2 倍；
  - 输出每级的系数、被放大的叶块数、覆盖率（含每个视角）。
用法：blender --background --python-exit-code 1 --python tools/world_assets/build_wufeng_broadleaf_lod_r3.py
"""
import math
import os
import shutil
from pathlib import Path

import bmesh
import bpy
import numpy as np
from mathutils import Vector

ROOT = Path(__file__).resolve().parents[2]
DIR = ROOT / "Assets" / "Models" / "World" / "MeshyFoliage"
VIEWS = ((0, 8), (90, 8), (45, 30), (135, 20), (0, 90))
PX = 0.07
TARGET = float(os.environ.get("BL_COVER", "1.0"))


def basis(az, el):
    a, e = math.radians(az), math.radians(el)
    f = np.array([math.cos(e) * math.cos(a), math.cos(e) * math.sin(a), math.sin(e)])
    r = np.array([-math.sin(a), math.cos(a), 0.0])
    return r, np.cross(f, r)


def tris_world(ob):
    me = ob.data
    me.calc_loop_triangles()
    mw = ob.matrix_world
    V = np.array([mw @ v.co for v in me.vertices], dtype=np.float64)
    T = np.array([lt.vertices[:] for lt in me.loop_triangles], dtype=np.int64)
    return V, T


def make_frame(V):
    fr = []
    for az, el in VIEWS:
        r, u = basis(az, el)
        x, y = V @ r, V @ u
        fr.append((float(x.min()) - 0.8, float(y.min()) - 0.8, int((x.max() - x.min() + 1.6) / PX) + 2, int((y.max() - y.min() + 1.6) / PX) + 2))
    return fr


def raster(V, T, frame):
    out = []
    for (az, el), (ox, oy, W, H) in zip(VIEWS, frame):
        r, u = basis(az, el)
        X = ((V @ r - ox) / PX).tolist()
        Y = ((V @ u - oy) / PX).tolist()
        img = np.zeros((H, W), bool)
        for a, b, c in T.tolist():
            ax, ay, bx, by, cx, cy = X[a], Y[a], X[b], Y[b], X[c], Y[c]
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
            img[y0:y1 + 1, x0:x1 + 1] |= (l1 >= -0.02) & (l2 >= -0.02) & (1 - l1 - l2 >= -0.02)
        out.append(img)
    return out


def area(imgs):
    return [float(i.sum()) * PX * PX for i in imgs]


def load(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=str(path))
    return [o for o in bpy.data.objects if o not in before and o.type == "MESH"][0]


def islands(bm):
    seen, out = set(), []
    for f in bm.faces:
        if f.index in seen:
            continue
        st, fs = [f], []
        seen.add(f.index)
        while st:
            x = st.pop()
            fs.append(x)
            for e in x.edges:
                for g in e.link_faces:
                    if g.index not in seen:
                        seen.add(g.index)
                        st.append(g)
        out.append(fs)
    return out


def classify(ob):
    """返回 [(是否木质, 小块?, 顶点索引列表, 中心(局部))]"""
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bm.faces.ensure_lookup_table()
    bm.verts.ensure_lookup_table()
    uv = bm.loops.layers.uv.active
    res = []
    for fs in islands(bm):
        wood = sum(1 for f in fs if (sum(l[uv].uv.x for l in f.loops) / len(f.loops) < 0.5 and sum(l[uv].uv.y for l in f.loops) / len(f.loops) < 0.5)) > len(fs) * 0.5
        vs = sorted({v.index for f in fs for v in f.verts})
        c = sum((bm.verts[i].co for i in vs), Vector()) / len(vs)
        res.append((wood, len(fs) < 400, vs, c))
    bm.free()
    return res


def scaled_copy(ob, cls, s):
    me = ob.data.copy()
    for wood, small, vs, c in cls:
        if wood or not small:
            continue
        for i in vs:
            me.vertices[i].co = c + (me.vertices[i].co - c) * s
    o2 = ob.copy()
    o2.data = me
    bpy.context.scene.collection.objects.link(o2)
    return o2


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    obs = [load(DIR / f"WF_Meshy_Broadleaf_Tree_G_LOD{i}.fbx") for i in range(3)]
    V0, T0 = tris_world(obs[0])
    frame = make_frame(V0)
    base = area(raster(V0, T0, frame))
    bsum = sum(base)
    print("R3M_BASE", [round(a, 1) for a in base], "tris", len(T0))
    shutil.copyfile(DIR / "WF_Meshy_Broadleaf_Tree_G_LOD0.fbx", DIR / "WF_Meshy_Broadleaf_Tree_R3_LOD0.fbx")
    for lod in (1, 2):
        ob = obs[lod]
        cls = classify(ob)
        nsmall = sum(1 for w, sm, _, _ in cls if not w and sm)
        lo, hi = 1.0, 2.2
        V, T = tris_world(ob)
        r0 = sum(area(raster(V, T, frame))) / bsum
        print(f"R3M_LOD{lod} before ratio={r0:.3f} small_islands={nsmall} total_islands={len(cls)}")
        best = 1.0
        if r0 < TARGET:
            for _ in range(7):
                mid = (lo + hi) / 2
                o2 = scaled_copy(ob, cls, mid)
                V2, T2 = tris_world(o2)
                ratio = sum(area(raster(V2, T2, frame))) / bsum
                bpy.data.objects.remove(o2)
                if ratio < TARGET:
                    lo = mid
                else:
                    hi = mid
            best = (lo + hi) / 2
        o2 = scaled_copy(ob, cls, best)
        V2, T2 = tris_world(o2)
        ar = area(raster(V2, T2, frame))
        print(f"R3M_LOD{lod} scale={best:.3f} ratio={sum(ar) / bsum:.3f} per_view={[round(a / b, 3) for a, b in zip(ar, base)]} tris={len(T2)}")
        o2.name = f"WF_Meshy_Broadleaf_Tree_R3_LOD{lod}"
        o2.data.name = o2.name
        for p in o2.data.polygons:
            p.use_smooth = True
        bpy.ops.object.select_all(action="DESELECT")
        o2.select_set(True)
        bpy.context.view_layer.objects.active = o2
        path = DIR / f"{o2.name}.fbx"
        bpy.ops.export_scene.fbx(filepath=str(path), use_selection=True, axis_forward="-Z", axis_up="Y", apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
                                 bake_space_transform=False, object_types={"MESH"}, mesh_smooth_type="FACE", add_leaf_bones=False, bake_anim=False, path_mode="AUTO")
    print("WUFENG_BROADLEAF_R3_OK")


main()
