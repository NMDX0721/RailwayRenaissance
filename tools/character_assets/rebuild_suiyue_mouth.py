"""Rebuild Suiyue's lips and mouth as one closed, clean surface (supersedes add_suiyue_mouth_interior.py).

The Meshy lips were a single skin sheet with folded slivers and pin holes along the mouth line (dark strokes, a dark ring when
anything dark sat behind them, knife-thin lips seen from the side, a see-through gap between the lip rim and the mouth cavity).
This script:
  1. removes the previous mouth interior (vertices >= N_BODY_BASE) and every skin face inside the lip footprint (the vermilion
     plus a 1.2 mm margin), plus the loose inner sheets behind the lips; vertices are kept (loose) so indices stay stable;
  2. finds the hole outline on the welded skin and grows a parametric lip grid from it: row 0 is the original outline vertices
     (no seam), the outer rows follow the measured front surface of the original lips, the rim rolls round with a 0.9 mm radius,
     and lining rows run back to the mouth cavity, which is built with the same columns (one closed surface skin -> lip -> mouth);
  3. upper tooth arch (wider, ends tucked into the cheeks), simplified lower arch, tongue;
  4. shape keys: outer-lip vertices interpolate the deltas of the original front-layer lip vertices of the same lip (upper/lower),
     the rim and lining follow their column's rim vertex, the cavity front fades out over six rings and is kept behind the
     deformed skin, lower teeth / tongue follow the lower lip;
  5. lip UVs go column x row into a free 192x80 block of the body albedo (x2176-2368, y1760-1840); the colours for it are written
     to <out>.lippatch.npz and painted by paint_suiyue_lip_patch.py (front-projected copy of the existing lip painting).
Input must still have the original Meshy lips, e.g. the FBX of commit 8280768d7:
  git show 8280768d7:Assets/Models/Characters/Suiyue/Suiyue_Meshy_Base.fbx > base.fbx
Run: blender -b --factory-startup -P rebuild_suiyue_mouth.py -- <base.fbx> <out.fbx>"""
import sys, math
import bpy, bmesh
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree
from mathutils.geometry import intersect_point_tri, barycentric_transform
src, out = sys.argv[sys.argv.index("--") + 1:][:2]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src, use_anim=False)
body = bpy.data.objects["Suiyue_Body"]; me = body.data
N = 220956                     # body skin vertex count (everything after it is generated here)
TEX = 4096.0
Mw = body.matrix_world.copy(); Mi = Mw.inverted(); Mi3 = Mi.to_3x3()
ZL, XC = 1.4887, .0200         # mouth line height, mouth corner |x| (measured from the painted lips)
_bx = np.array([0, .002, .004, .006, .008, .010, .012, .014, .016, .018, .020])
_up = np.array([1.4919, 1.4917, 1.4913, 1.4911, 1.4911, 1.4910, 1.4908, 1.4905, 1.4900, 1.4896, 1.4887])
_lo = np.array([1.4818, 1.4818, 1.4820, 1.4824, 1.4829, 1.4836, 1.4841, 1.4845, 1.4854, 1.4865, 1.4887])
def z_up(x): return float(np.interp(min(abs(x), XC), _bx, _up))
def z_lo(x): return float(np.interp(min(abs(x), XC), _bx, _lo))
MARGIN = .0012
def in_footprint(x, z, m=MARGIN):
    if abs(x) > XC + m: return False
    return z_lo(x) - m < z < z_up(x) + m

# ---------------------------------------------------------------- 0. drop previous interior, load everything into one bmesh
bm = bmesh.new(); bm.from_mesh(me)
bm.verts.ensure_lookup_table()
if len(bm.verts) > N:
    bmesh.ops.delete(bm, geom=[bm.verts[i] for i in range(N, len(bm.verts))], context="VERTS")
    print("REMOVED previous interior")
bm.verts.index_update(); bm.verts.ensure_lookup_table(); bm.faces.ensure_lookup_table()
uvl = bm.loops.layers.uv.active
coll = bm.loops.layers.color.active
dfl = bm.verts.layers.deform.active
shp = [bm.verts.layers.shape[k.name] for k in me.shape_keys.key_blocks]   # shp[0] = Basis
KN = [k.name for k in me.shape_keys.key_blocks]
def W(v, s=0): return Mw @ v[shp[s]]
# ---------------------------------------------------------------- 1. front surface of the original lips (depth + UV per x,z)
GX = np.arange(-.030, .03001, .0002); GZ = np.arange(1.470, 1.50401, .0002)
skin_faces = [f for f in bm.faces if all(v.index < N for v in f.verts)]
Pw = [W(v) for v in bm.verts]
tris = []; tri_face = []
for f in skin_faces:
    vs = [v.index for v in f.verts]
    for k in range(1, len(vs) - 1): tris.append((vs[0], vs[k], vs[k + 1])); tri_face.append((f, 0, k, k + 1))
