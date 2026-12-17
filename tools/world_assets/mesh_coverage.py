"""对比两份 FBX 里同名对象的正交投影覆盖面积（与 build_wufeng_camphor_r3.py 同一光栅），用来量化 R2→R3 的树冠覆盖增量。
用法：blender --background --python tools/world_assets/mesh_coverage.py -- <fbx> <name1> [<name2> ...]
"""
import math, sys
import bpy
import numpy as np

VIEWS = ((0, 8), (90, 8), (45, 30), (135, 20), (0, 90))
PX = 0.07


def basis(az, el):
    a, e = math.radians(az), math.radians(el)
    f = np.array([math.cos(e) * math.cos(a), math.cos(e) * math.sin(a), math.sin(e)])
    r = np.array([-math.sin(a), math.cos(a), 0.0])
    return r, np.cross(f, r)


def tris_of(ob):
    me = ob.data
    me.calc_loop_triangles()
    V = np.array([ob.matrix_world @ v.co for v in me.vertices], dtype=np.float64)
    T = np.array([lt.vertices[:] for lt in me.loop_triangles], dtype=np.int64)
    return V, T


def cover(V, T):
    res = []
    for az, el in VIEWS:
        r, u = basis(az, el)
        X = V @ r; Y = V @ u
        ox, oy = X.min() - 0.8, Y.min() - 0.8
        W, H = int((X.max() - X.min() + 1.6) / PX) + 2, int((Y.max() - Y.min() + 1.6) / PX) + 2
        xs = ((X - ox) / PX).tolist(); ys = ((Y - oy) / PX).tolist()
        img = np.zeros((H, W), bool)
        for a, b, c in T.tolist():
            ax, ay, bx, by, cx, cy = xs[a], ys[a], xs[b], ys[b], xs[c], ys[c]
            x0 = max(0, int(min(ax, bx, cx))); x1 = min(W - 1, int(max(ax, bx, cx)))
            y0 = max(0, int(min(ay, by, cy))); y1 = min(H - 1, int(max(ay, by, cy)))
            if x1 < x0 or y1 < y0: continue
            if x1 - x0 <= 1 and y1 - y0 <= 1:
                img[y0:y1 + 1, x0:x1 + 1] = True; continue
            den = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy)
            if abs(den) < 1e-9: continue
            gx, gy = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
            l1 = ((by - cy) * (gx - cx) + (cx - bx) * (gy - cy)) / den
            l2 = ((cy - ay) * (gx - cx) + (ax - cx) * (gy - cy)) / den
            img[y0:y1 + 1, x0:x1 + 1] |= (l1 >= -0.02) & (l2 >= -0.02) & (1 - l1 - l2 >= -0.02)
        yy, xx = np.nonzero(img)
        ell = math.pi * ((xx.max() - xx.min()) / 2.0) * ((yy.max() - yy.min()) / 2.0) * PX * PX
        res.append((float(img.sum()) * PX * PX, float(img.sum()) * PX * PX / max(ell, 1e-6)))
    return res


argv = sys.argv[sys.argv.index("--") + 1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=argv[0])
for n in argv[1:]:
    ob = next((o for o in bpy.data.objects if o.name.startswith(n)), None)
    if ob is None:
        print("COV_MISSING", n); continue
    V, T = tris_of(ob)
    r = cover(V, T)
    print("COV", ob.name, "tris", len(T), "area_sum=%.1f" % sum(a for a, _ in r), "views=", [round(a, 1) for a, _ in r], "top_closure=%.3f" % r[4][1], "dims", [round(x, 2) for x in ob.dimensions])
