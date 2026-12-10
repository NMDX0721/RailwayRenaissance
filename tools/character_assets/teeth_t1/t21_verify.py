# R8-T2.1 five-weight verification. usage: blender -b -P t21_verify.py -- runtime.blend
# 1) 'in front of first skin surface': vertex lies in front of the first Body surface met by a ray from the camera side. At A=0 (closed lips) this is a LEAK / skin penetration and must be 0;
#    at A>0 the upper arch (fixed) is legitimately exposed by the opening lips, so only the lower arch must stay 0 at every weight.
# 3) teeth/gum vs the opposing jaw; 4) rigid-motion check of the lower dentition at every weight; 5) representative lower vertices.
import bpy, sys, numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
a = sys.argv[sys.argv.index("--") + 1:]; bpy.ops.wm.open_mainfile(filepath=a[0])
def ev(o, w):
    if o.data.shape_keys:
        for k in o.data.shape_keys.key_blocks[1:]: k.value = w if k.name == "Mouth_A" else 0.0
    bpy.context.view_layer.update(); e = o.evaluated_get(bpy.context.evaluated_depsgraph_get()); m = e.to_mesh(); mw = e.matrix_world
    return [mw @ v.co for v in m.vertices], [tuple(p.vertices) for p in m.polygons]
DIRS = [Vector(d).normalized() for d in ((0.267, 0.534, 0.801), (-0.61, 0.33, -0.72), (0.15, -0.9, 0.41))]
def inside(t, p):
    votes = 0
    for d in DIRS:
        c = 0; o = p.copy()
        for _ in range(100):
            r = t.ray_cast(o, d)
            if r[0] is None: break
            c += 1; o = r[0] + d * 1e-6
        votes += c % 2
    return votes >= 2
body = bpy.data.objects["Suiyue_Body"]; N = ("Suiyue_Teeth_Upper", "Suiyue_Teeth_Lower", "Suiyue_Gum_Upper", "Suiyue_Gum_Lower")
rest = {}
for w in (0, 0.25, 0.5, 0.75, 1.0):
    bV, bP = ev(body, w); bt = BVHTree.FromPolygons(bV, bP); D = Vector((0, -1, 0))
    Vs = {n: ev(bpy.data.objects[n], w) for n in N}; Ts = {n: BVHTree.FromPolygons(*Vs[n]) for n in N}
    line = [f"VERIFY A={w:.2f}"]
    for n in N:
        poke = 0; deep = 0.0
        for p in Vs[n][0]:
            h = bt.ray_cast(Vector((p.x, -0.4, p.z)), Vector((0, 1, 0)))
            if h[0] is not None and p.y < h[0].y - 0.00005: poke += 1; deep = max(deep, (h[0].y - p.y) * 1e3)
        line.append(f"{n[7:]}: in front of first skin surface {poke} verts" + (f" (max {deep:.1f} mm = visible through the opened mouth)" if poke else ""))
    print(" | ".join(line))
    c1 = sum(inside(Ts["Suiyue_Teeth_Upper"], p) for p in Vs["Suiyue_Teeth_Lower"][0]); c2 = sum(inside(Ts["Suiyue_Teeth_Lower"], p) for p in Vs["Suiyue_Teeth_Upper"][0])
    c3 = sum(inside(Ts["Suiyue_Gum_Upper"], p) for p in Vs["Suiyue_Teeth_Lower"][0]); c4 = sum(inside(Ts["Suiyue_Teeth_Upper"], p) for p in Vs["Suiyue_Gum_Lower"][0])
    c5 = sum(inside(Ts["Suiyue_Gum_Lower"], p) for p in Vs["Suiyue_Teeth_Upper"][0]); c6 = sum(inside(Ts["Suiyue_Teeth_Lower"], p) for p in Vs["Suiyue_Gum_Upper"][0])
    print(f"VERIFY A={w:.2f} opposing penetration: lowerTeeth in upperTeeth {c1}, upperTeeth in lowerTeeth {c2}, lowerTeeth in upperGum {c3}, lowerGum in upperTeeth {c4}, upperTeeth in lowerGum {c5}, upperGum in lowerTeeth {c6}")
    Lt = np.array([v[:] for v in Vs["Suiyue_Teeth_Lower"][0]]) * 1e3; Lg = np.array([v[:] for v in Vs["Suiyue_Gum_Lower"][0]]) * 1e3
    rest[w] = (Lt, Lg)
Lt0, Lg0 = rest[0]; idx = [int(np.argmax(Lt0[:, 2])), int(np.argmin(Lt0[:, 1])), int(np.argmax(Lt0[:, 0])), int(np.argmin(Lt0[:, 0])), int(np.argmin(Lg0[:, 2]))]
print("VERIFY rigid: pairwise distance spread of the lower dentition over A=0..1 (mm): ", end="")
rng = np.random.default_rng(1); pairs = rng.integers(0, len(Lt0), (400, 2))
dev = max(np.abs(np.linalg.norm(rest[w][0][pairs[:, 0]] - rest[w][0][pairs[:, 1]], axis=1) - np.linalg.norm(Lt0[pairs[:, 0]] - Lt0[pairs[:, 1]], axis=1)).max() for w in rest)
gdev = max(np.abs(np.linalg.norm(rest[w][1][pairs[:, 0] % len(Lg0)] - rest[w][1][pairs[:, 1] % len(Lg0)], axis=1) - np.linalg.norm(Lg0[pairs[:, 0] % len(Lg0)] - Lg0[pairs[:, 1] % len(Lg0)], axis=1)).max() for w in rest)
print(f"teeth {dev:.5f}, gum {gdev:.5f}")
print("VERIFY representative lower vertices (incisal top, most labial, +x molar, -x molar, gum bottom): displacement from rest at A=0/.25/.5/.75/1")
for k, i in enumerate(idx):
    print("   v%d (%.1f,%.1f,%.1f): " % (k, *(Lt0[i] if k < 4 else Lg0[i])) + ", ".join(f"{np.linalg.norm((rest[w][0] if k < 4 else rest[w][1])[i] - (Lt0[i] if k < 4 else Lg0[i])):.2f}" for w in rest))
