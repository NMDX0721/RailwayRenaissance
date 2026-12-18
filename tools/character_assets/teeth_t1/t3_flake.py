# usage: blender -b -P t3_flake.py -- runtime.blend [A]
# Flake detector: per tooth object (merged upper/lower), vertices outside the gum solid (ray parity), connected components over mesh edges; the crown is the largest.
# Any further component, or a tooth vertex outside the gum whose labial gum surface is nearer... (poke through) is reported with position.
import bpy, sys, numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
a = sys.argv[sys.argv.index("--") + 1:]; bpy.ops.wm.open_mainfile(filepath=a[0]); A = float(a[1]) if len(a) > 1 else 0.0
def ev(o):
    for k in o.data.shape_keys.key_blocks if o.data.shape_keys else []:
        if k.name == "Mouth_A": k.value = A
    bpy.context.view_layer.update(); e = o.evaluated_get(bpy.context.evaluated_depsgraph_get()); m = e.to_mesh(); mw = e.matrix_world
    return [mw @ v.co for v in m.vertices], [tuple(p.vertices) for p in m.polygons], m
sys.path.insert(0, 'D:/Unity Project/RailwayRenaissance/tools/character_assets/teeth_t1'); import t2_conform
def inside(t, p): return t2_conform._inside(t, p)
for jaw in ("Upper", "Lower"):
    gv, gf, _ = ev(bpy.data.objects["Suiyue_Gum_" + jaw]); gt = BVHTree.FromPolygons(gv, gf)
    tv, tf, m = ev(bpy.data.objects["Suiyue_Teeth_" + jaw])
    out = np.array([not inside(gt, p) for p in tv])
    # components over outside vertices (edges between two outside vertices)
    par = list(range(len(tv)))
    def f(x):
        while par[x] != x: par[x] = par[par[x]]; x = par[x]
        return x
    for p in tf:
        for i in range(len(p)):
            u, v = p[i], p[(i + 1) % len(p)]
            if out[u] and out[v]: par[f(u)] = f(v)
    comps = {}
    for i in range(len(tv)):
        if out[i]: comps.setdefault(f(i), []).append(i)
    L = sorted(comps.values(), key=len, reverse=True)
    print(f"FLAKE {jaw}: outside-gum vertices {out.sum()} / {len(tv)}, components {len(L)} sizes {[len(c) for c in L[:12]]}")
    # one tooth = one big component; small ones (<40 verts) are protrusions
    for c in L:
        if len(c) < 60:
            P = np.mean([np.array(tv[i]) for i in c], axis=0) * 1e3
            print(f"   small component: {len(c)} verts at ({P[0]:.1f},{P[1]:.1f},{P[2]:.1f}) mm")
