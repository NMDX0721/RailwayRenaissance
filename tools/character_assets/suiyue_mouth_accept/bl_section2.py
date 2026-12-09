"""dump x-slices (and front wire edges) of the evaluated body per pose, segments tagged by part (from UV block)"""
import sys, bpy, json, numpy as np
src, out = sys.argv[sys.argv.index("--")+1:][:2]
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=src, use_anim=False)
b = bpy.data.objects["Suiyue_Body"]; Mw = b.matrix_world
def part(u, v):
    px, py = u*4096, (1-v)*4096
    if 2176 <= px <= 2368 and 1760 <= py <= 1840: return "lip"
    if 1264 <= px < 1284 and 160 <= py <= 224: return "cavity"
    if 1284 <= px < 1304 and 160 <= py <= 224: return "teeth"
    if 1316 <= px < 1328 and 160 <= py <= 224: return "tongue"
    return "skin"
res = {}
XS = (.014, .020, .008)
POSES = [("rest", 0), ("A", .8), ("I", .8), ("U", .8), ("E", .8), ("O", .8)] if len(sys.argv) < sys.argv.index("--") + 4 else [(q, .66) for q in sys.argv[sys.argv.index("--") + 3].split(",")]
for pose, w in POSES:
    for k in b.data.shape_keys.key_blocks[1:]: k.value = 0
    if w: b.data.shape_keys.key_blocks["Mouth_" + pose].value = w
    dg = bpy.context.evaluated_depsgraph_get(); e = b.evaluated_get(dg); m = e.to_mesh()
    P = np.array([tuple(Mw @ v.co) for v in m.vertices]); uv = m.uv_layers.active.data
    segs = {}; wire = []
    for poly in m.polygons:
        vi = list(poly.vertices); pts = P[vi]
        if pts[:, 1].min() > -.03 or pts[:, 2].min() > 1.51 or pts[:, 2].max() < 1.465 or np.abs(pts[:, 0]).min() > .045: continue
        lu = uv[poly.loop_start].uv; pt = part(lu.x, lu.y)
        if pt != "skin": wire.append([pt, pts[:, [0, 2]].tolist(), pts[:, [1, 2]].tolist()])
        for xs in XS:
            q = []
            for a_ in range(len(vi)):
                p0, p1 = pts[a_], pts[(a_+1) % len(vi)]
                if (p0[0]-xs)*(p1[0]-xs) < 0:
                    t = (xs-p0[0])/(p1[0]-p0[0]); q.append((p0+(p1-p0)*t)[[1, 2]].tolist())
            if len(q) == 2: segs.setdefault(str(xs), []).append([pt, q])
    res[pose] = {"segs": segs, "wire": wire if pose in ("rest", "A") else []}
    e.to_mesh_clear()
json.dump(res, open(out, "w"))
