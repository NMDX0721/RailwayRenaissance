# usage: blender -b -P t1_pen.py -- runtime.blend [weights comma list]  -> penetration of teeth/gum against the Body shell and upper vs lower teeth
import bpy, sys, numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
a = sys.argv[sys.argv.index("--") + 1:]; bpy.ops.wm.open_mainfile(filepath=a[0])
ws = [float(x) for x in (a[1] if len(a) > 1 else "0,1").split(",")]
dg = bpy.context.evaluated_depsgraph_get()
def evalmesh(ob, w):
    for k in ob.data.shape_keys.key_blocks[1:] if ob.data.shape_keys else []: k.value = w if k.name == "Mouth_A" else 0.0
    bpy.context.view_layer.update(); dg = bpy.context.evaluated_depsgraph_get()
    e = ob.evaluated_get(dg); m = e.to_mesh()
    mw = e.matrix_world
    # Armature modifier at rest pose keeps world == mesh coords * object matrix
    V = [mw @ v.co for v in m.vertices]; P = [tuple(p.vertices) for p in m.polygons]
    return V, P, m, e
DIRS = [Vector(d).normalized() for d in ((0.267, 0.534, 0.801), (-0.61, 0.33, -0.72), (0.15, -0.9, 0.41))]
def inside(t, p):
    votes = 0
    for d in DIRS:
        c = 0; o = p.copy()
        for _ in range(200):
            r = t.ray_cast(o, d)
            if r[0] is None: break
            c += 1; o = r[0] + d * 1e-6
        votes += c % 2
    return votes >= 2
def bvh(ob, w):
    V, P, m, e = evalmesh(ob, w); t = BVHTree.FromPolygons(V, P); return t, V
body = bpy.data.objects["Suiyue_Body"]
for w in ws:
    print(f"--- Mouth_A = {w}")
    bt, bV = bvh(body, w)
    objs = {n: bpy.data.objects[n] for n in ("Suiyue_Teeth_Upper", "Suiyue_Teeth_Lower", "Suiyue_Gum_Upper", "Suiyue_Gum_Lower")}
    Vs = {}; Ts = {}
    for n, o in objs.items(): Ts[n], Vs[n] = bvh(o, w)
    for n in objs:
        bad = []; near = 0; mind = 9.0
        for p in Vs[n]:
            r = bt.find_nearest(p, 0.03)
            if r[0] is not None: near += 1; mind = min(mind, (p - r[0]).length * 1e3)       # nearest Body surface within 3 mm; behind-the-surface by normal sign (local test: reliable close to the wall)
            if r[0] is not None and (p - r[0]).dot(r[1]) < 0: bad.append(((p - r[0]).length * 1e3, p))
        d = sorted(bad, key=lambda x: -x[0])
        print(f"{n}: within 3mm of Body surface {near}, closest {mind:.3f} mm;"); print(f"{n}: verts behind Body shell {len(bad)}/{len(Vs[n])}; max depth {d[0][0] if d else 0:.3f} mm; worst at {tuple(round(c*1e3,1) for c in d[0][1]) if d else ''}")
    for n in objs:     # vertices in front of the outer skin (visible from outside with the face closed / not through the mouth opening) = poking through lips/chin
        pk = []
        for p in Vs[n]:
            r = bt.ray_cast(Vector((p.x, -0.4, p.z)), Vector((0, 1, 0)))
            if r[0] is not None and r[0].y > p.y + 1e-5: pk.append(((r[0].y - p.y) * 1e3, p))
        d = sorted(pk, key=lambda x: -x[0])
        print(f"{n}: POKE (in front of first skin surface) {len(pk)}; max {d[0][0] if d else 0:.3f} mm at {tuple(round(c*1e3,1) for c in d[0][1]) if d else ''}")
    for x, y in (("Suiyue_Teeth_Upper", "Suiyue_Teeth_Lower"), ("Suiyue_Gum_Upper", "Suiyue_Teeth_Lower"), ("Suiyue_Teeth_Upper", "Suiyue_Gum_Lower")):
        bad = []
        for p in Vs[y]:
            if inside(Ts[x], p):
                r = Ts[x].find_nearest(p); bad.append((p - r[0]).length * 1e3)
        print(f"{y} verts inside {x}: {len(bad)}, max depth {max(bad) if bad else 0:.3f} mm")