bvh = BVHTree.FromPolygons(Pw, tris)
D = np.full((len(GZ), len(GX)), np.nan); DU = np.full((len(GZ), len(GX), 2), np.nan)
for i, z in enumerate(GZ):
    for j, x in enumerate(GX):
        h = bvh.ray_cast(Vector((x, -1.0, z)), Vector((0, 1, 0)))
        if h[0] is None: continue
        D[i, j] = h[0].y
        f, a, b, c = tri_face[h[2]]; L = list(f.loops)
        q = barycentric_transform(h[0], Pw[L[a].vert.index], Pw[L[b].vert.index], Pw[L[c].vert.index],
                                  Vector((*L[a][uvl].uv, 0)), Vector((*L[b][uvl].uv, 0)), Vector((*L[c][uvl].uv, 0)))
        DU[i, j] = (q.x, q.y)
def blur(a, s=2):
    k = np.exp(-np.arange(-3 * s, 3 * s + 1) ** 2 / (2 * s * s)); k /= k.sum()
    ok = np.isfinite(a); b = np.where(ok, a, 0.0); w = ok.astype(float)
    for ax in (0, 1):
        b = np.apply_along_axis(lambda r: np.convolve(r, k, "same"), ax, b); w = np.apply_along_axis(lambda r: np.convolve(r, k, "same"), ax, w)
    return b / np.maximum(w, 1e-9)
Ds = blur(D, 3)                                       # 0.6 mm smoothing: keeps the lip volume, drops the crumple
def depth(x, z):
    fi = (z - GZ[0]) / .0002; fj = (x - GX[0]) / .0002
    i0 = int(min(max(math.floor(fi), 0), len(GZ) - 2)); j0 = int(min(max(math.floor(fj), 0), len(GX) - 2))
    ti = min(max(fi - i0, 0), 1); tj = min(max(fj - j0, 0), 1)
    return float(Ds[i0, j0] * (1 - ti) * (1 - tj) + Ds[i0 + 1, j0] * ti * (1 - tj) + Ds[i0, j0 + 1] * (1 - ti) * tj + Ds[i0 + 1, j0 + 1] * ti * tj)
def depth_raw(x, z):
    i = int(round((z - GZ[0]) / .0002)); j = int(round((x - GX[0]) / .0002))
    i = min(max(i, 0), len(GZ) - 1); j = min(max(j, 0), len(GX) - 1)
    return float(D[i, j])
def csmooth(a, sig, side_=None):
    """circular gaussian smoothing over columns (axis 0); with side_, columns on the other lip get no weight"""
    n = len(a); out_ = np.zeros_like(a); r = int(3 * sig) + 1
    for j in range(n):
        acc = 0; ws = 0
        for o in range(-r, r + 1):
            jj = (j + o) % n
            if side_ is not None and side_[jj] != side_[j]: continue
            w = math.exp(-o * o / (2 * sig * sig)); acc = acc + a[jj] * w; ws += w
        out_[j] = acc / ws
    return out_
def front_uv(x, z):
    i = int(round((z - GZ[0]) / .0002)); j = int(round((x - GX[0]) / .0002))
    i = min(max(i, 0), len(GZ) - 1); j = min(max(j, 0), len(GX) - 1)
    return DU[i, j].tolist()
# original front-layer lip vertices (delta sources), split by lip
src_up, src_lo = [], []
# split upper/lower by how the vertex moves in Mouth_A (at rest the upper lip overhangs the line, so height alone mislabels it)
_iA = KN.index("Mouth_A"); cand = []
for v in bm.verts:
    p = W(v)
    if abs(p.x) > .028 or abs(p.z - ZL) > .012 or p.y > -.05: continue
    dd = depth(p.x, p.z)
    if not math.isfinite(dd) or abs(p.y - dd) > .0025: continue
    cand.append((v.index, p.x, p.z, (Mw @ v[shp[_iA]]).z - p.z))
cand = np.array(cand)
for i, x, z, dz in cand:
    band = cand[np.abs(cand[:, 1] - x) < .001]
    drop = max(-band[:, 3].min(), 0.0)
    if drop > .0008:
        if dz < -.45 * drop: src_lo.append(int(i))
        elif dz > -.20 * drop: src_up.append(int(i))
    else:
        if z > ZL + .0004: src_up.append(int(i))
        elif z < ZL - .0004: src_lo.append(int(i))
