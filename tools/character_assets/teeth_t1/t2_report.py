# R8-T2 report. usage: blender -b -P t2_report.py -- teeth_master.blend runtime.blend
# 1) arch geometry (width/depth/arch length/curvature) upper vs lower  2) neighbour contacts (gap / penetration)  3) overjet / overbite / occlusal clearances
# 4) lower gum vs mouth floor space (A=0)  5) jaw-vertex distance change at A=0..1 for representative lower-arch vertices
import bpy, sys, math, numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
sys.path.insert(0, __file__.rsplit("\\", 1)[0] if "\\" in __file__ else __file__.rsplit("/", 1)[0])
import t1_geom as g
a = sys.argv[sys.argv.index("--") + 1:]; MASTER, RUNTIME = a[0], a[1]
print("REPORT ---- 1) arch geometry (mm, character frame, right half mirrored)")
for jaw in "UL":
    lay = [t for t in g.layout(jaw) if t["side"] == 1]
    xs = [t["x"] for t in lay]; ys = [t["y"] for t in lay]
    P = g.ARCH[jaw]
    print(f" {jaw}: tooth centres " + "; ".join(f"{t['name']}({t['x']:.1f},{t['y']:.1f})" for t in lay))
    print(f"    arch width (centre-to-centre of last molars) {2*xs[-1]:.1f}; depth (midline->last molar centre) {ys[-1]-ys[0]:.1f}; outer width at molars ~{2*(xs[-1]+lay[-1]['D']/2*0.9):.1f}; params {P}")
    x, y, s, psi = g.arch_curve(jaw); kap = np.gradient(psi, s)
    for sq in (2.5, 6, 10, 14, 20, 30): i = int(np.searchsorted(s, sq)); print(f"    s={sq:4.1f} mm: curvature {kap[i]:.3f}/mm (radius {1/kap[i]:.1f} mm), tangent angle {math.degrees(psi[i]):.1f} deg")
print("REPORT ---- 2) neighbour contacts in the master (gap >0 / penetration <0, mm)")
bpy.ops.wm.open_mainfile(filepath=MASTER)
objs = {o.name: o for o in bpy.data.objects if o.name.startswith("Tooth_")}
def tree(o):
    mw = o.matrix_world; vs = [mw @ v.co for v in o.data.vertices]; return BVHTree.FromPolygons(vs, [tuple(p.vertices) for p in o.data.polygons]), vs
T = {n: tree(o) for n, o in objs.items()}
def pair(n1, n2):
    t1, v1 = T[n1]; t2, v2 = T[n2]; best = 1e9
    for v in v1:
        h = t2.find_nearest(v)
        if h[0] is not None: best = min(best, h[3])
    for v in v2:
        h = t1.find_nearest(v)
        if h[0] is not None: best = min(best, h[3])
    # penetration: vertices of one inside the other (ray parity)
    pen = 0.0
    for (ta, va, tb, nb) in ((t1, v1, t2, n2), (t2, v2, t1, n1)):
        for v in va:
            h = tb.ray_cast(v, Vector((0, 0, 1)))
            cnt = 0; o = v.copy()
            while True:
                r = tb.ray_cast(o, Vector((0, 0, 1)))
                if r[0] is None: break
                cnt += 1; o = r[0] + Vector((0, 0, 1e-7))
            if cnt % 2 == 1:
                n_ = tb.find_nearest(v); pen = max(pen, n_[3] if n_[0] is not None else 0)
    return best * 1e3, pen * 1e3
for jc in ("1", "2", "3", "4"):
    seq = [f"Tooth_{jc}{i}" for i in range(1, 8)]
    row = []
    for p, q in zip(seq[:-1], seq[1:]): d, pen = pair(p, q); row.append(f"{p[-2:]}-{q[-2:]}: gap {d:.3f}" + (f" / penetration {pen:.3f}" if pen > 0.0005 else ""))
    print("  ", " | ".join(row))
d, pen = pair("Tooth_11", "Tooth_21"); print(f"   midline 11-21: gap {d:.3f}" + (f" / penetration {pen:.3f}" if pen > 0.0005 else "")); d, pen = pair("Tooth_31", "Tooth_41"); print(f"   midline 31-41: gap {d:.3f}" + (f" / penetration {pen:.3f}" if pen > 0.0005 else ""))
print("REPORT ---- 3) overjet / overbite / occlusal clearance at rest (A=0)")
def vv(n): return np.array([v[:] for v in T[n][1]])
u1, l1 = vv("Tooth_11"), vv("Tooth_31"); uz = u1[:, 2].min(); lz = l1[:, 2].max()
uedge = u1[u1[:, 2] < uz + 0.0004]; ledge = l1[l1[:, 2] > lz - 0.0004]
print(f"   overbite (upper edge below lower edge) = {(lz - uz)*1e3:.2f} mm (upper central lowest z {uz*1e3:.2f}, lower central highest z {lz*1e3:.2f} -> positive = upper overlaps lower)")
print(f"   overjet: upper incisal edge labial y {uedge[:,1].min()*1e3:.2f} vs lower central labial surface at edge level y {ledge[:,1].min()*1e3:.2f}; horizontal distance upper-edge to lower labial = {(ledge[:,1].min()-uedge[:,1].min())*1e3:.2f} mm ; lower labial vs upper LINGUAL edge {(ledge[:,1].min()-uedge[:,1].max())*1e3:.2f} mm")
tu = BVHTree.FromObject  # unused
allu = [n for n in T if n[6] in "12"]; alll = [n for n in T if n[6] in "34"]
def occ(n_l):
    best = 1e9; tl = T[n_l]
    for u in allu:
        for v in tl[1]:
            h = T[u][0].find_nearest(v)
            if h[0] is not None: best = min(best, h[3])
    return best * 1e3
