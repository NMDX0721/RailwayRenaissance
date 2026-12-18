# R8-T2.1 occlusion metrics on the runtime blend at rest (A=0). usage: blender -b -P t21_occ.py -- runtime.blend
# Definitions (character frame, mm; +Z up, -Y forward):
#  overbite = z(lowest point of upper central edge) vs z(highest point of lower central edge): positive when the upper edge lies BELOW the lower edge (vertical overlap)
#  overjet  = y(lower central incisal-edge centroid, labial-most ridge) - y(upper central incisal-edge centroid, labial-most ridge): positive when the upper incisor is in front
#  Rest pose = closed-lip rest pose; the diagnostic occlusal pose (see t21_occ_pose) raises the lower arch until the first contact (no change to Mouth_A).
import bpy, sys, numpy as np, math
from mathutils import Vector
from mathutils.bvhtree import BVHTree
a = sys.argv[sys.argv.index("--") + 1:]; bpy.ops.wm.open_mainfile(filepath=a[0])
def W(o): m = np.array(o.matrix_world); return np.array([m[:3, :3] @ np.array(v.co) + m[:3, 3] for v in o.data.vertices]) * 1e3
U = W(bpy.data.objects["Suiyue_Teeth_Upper"]); L = W(bpy.data.objects["Suiyue_Teeth_Lower"])
# per tooth split: vertices are in tooth order, 7*2 teeth per jaw, equal vertex count per tooth class: rebuild from component connectivity
def comps(o):
    V = W(o); par = list(range(len(V)))
    def f(x):
        while par[x] != x: par[x] = par[par[x]]; x = par[x]
        return x
    for p in o.data.polygons:
        vs = list(p.vertices)
        for i in range(1, len(vs)): par[f(vs[0])] = f(vs[i])
    d = {}
    for i in range(len(V)): d.setdefault(f(i), []).append(i)
    return V, sorted(d.values(), key=lambda c: np.mean(V[c][:, 0]))
Vu, cu = comps(bpy.data.objects["Suiyue_Teeth_Upper"]); Vl, cl = comps(bpy.data.objects["Suiyue_Teeth_Lower"])
def info(V, c): P = V[c]; return dict(cx=P[:, 0].mean(), cy=P[:, 1].mean(), zmin=P[:, 2].min(), zmax=P[:, 2].max(), P=P)
tu = [info(Vu, c) for c in cu]; tl = [info(Vl, c) for c in cl]     # sorted by x: index 0..13 (0..6 = x<0 side, 13 = most +x)
names = ["7", "6", "5", "4", "3", "2", "1", "1", "2", "3", "4", "5", "6", "7"]
def edge(t, upper):
    P = t["P"]; z = P[:, 2]
    sel = P[z < z.min() + 0.25] if upper else P[z > z.max() - 0.25]
    return sel[:, 0].mean(), sel[:, 1].min(), (z.min() if upper else z.max())
print("OCC ---- incisors")
for k, side in ((6, "-x"), (7, "+x")):
    ex, ey, ez = edge(tu[k], True); lx, ly, lz = edge(tl[k], False)
    print(f"OCC central {side}: upper edge z {ez:.2f}, lower edge z {lz:.2f} -> overbite {lz-ez:.2f} mm ; upper edge labial y {ey:.2f}, lower edge labial y {ly:.2f} -> overjet {ly-ey:.2f} mm")
print("OCC ---- canine / first molar correspondence (x mm of tooth centre, + = distal along arch is outward)")
for k, nm in ((5, "lateral"), (4, "canine"), (3, "P1"), (2, "P2"), (1, "M1"), (0, "M2")):
    for kk, sd in ((k, "-x"), (13 - k, "+x")):
        print(f"OCC {nm:7s} {sd}: upper centre ({tu[kk]['cx']:.2f},{tu[kk]['cy']:.2f}) lower centre ({tl[kk]['cx']:.2f},{tl[kk]['cy']:.2f})  dx {tu[kk]['cx']-tl[kk]['cx']:.2f}  dy {tu[kk]['cy']-tl[kk]['cy']:.2f}")
# canine cusp tip relation
def tip(t, upper):
    P = t["P"]; i = np.argmin(P[:, 2]) if upper else np.argmax(P[:, 2]); return P[i]
for sd, k in (("-x", 4), ("+x", 9)):
    tu_ = tip(tu[k], True); tl_ = tip(tl[k], False); tl_p1 = tip(tl[k + (1 if sd == "+x" else -1)], False)
    print(f"OCC canine tip {sd}: upper tip x {tu_[0]:.2f}; lower canine tip x {tl_[0]:.2f}; lower P1 tip x {tl_p1[0]:.2f} (upper tip should sit distal to lower canine, in the embrasure to P1)")
# M1: upper mesiobuccal cusp over lower buccal groove: upper M1 centre should be ~1/2 cusp (1-1.5 mm) mesial of lower M1 centre
print("OCC ---- clearance at rest")
tr = BVHTree.FromPolygons([Vector(v * 1e-3) for v in Vu], [tuple(p.vertices) for p in bpy.data.objects["Suiyue_Teeth_Upper"].data.polygons])
for k, nm in ((6, "31"), (7, "41"), (4, "33"), (9, "43"), (2, "35/45"), (1, "36"), (12, "46")):
    d = min(tr.find_nearest(Vector(p * 1e-3))[3] for p in tl[k]["P"]) * 1e3
    print(f"OCC lower tooth idx {k} ({nm}) nearest upper-tooth surface {d:.2f} mm")