print("DELTA sources upper", len(src_up), "lower", len(src_lo))

# ---------------------------------------------------------------- 2. delete lip footprint + loose inner sheets
dele = []
for f in skin_faces:
    c = sum((Pw[v.index] for v in f.verts), Vector()) / len(f.verts)
    if c.y > -.05: continue
    if in_footprint(c.x, c.z): dele.append(f); continue
    if abs(c.x) < .030 and 1.466 < c.z < 1.503 and c.y < -.055:
        dd = depth(c.x, c.z)
        if math.isfinite(dd) and c.y > dd + .0025:                         # inner sheets well behind the front surface ...
            h = bvh.ray_cast(Vector((c.x, -1.0, c.z)), Vector((0, 1, 0)))
            if h[0] is None or tri_face[h[2]][0] is not f: dele.append(f)  # ... unless it is what the front view sees
bmesh.ops.delete(bm, geom=dele, context="FACES_ONLY")
bm.verts.ensure_lookup_table(); bm.faces.ensure_lookup_table()
print("DELETED lip faces", len(dele))

# ---------------------------------------------------------------- 3. hole outline on the welded skin
# cidR: vertices welded by rest position (UV-seam duplicates and the split lip corners); cidA: welded only when they coincide in
# every shape key (so a split corner gives two columns that open apart when the mouth opens)
allk = np.stack([np.array([tuple(Mw @ bm.verts[i][s]) for i in range(N)]) for s in shp], 1)
_, cidR = np.unique(np.round(allk[:, 0] / 2e-6).astype(np.int64), axis=0, return_inverse=True); cidR = cidR.ravel()
_, cidA = np.unique(np.round(allk.reshape(N, -1) / 2e-6).astype(np.int64), axis=0, return_inverse=True); cidA = cidA.ravel()
from collections import Counter, defaultdict
def near_mouth(p, m=.0070): return in_footprint(p.x, p.z, m) and p.y < -.055
def outline():
    ec = Counter(); efaces = defaultdict(list)
    for f in bm.faces:
        vs = [v.index for v in f.verts]
        if max(vs) >= N: continue
        for k in range(len(vs)):
            a, b = vs[k], vs[(k + 1) % len(vs)]; ca, cb = cidR[a], cidR[b]
            if ca == cb: continue
            key = (min(ca, cb), max(ca, cb)); ec[key] += 1; efaces[key].append((f, a, b))
    adj = defaultdict(list); bf = Counter(); mem = defaultdict(set)
    for key, n in ec.items():
        if n != 1: continue
        f, a, b = efaces[key][0]
        if not (near_mouth(Pw[a]) and near_mouth(Pw[b])): continue
        adj[key[0]].append(key[1]); adj[key[1]].append(key[0]); bf[f] += 1
    return adj, bf
# clean the hole outline: drop faces touching pinch points (more than two outline neighbours) and 'ear' faces with two or
# more outline edges, until the outline is one simple loop
for it in range(12):
    adj, bf = outline()
    pinch = {c for c in adj if len(adj[c]) > 2}
    kill = {f for f, n in bf.items() if n >= 2}
    if pinch:
        for f in bm.faces:
            if all(v.index < N for v in f.verts) and any(cidR[v.index] in pinch for v in f.verts): kill.add(f)
    kill = [f for f in kill if near_mouth(sum((Pw[v.index] for v in f.verts), Vector()) / len(f.verts), .0070)]
    if not kill: break
    bmesh.ops.delete(bm, geom=kill, context="FACES_ONLY"); bm.faces.ensure_lookup_table()
    print("OUTLINE cleanup pass", it, "pinch", len(pinch), "removed faces", len(kill))
seen = set(); loops = []
for s0 in adj:
    if s0 in seen: continue
    comp = []; st = [s0]
    while st:
        c = st.pop()
        if c in seen: continue
        seen.add(c); comp.append(c); st += adj[c]
    loops.append(comp)
loops.sort(key=len, reverse=True)
hole = loops[0]
members = defaultdict(list)
for i in range(N):
    if cidR[i] in adj and bm.verts[i].link_faces: members[cidR[i]].append(i)