print("   nearest upper surface to each lower tooth (mm): " + ", ".join(f"{n[-2:]}:{occ(n):.2f}" for n in sorted(alll) if n[6] == "3"))
print("REPORT ---- 4/5) runtime: lower gum vs cavity floor, jaw rigid distances")
bpy.ops.wm.open_mainfile(filepath=RUNTIME)
body = bpy.data.objects["Suiyue_Body"]; gl = bpy.data.objects["Suiyue_Gum_Lower"]; tl_ = bpy.data.objects["Suiyue_Teeth_Lower"]; tu_ = bpy.data.objects["Suiyue_Teeth_Upper"]
def world_verts(o, **sk):
    for k, v in sk.items(): o.data.shape_keys.key_blocks[k].value = v
    bpy.context.view_layer.update(); e = o.evaluated_get(bpy.context.evaluated_depsgraph_get()); m = e.to_mesh(); mw = e.matrix_world
    return np.array([(mw @ v.co)[:] for v in m.vertices])
for A in (0.0, 0.25, 0.5, 0.75, 1.0):
    for o in (gl, tl_): o.data.shape_keys.key_blocks["Mouth_A"].value = A
    body.data.shape_keys.key_blocks["Mouth_A"].value = A; bpy.context.view_layer.update()
    eb = body.evaluated_get(bpy.context.evaluated_depsgraph_get()); mb = eb.to_mesh(); mw = eb.matrix_world
    bt = BVHTree.FromPolygons([mw @ v.co for v in mb.vertices], [tuple(p.vertices) for p in mb.polygons])
    G = world_verts(gl); Tl = world_verts(tl_); Tu = world_verts(tu_)
    # cavity floor + tongue shells of the old Body (UV blocks 1264-1284 cavity, 1316-1328 tongue)
    me_ = mb; uvl = me_.uv_layers.active.data; cf = []
    for pgn in me_.polygons:
        u = uvl[pgn.loop_start].uv; px = u.x * 4096
        if 1316 <= px < 1328: cf.append(tuple(pgn.vertices))      # tongue shell only (the cavity shell is the mouth interior itself: teeth/gum are supposed to be inside it)
    ct = BVHTree.FromPolygons([mw @ v.co for v in mb.vertices], cf)
    # distance lower gum bottom vertices (lowest 15%) to the body surface below/behind (floor of mouth / chin inner)
    zlow = G[:, 2] < np.percentile(G[:, 2], 15)
    dmin = min(ct.find_nearest(Vector(p))[3] for p in G[zlow]) * 1e3
    inside = 0
    for p in G:
        o = Vector(p); cnt = 0
        while True:
            r = ct.ray_cast(o, Vector((0, 0, 1)))
            if r[0] is None: break
            cnt += 1; o = r[0] + Vector((0, 0, 1e-7))
        inside += cnt % 2
    # representative vertices: lower incisal edge centre, canine tip, molar mesial cusp -> distance to the nearest upper tooth vertex
    print(f"   A={A:.2f}: lower gum lowest-15% vertices nearest tongue shell {dmin:.2f} mm, gum vertices inside the old placeholder tongue volume: {inside}; lower teeth top z {Tl[:,2].max()*1e3:.2f}, upper teeth bottom z {Tu[:,2].min()*1e3:.2f}, vertical clearance (upper bottom - lower top) {(Tu[:,2].min()-Tl[:,2].max())*1e3:.2f} mm")
# representative-vertex distances over the jaw sweep: pick 3 lower vertices & measure distance to their rest positions and to the hinge
for o in (tl_, gl): o.data.shape_keys.key_blocks["Mouth_A"].value = 0
body.data.shape_keys.key_blocks["Mouth_A"].value = 0
R0 = world_verts(tl_); idx = [int(np.argmax(R0[:, 2] - 0 * R0[:, 1])), int(np.argmin(R0[:, 1])), int(np.argmax(R0[:, 1]))]
rows = []
for A in (0.0, 0.25, 0.5, 0.75, 1.0):
    tl_.data.shape_keys.key_blocks["Mouth_A"].value = A; bpy.context.view_layer.update(); R = world_verts(tl_); rows.append(R[idx])
print("   representative lower vertices (highest, most-labial, most-lingual) displacement from rest, mm: " + " | ".join(f"A={A:.2f}: " + ", ".join(f"{np.linalg.norm(r[i]-rows[0][i])*1e3:.2f}" for i in range(3)) for A, r in zip((0, .25, .5, .75, 1), rows)))
d01 = lambda p, q: np.linalg.norm(rows[p][0] - rows[p][1]) * 1e3
print("   inter-vertex distances (rigidity check) A=0 vs A=1 (mm): " + ", ".join(f"{np.linalg.norm(rows[0][i]-rows[0][j])*1e3:.4f} vs {np.linalg.norm(rows[4][i]-rows[4][j])*1e3:.4f}" for i, j in ((0, 1), (0, 2), (1, 2))))
print("REPORT END")
