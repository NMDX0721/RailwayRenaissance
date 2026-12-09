import sys, bpy, numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
src = sys.argv[sys.argv.index("--")+1]; keys = sys.argv[sys.argv.index("--")+2].split(",")
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=src, use_anim=False)
b = bpy.data.objects["Suiyue_Body"]; Mw = b.matrix_world
def part(u, v):
    px, py = u*4096, (1-v)*4096
    if 1284 <= px < 1304 and 160 <= py <= 224: return "T"
    return "S"
for key in keys:
    for k in b.data.shape_keys.key_blocks[1:]: k.value = 0
    if key != "rest": b.data.shape_keys.key_blocks[key].value = .66
    dg = bpy.context.evaluated_depsgraph_get(); e = b.evaluated_get(dg); m = e.to_mesh()
    P = [Mw @ v.co for v in m.vertices]; uv = m.uv_layers.active.data
    polys = [tuple(p.vertices) for p in m.polygons]; tags = [part(*uv[p.loop_start].uv) for p in m.polygons]
    bvh = BVHTree.FromPolygons(P, polys)
    # rays from a 45-degree camera direction across the mouth line: report what is hit first
    out = []
    for yaw in (0, 45, -45):
        r = np.radians(yaw); d = Vector((-np.sin(r), np.cos(r), 0))
        for x in np.arange(-.018, .0181, .002):
            for z in np.arange(1.4870, 1.4906, .0003):
                o = Vector((x, -.085, z)) - d * .3
                h = bvh.ray_cast(o, d)
                if h[0] is not None and tags[h[2]] == "T": out.append((yaw, round(x, 3), round(z, 4))); print("HIT", key, yaw, round(x,3), round(z,4), "at", tuple(round(c,4) for c in h[0]), "face", h[2], "verts", polys[h[2]][:3])
                if h[0] is None: out.append((yaw, round(x, 3), round(z, 4), "BG"))
    T = [o for o in out if len(o) == 3]; print("KEY", key, "teeth hits", len(T), [(o[0], float(o[1]), float(o[2])) for o in T][:20])
    e.to_mesh_clear()