P = lambda c: Pw[members[c][0]]
# small leftover holes in the skin around the mouth (they used to be hidden by the inner sheets): close them with the
# vertices they already have, so no shape-key data is needed
for lp in loops[1:]:
    if not (3 <= len(lp) <= 40) or any(len(adj[c]) != 2 for c in lp): continue
    od = [lp[0]]; vis = {lp[0]}
    while True:
        nb = [n for n in adj[od[-1]] if n not in vis]
        if not nb: break
        od.append(nb[0]); vis.add(nb[0])
    vs = [bm.verts[members[c][0]] for c in od]
    if len(set(vs)) < 3: continue
    uvs = [next((l[uvl].uv.copy() for l in v.link_loops), Vector((0, 0))) for v in vs]
    try: f = bm.faces.new(vs)
    except ValueError: continue
    f.smooth = True; f.material_index = 0
    for l, uu in zip(f.loops, uvs):
        l[uvl].uv = uu
        if coll: l[coll] = (0, 0, 0, 1)
    bm.normal_update()
    if (Mw.to_3x3() @ f.normal).y > 0: f.normal_flip()
    bmesh.ops.triangulate(bm, faces=[f])
    print("FILLED skin hole with", len(vs), "outline vertices")
print("HOLE outline clusters", len(hole), "ends/pinches", sum(len(adj[c]) != 2 for c in hole), "other boundary pieces", [len(l) for l in loops[1:6]])
start = max(hole, key=lambda c: P(c).x)
order = [start]; cur = start; vis = {start}
while True:
    nb = [n for n in adj[cur] if n not in vis]
    if not nb: break
    cur = nb[0]; vis.add(cur); order.append(cur)
if np.mean([P(c).z for c in order[1: len(order) // 3]]) < ZL: order = [order[0]] + order[1:][::-1]   # upper lip first
print("ORDERED outline", len(order), "of", len(hole))
iA = KN.index("Mouth_A")
def lift(i): return (Mw @ bm.verts[i][shp[iA]]).z - Pw[i].z
ileft = min(range(len(order)), key=lambda n: P(order[n]).x)
cols = []; side = []; tail = []
for n, c in enumerate(order):
    groups = defaultdict(list)
    for i in members[c]: groups[cidA[i]].append(i)
    reps = sorted((g[0] for g in groups.values()), key=lift, reverse=True)     # upper-lip copy first
    sd = 1 if 0 < n < ileft else (-1 if n > ileft else 0)
    if len(reps) > 1: print("  split outline point at x=%.4f z=%.4f -> %d columns" % (P(c).x, P(c).z, len(reps)))
    if n == 0 and len(reps) > 1:
        cols.append(bm.verts[reps[0]]); side.append(1); tail = [bm.verts[r] for r in reps[1:]]
        continue
    for m, r in enumerate(reps):
        cols.append(bm.verts[r]); side.append(sd if sd else (1 if m == 0 else -1))
for v in tail: cols.append(v); side.append(-1)
side = [s_ if s_ else 1 for s_ in side]
NC = len(cols)
# ---------------------------------------------------------------- 4. lip grid in world rest pose
K_OUT, K_ROLL, K_LIN = 10, 4, 5
R_ROLL, GAP = .0009, .0002
CZ, RX, RZ, YB, RINGS = 1.4868, .0182, .0078, -.030, 14
xb = max(abs(Pw[v.index].x) for v in cols)
grid = []           # grid[j] = list of world points, rows 1.. (row 0 is cols[j])
cav_a = []
Bs = csmooth(np.array([tuple(Pw[v.index]) for v in cols]), 1.6)
# lip-edge parameter: columns spread evenly (by arc length of the smoothed outline) along each lip, monotonic from corner to corner
XE = np.zeros(NC)
for sd in (1, -1):
    idx = [j for j in range(NC) if side[j] == sd]
    seg = [0.0] + [float(np.hypot(*(Bs[b_, [0, 2]] - Bs[a_, [0, 2]]))) for a_, b_ in zip(idx[:-1], idx[1:])]
    u = np.cumsum(seg) / max(sum(seg), 1e-9)
    for j, uu in zip(idx, u): XE[j] = XC * .995 * ((1 - 2 * uu) if sd > 0 else (-1 + 2 * uu))
for jj, v in enumerate(cols):
    B = Pw[v.index]
    xe = float(XE[jj])
    s = side[jj]
    c = math.sqrt(max(0.0, 1 - (xe / XC) ** 2))
    ze = ZL + s * GAP / 2 * c
    r = R_ROLL * max(c, .25)
    zpre = ze + s * r                                       # where the roll starts (r away from the lip contact line)
    pts = []
    for k in range(1, K_OUT + 1):
        t = k / K_OUT; t = t * t * (3 - 2 * t) * .35 + t * .65
        wb = min(1.0, k / 2.0)                              # rows leave the saw-toothed outline for a smoothed copy of it
        bx = B.x * (1 - wb) + Bs[jj, 0] * wb; bz = B.z * (1 - wb) + Bs[jj, 2] * wb
        x = bx + (xe - bx) * t; z = bz + (zpre - bz) * t
        yr, yb = depth_raw(x, z), depth(x, z); al = min(1.0, (k - 1) / 3.0)
        y = yb if not math.isfinite(yr) else (yr if not math.isfinite(yb) else yr * (1 - al) + yb * al)
        if not math.isfinite(y): y = B.y
        if k == 1: y = B.y + (y - B.y) * .5                # first row eases off the original surface
        pts.append(Vector((x, y, z)))
    E2 = pts[-1]
    for k in range(1, K_ROLL + 1):
        ph = math.pi / 2 * k / K_ROLL
        pts.append(Vector((E2.x, E2.y + r * (1 - math.cos(ph)), E2.z - s * r * math.sin(ph))))
    Rend = pts[-1]
    a = math.acos(max(-1, min(1, xe / XC))) * s
    cav_a.append(a)
    C0 = Vector((RX * 1.3 * math.cos(a), -.070 + .006 * min((abs(math.cos(a))) ** 2, 1), CZ + RZ * math.sin(a)))
    Lh = (C0 - Rend).length * .9
    for k in range(1, K_LIN + 1):
        t = k / K_LIN
        h00 = 2 * t ** 3 - 3 * t * t + 1; h10 = t ** 3 - 2 * t * t + t; h01 = -2 * t ** 3 + 3 * t * t; h11 = t ** 3 - t * t
        pts.append(Rend * h00 + Vector((0, Lh, 0)) * h10 + C0 * h01 + Vector((0, Lh * .6, 0)) * h11)
    grid.append(pts)
NR = K_OUT + K_ROLL + K_LIN            # rows after row 0; last row = cavity ring 0
# cavity rings 1..RINGS with the same columns
for j in range(NC):
    a = cav_a[j]
    for i in range(1, RINGS + 1):
        t = i / RINGS; y = -.070 + (YB + .070) * t
        kk = 1.0 if t < .45 else math.cos((t - .45) / .55 * math.pi / 2)
        x = RX * (1 + .30 * max(0, 1 - t / .35)) * kk * math.cos(a); z = CZ + RZ * kk * math.sin(a)
        grid[j].append(Vector((x, y, z)))
NROW = NR + RINGS
# ---------------------------------------------------------------- 5. create verts/faces
deltas = {}                                                  # vert -> list of world deltas per shape key
def new_vert(pw, groups):
    v = bm.verts.new(Mi @ pw)
    for s in shp: v[s] = v.co.copy()
    if groups is not None:
        for g, w in groups.items(): v[dfl][g] = w
    return v
head_g = body.vertex_groups["mixamorig:Head"].index
col_uv = []
for v0 in cols:
    ls = [l for l in v0.link_loops]
    col_uv.append(ls[0][uvl].uv.copy() if ls else Vector((0, 0)))
GV = []
for j, v0 in enumerate(cols):
    grp = dict(v0[dfl].items())
    row = [v0]
    for k, p in enumerate(grid[j]):
        row.append(new_vert(p, grp if k < NR else {head_g: 1.0}))     # lip + lining: weights of the outline vertex; cavity: head
    GV.append(row)
cap = new_vert(Vector((0, YB, CZ)), {head_g: 1.0})
# UV layout: upper block rows y1772..1798, lower block y1802..1828, columns x2188..2356
PX0, PX1 = 2188, 2356
UPY, LOY = 1774, 1804
ups = [j for j in range(NC) if side[j] > 0]; los = [j for j in range(NC) if side[j] < 0]
upos = {}
for lst in (ups, los):
    xs = sorted(lst, key=lambda j: grid[j][K_OUT - 1].x)
    for n, j in enumerate(xs): upos[j] = PX0 + (PX1 - PX0) * (n / max(len(xs) - 1, 1))
def lip_uv(j, k, half):
    # column j of lip half 'half' (+1/-1); if j belongs to the other half (corner quad) clamp it to this half's end
    u = upos[j] if side[j] == half else (PX1 if grid[j][K_OUT - 1].x > 0 else PX0)
    v = (UPY if half > 0 else LOY) + 2 + k                  # one texel row per grid row, at the texel centre
    return ((u + .5) / TEX, 1 - (v + .5) / TEX)
def uv_cavity(y): t = min(max((y + 0.072) / 0.042, 0), 1); return ((1274 + .5) / TEX, 1 - (162 + 60 * t) / TEX)
lipF = []; cavF = []
for j in range(NC):
    j2 = (j + 1) % NC
    half = side[j] if side[j] == side[j2] else side[j]
    for k in range(NROW):
        quad = (GV[j][k], GV[j2][k], GV[j2][k + 1], GV[j][k + 1])
        try: f = bm.faces.new(quad)
        except ValueError: continue
        f.smooth = True; f.material_index = 0
        L = list(f.loops)
        for l, (jj, kk) in zip(L, ((j, k), (j2, k), (j2, k + 1), (j, k + 1))):
            if k < NR: l[uvl].uv = lip_uv(jj, kk, half)
            else: l[uvl].uv = uv_cavity((Mw @ l.vert.co).y)
            if coll: l[coll] = (0, 0, 0, 1) if k < NR else (0, 0, 0, 0)
        (lipF if k < NR else cavF).append(f)
    f = bm.faces.new((GV[j][NROW], GV[j2][NROW], cap)); f.smooth = True
    for l in f.loops:
        l[uvl].uv = uv_cavity(YB)
        if coll: l[coll] = (0, 0, 0, 0)
    cavF.append(f)
bm.normal_update()
# orientation: outer lip faces (row 0-3, centre columns) must face the camera (-y)
probe = [f for f in lipF if abs((Mw @ f.calc_center_median()).x) < .008 and (Mw @ f.calc_center_median()).y < -.078]
votes = sum(1 if (Mw.to_3x3() @ f.normal).y < 0 else -1 for f in probe)
if votes < 0: bmesh.ops.reverse_faces(bm, faces=lipF + cavF); bm.normal_update()
lipS = set(lipF)
print("LIP grid columns", NC, "rows", NROW, "faces lip", len(lipF), "cavity", len(cavF), "orientation votes", votes)
# ---------------------------------------------------------------- 6. teeth and tongue (rigid, head-weighted)
def uv_tooth(t, x=0.0): return ((1294 + 8.5 * max(-1, min(1, x / .0100))) / TEX, 1 - (162 + 60 * min(max(t, 0), 1)) / TEX)
def uv_tongue(y): t = min(max((y + 0.038) / -0.030, 0), 1); return (1322 / TEX, 1 - (162 + 60 * t) / TEX)
def arch(xr, y0, curve, th, n, edge_fn, top):
    """tooth arch: x across, curving back by 'curve' at the ends; edge_fn(x) -> (z_top, z_bottom)"""
    secs = []
    for i in range(n + 1):
        u = -1 + 2 * i / n; x = u * xr; y = y0 + curve * u * u
        zt, zb = edge_fn(x)
        secs.append([new_vert(Vector((x, y, zt)), {head_g: 1.0}), new_vert(Vector((x, y, zb)), {head_g: 1.0}),
                     new_vert(Vector((x, y + th, zb)), {head_g: 1.0}), new_vert(Vector((x, y + th, zt)), {head_g: 1.0})])
    fs = []
    for a_, b_ in zip(secs[:-1], secs[1:]):
        for k in range(4): fs.append(bm.faces.new((a_[k], a_[(k + 1) % 4], b_[(k + 1) % 4], b_[k])))
    fs.append(bm.faces.new(secs[0][::-1])); fs.append(bm.faces.new(secs[-1]))
    return fs, [v for s in secs for v in s]
def upper_edge(x):
    ax = abs(x); zt = 1.4888
    if ax < .0034: h, hw, off = .0034, .0017, 0.0
    elif ax < .0068: h, hw, off = .0032, .0017, .0034
    elif ax < .0094: h, hw, off = .0030, .0013, .0068
    else: h, hw, off = .0030 * max(.06, 1 - (ax - .0094) / .0029) ** .8, .0012, .0094   # premolars taper to nothing inside the cheek
    zb = zt - h + .00035 * min(abs((ax - (off + hw)) / hw), 1.4) ** 3
    return zt, max(zb, zt - h - .0001)
def lower_edge(x):
    ax = abs(x); zb = 1.4778
    if ax < .0032: h, hw, off = .0026, .0016, 0.0
    elif ax < .0064: h, hw, off = .0024, .0016, .0032
    else: h, hw, off = .0022 * max(.06, 1 - max(0, ax - .0082) / .0026) ** .8, .0011, .0064
    return zb + h - .0003 * min(abs((ax - (off + hw)) / hw), 1.4) ** 3, zb
lbF, lbV = arch(.0108, -.0598, .0135, .0015, 64, lower_edge, False)
tbF, tbV = arch(.0122, -.0605, .0160, .0016, 84, upper_edge, True)
def finish(fs, uvfun, ref, smooth):
    bm.normal_update()
    bad = [f for f in fs if f.normal.dot(Mi @ ref(Mw @ f.calc_center_median()) - f.calc_center_median()) > 0]
    if bad: bmesh.ops.reverse_faces(bm, faces=bad)
    for f in fs:
        f.smooth = smooth; f.material_index = 0
        for l in f.loops:
            l[uvl].uv = uvfun(Mw @ l.vert.co)
            if coll: l[coll] = (0, 0, 0, 0)
finish(lbF, lambda co: uv_tooth((co.z - 1.4778) / .0026, co.x * 1.17 * .0085 / .0108), lambda c: Vector((c.x, c.y + .0008, 1.4791)), False)
finish(tbF, lambda co: uv_tooth((1.4888 - co.z) / .0038, co.x * 1.087 * .0092 / .0122), lambda c: Vector((c.x, c.y + .0008, 1.4869)), False)
tg = bmesh.ops.create_uvsphere(bm, u_segments=24, v_segments=12, radius=1.0)
tgV = tg["verts"]
for v in tgV:
    p = Vector((v.co.x * .0112, -.048 + v.co.y * .0138, 1.4780 + v.co.z * .0042)); v.co = Mi @ p
    for s in shp: v[s] = v.co.copy()
    v[dfl][head_g] = 1.0
tgF = list({f for v in tgV for f in v.link_faces})
finish(tgF, lambda co: uv_tongue(co.y), lambda c: Vector((0, -.048, 1.4816)), True)
# keep teeth/tongue behind the rebuilt lips (ray from the front against the new skin)
bm.verts.ensure_lookup_table(); bm.faces.ensure_lookup_table()
Pn = [Mw @ v.co for v in bm.verts]
front_tris = []
for f in bm.faces:
    vs = [v.index for v in f.verts]
    if f in lipS or max(vs) < N:
        for k in range(1, len(vs) - 1): front_tris.append((vs[0], vs[k], vs[k + 1]))
bvh2 = BVHTree.FromPolygons(Pn, front_tris)
for v in tbV + lbV + tgV:
    p = Mw @ v.co; h = bvh2.ray_cast(Vector((p.x, -1.0, p.z)), Vector((0, 1, 0)))
    if h[0] is not None and h[0].y > -.075 and p.y < h[0].y + .0035:
        p.y = h[0].y + .0035; v.co = Mi @ p
        for s in shp: v[s] = v.co.copy()

# ---------------------------------------------------------------- 7. shape-key deltas
def kd_of(idx):
    t = KDTree(len(idx))
    for n, i in enumerate(idx): t.insert(Mw @ bm.verts[i][shp[0]], n)
    t.balance(); return t
kd_up, kd_lo = kd_of(src_up), kd_of(src_lo)
srcD = {}
def delta(i, s): return (Mw @ bm.verts[i][shp[s]]) - (Mw @ bm.verts[i][shp[0]])
moving = [s for s in range(1, len(shp)) if any(delta(i, s).length > 5e-5 for i in src_up[::3] + src_lo[::3])]
print("KEYS moving the lips", [KN[s] for s in moving])
rimD = {}
raw = np.zeros((len(moving), NC, K_OUT, 3))
for j in range(NC):
    kd, lst = (kd_up, src_up) if side[j] > 0 else (kd_lo, src_lo)
    for k in range(1, K_OUT + 1):
        p = Mw @ GV[j][k][shp[0]]
        hits = kd.find_n(p, 12)
        ws = [math.exp(-(d / .0009) ** 2) + 1e-9 for _, _, d in hits]
        for si, s in enumerate(moving):
            raw[si, j, k - 1] = tuple(sum((delta(lst[n], s) * w for (_, n, _), w in zip(hits, ws)), Vector()) / sum(ws))
for si, s in enumerate(moving):
    for k in range(K_OUT):
        raw[si, :, k] = csmooth(raw[si, :, k], 3.0, side)    # neighbouring columns of the same lip move together
    for k in range(2, K_OUT - 1):                             # and along each column (rows 3..9)
        raw[si, :, k] = (raw[si, :, k - 1] + 2 * raw[si, :, k] + raw[si, :, k + 1]) / 4
    for j in range(NC):
        for k in range(1, K_OUT + 1):
            dd = Vector(raw[si, j, k - 1])
            if k == 1: dd = (dd + delta(GV[j][0].index, s)) * .5   # first row: half the outline vertex's own motion
            p = Mw @ GV[j][k][shp[0]]; GV[j][k][shp[s]] = Mi @ (p + dd)
            if k == K_OUT: rimD[(j, s)] = dd
for j in range(NC):
    for k in range(K_OUT + 1, NROW + 1):
        v = GV[j][k]; p = Mw @ v[shp[0]]
        if k <= NR: f = 1.0 - .15 * (k - K_OUT) / (NR - K_OUT)
        else: f = .85 * max(0.0, 1 - (k - NR) / 6)
        for s in moving: v[shp[s]] = Mi @ (p + rimD[(j, s)] * f)
# keep cavity rings (not the lining) behind the deformed skin + lips in every pose
skin_polys = [tuple(v.index for v in f.verts) for f in bm.faces if all(v.index < N for v in f.verts) or f in lipS]
for s in [0]:                      # rest pose only: the cavity front is now stitched to the lips, so the poses need no push
    Pk = [Mw @ v[shp[s]] for v in bm.verts]
    bt = BVHTree.FromPolygons(Pk, skin_polys); moved = 0
    for j in range(NC):
        for k in range(NR + 1, NROW + 1):
            v = GV[j][k]; pw = Mw @ v[shp[s]]
            h = bt.ray_cast(Vector((pw.x, -1.0, pw.z)), Vector((0, 1, 0)))
            if h[0] is None: continue
            yh = h[0].y + .0030
            if pw.y < yh and (h[0].y - pw.y) < .012:
                dy = yh - pw.y; pw.y = yh; v[shp[s]] = Mi @ pw; moved += 1
                if s == 0:                       # rest pose: shift every key by the same amount (keeps the deltas)
                    v.co = v[shp[0]].copy()
                    for s2 in moving: v[shp[s2]] = Mi @ ((Mw @ v[shp[s2]]) + Vector((0, dy, 0)))
    if moved: print("CLAMP", KN[s], moved)
# lower teeth follow the lower lip rim (centre columns), tongue at 60 %
jc = [j for j in range(NC) if side[j] < 0 and abs(grid[j][K_OUT - 1].x) < .006]
for s in moving:
    dj = sum((rimD[(j, s)] for j in jc), Vector()) / max(len(jc), 1)
    for vs_, f in ((lbV, 1.0), (tgV, .6)):
        for v in vs_: v[shp[s]] = Mi @ ((Mw @ v[shp[0]]) + dj * f)
print("JAW columns", len(jc))
# ---------------------------------------------------------------- 8. lip patch colour recipe for paint_suiyue_lip_patch.py
rec = []   # (u_px, v_px, kind, a, b): kind 0 = copy albedo at uv (a,b); kind 1 = roll (a = rim albedo u, b = v; depth in row); kind 2 = lining t
for j in range(NC):
    for half in (side[j],):
        for k in range(0, NR + 1):
            uvp = lip_uv(j, k, half); up = uvp[0] * TEX - .5; vp = (1 - uvp[1]) * TEX - .5
            if k == 0:
                uu = col_uv[j]; rec.append((up, vp, 0, uu.x, uu.y, 0))
            elif k <= K_OUT:
                p = grid[j][k - 1]; uu = front_uv(p.x, p.z); rec.append((up, vp, 0, uu[0], uu[1], 0))
            elif k <= K_OUT + K_ROLL:
                p = grid[j][K_OUT - 1]; uu = front_uv(p.x, p.z); rec.append((up, vp, 1, uu[0], uu[1], (k - K_OUT) / K_ROLL))
            else:
                p = grid[j][K_OUT - 1]; uu = front_uv(p.x, p.z); rec.append((up, vp, 2, uu[0], uu[1], (k - K_OUT - K_ROLL) / K_LIN))
np.savez(out + ".lippatch.npz", rec=np.array(rec, np.float64), box=np.array([2176, 1760, 2368, 1840]))
print("PATCH recipe", len(rec))
# ---------------------------------------------------------------- write back
bm.to_mesh(me); bm.free(); me.update()
print("FINAL verts", len(me.vertices), "faces", len(me.polygons), "keys", len(me.shape_keys.key_blocks))
bpy.ops.object.select_all(action="DESELECT")
for o in bpy.context.scene.objects: o.select_set(True)
bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={"ARMATURE", "MESH"}, use_mesh_modifiers=False,
    mesh_smooth_type="FACE", use_tspace=True, add_leaf_bones=False, bake_anim=False, path_mode="STRIP")
