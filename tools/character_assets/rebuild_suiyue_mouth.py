"""Rebuild Suiyue's lips and mouth as one closed, clean surface (supersedes add_suiyue_mouth_interior.py).

The Meshy lips were a single skin sheet with folded slivers and pin holes along the mouth line (dark strokes, a dark ring when
anything dark sat behind them, knife-thin lips seen from the side, a see-through gap between the lip rim and the mouth cavity).
This script:
  1. removes the previous mouth interior (vertices >= N_BODY_BASE) and every skin face inside the lip footprint (the vermilion
     plus a 1.2 mm margin), plus the loose inner sheets behind the lips; vertices are kept (loose) so indices stay stable;
  2. finds the hole outline on the welded skin and grows a parametric lip grid from it: row 0 is the original outline vertices
     (no seam), the outer rows follow the measured front surface of the original lips, the rim rolls round with a 0.9 mm radius,
     and lining rows run back to the mouth cavity, which is built with the same columns (one closed surface skin -> lip -> mouth);
  3. individual rounded teeth on an upper / lower arch (5 + 4 per side, small gaps, tilted crowns), tongue with a high dorsum;
     the cavity front ring sits just in front of the teeth so the lips are a ~5 mm bulb, not a 2 cm tube; the lips overlap
     0.8 mm at rest and every tooth is tested by rays to stay hidden behind the closed lips (rest, smile, sad, pout);
  4. shape keys: outer-lip vertices interpolate the deltas of the original front-layer lip vertices of the same lip (upper/lower),
     corners close to a point, the upper lip lifts a little in open keys; a jaw rotation (hinge y=0, z=1.500, angle from each
     key's lower-lip drop) moves chin skin, lower teeth, tongue and the cavity floor; chin-skin deltas are smoothed;
  5. lip UVs go column x row into a free 192x80 block of the body albedo (x2176-2368, y1760-1840); the colours for it are written
     to <out>.lippatch.npz and painted by paint_suiyue_lip_patch.py (front-projected copy of the existing lip painting).
Input must still have the original Meshy lips, e.g. the FBX of commit 8280768d7:
  git show 8280768d7:Assets/Models/Characters/Suiyue/Suiyue_Meshy_Base.fbx > base.fbx
Run: blender -b --factory-startup -P rebuild_suiyue_mouth.py -- <base.fbx> <out.fbx>"""
import sys, math, os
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
# R7.3 experiment (env UL_UP/LL_DN/UL_BUL in mm, default 0 = R7.2 output; UL_UP=3 LL_DN=1.5 UL_BUL=2 was tried and rejected: jagged skin border, 90-degree plate unchanged): the lip footprint (hole in the skin the lip grid grows from) is taller: UL_UP / LL_DN millimetres at the centre, tapering to 0 at the corners
UL_UP = float(os.environ.get("UL_UP", "0")) * 1e-3; LL_DN = float(os.environ.get("LL_DN", "0")) * 1e-3
UL_BUL = float(os.environ.get("UL_BUL", "0")) * 1e-3     # extra forward volume of the upper lip front rows
_taper = 1 - (_bx / XC) ** 2
_up = _up + UL_UP * _taper; _lo = _lo - LL_DN * _taper
def z_up(x): return float(np.interp(min(abs(x), XC), _bx, _up))
def z_lo(x): return float(np.interp(min(abs(x), XC), _bx, _lo))
MARGIN = .0012
SM_BND = float(os.environ.get("SM_BND", "2.5")) * 1e-3     # R7.5: smoothing band starts this far outside the lip footprint (0 = right at the hole boundary)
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
# ---------------------------------------------------------------- 0b. R6: perioral surface - philtrum fill + local low-pass of the Meshy crumple
# Every vertex of the skin around the mouth gets the same displacement in all shape-key layers, so the key deltas stay as they were.
def sstp(v, a_, b_):
    t_ = min(max((v - a_) / (b_ - a_), 0.0), 1.0); return t_ * t_ * (3 - 2 * t_)
def shift_all(v, dw):
    do = Mi3 @ dw
    v.co = v.co + do
    for sl in shp: v[sl] = v[sl] + do
def band_w(x, y, z):
    if y > -.060: return 0.0
    dfp = max(abs(x) - (XC + MARGIN + SM_BND), (z_lo(x) - MARGIN - SM_BND) - z, z - (z_up(x) + MARGIN + SM_BND))
    fin_ = sstp(dfp, 0.0, .0040)
    e_ = math.hypot(x / .055, (z - 1.470) / .050)
    fout_ = 1 - sstp(e_, .65, 1.0)
    fnose = 1 - sstp(z, 1.4995, 1.5060)
    return fin_ * fout_ * fnose
# (0) local refinement: the Meshy skin around the mouth is 2-4 mm irregular triangles (that is the facetting / star artefacts); split every
#     edge inside the band once (shape keys, UVs and skin weights are interpolated by bmesh), then smooth. New vertices are appended, so N moves.
SUB_LEVELS = 2
for lev in range(SUB_LEVELS):
    wv = {v.index: band_w(*W(v)) for v in bm.verts if v.index < N}
    cut = [e for e in bm.edges if e.verts[0].index < N and e.verts[1].index < N and not (e.verts[0].is_boundary or e.verts[1].is_boundary) and min(wv[e.verts[0].index], wv[e.verts[1].index]) > (.30 if lev == 0 else .55)]
    bmesh.ops.subdivide_edges(bm, edges=cut, cuts=1, use_grid_fill=True, use_smooth_even=False)
    bm.verts.index_update(); bm.verts.ensure_lookup_table(); bm.edges.index_update(); bm.faces.index_update(); bm.faces.ensure_lookup_table()
    N = len(bm.verts)
    print("REFINED level", lev, "split", len(cut), "edges, skin verts now", N)
Pw0 = [W(v) for v in bm.verts]
# (a) philtrum: the Meshy philtrum is a vertical wall 2.5 mm behind the lip tip, so the lip reads as an eave sticking out of it;
#     bring the wall forward (peak 1.3 mm, 0 at the lip footprint and at the nose base) so skin -> lip is one convex volume
PH_Z0, PH_Z1, PH_PK = 1.4935 + UL_UP, 1.5068 + UL_UP, 2.6e-3
nfill = 0
for v in bm.verts:
    if v.index >= N: continue
    p_ = Pw0[v.index]
    if p_.y > -.060 or abs(p_.x) > .032 or not (PH_Z0 < p_.z < PH_Z1): continue
    fz = sstp(p_.z, PH_Z0, PH_Z0 + .0030) * (1 - sstp(p_.z, PH_Z1 - .0075, PH_Z1))
    fx = 1 - sstp(abs(p_.x), .012, .032)
    amp = PH_PK * fz * fx
    if amp > 1e-6: shift_all(v, Vector((0, -amp, 0))); nfill += 1
print("PHILTRUM filled", nfill, "vertices")
# (b) low-pass (Taubin, no shrink) of the rest shape in an elliptical band around the mouth, none inside the lip footprint + 2.5 mm
Pw0 = [W(v) for v in bm.verts]
_P = np.array([(q.x, q.y, q.z) for q in Pw0[:N]])
_, cidP = np.unique(np.round(_P / 2e-6).astype(np.int64), axis=0, return_inverse=True); cidP = cidP.ravel(); ncP = int(cidP.max()) + 1
cnt = np.bincount(cidP, minlength=ncP).astype(float)
Xc = np.zeros((ncP, 3)); np.add.at(Xc, cidP, _P); Xc /= cnt[:, None]
wc = np.array([band_w(*Xc[c]) for c in range(ncP)])
ea = []; eb = []
for e in bm.edges:
    a_, b_ = e.verts[0].index, e.verts[1].index
    if a_ >= N or b_ >= N: continue
    ca, cb = cidP[a_], cidP[b_]
    if ca != cb: ea += [ca, cb]; eb += [cb, ca]
ea = np.array(ea); eb = np.array(eb)
pairs = np.unique(np.stack([ea, eb], 1), axis=0); ea, eb = pairs[:, 0], pairs[:, 1]
deg = np.maximum(np.bincount(ea, minlength=ncP), 1).astype(float)
nbr = {}
for a_, b_ in zip(ea.tolist(), eb.tolist()): nbr.setdefault(a_, set()).add(b_)
wfp = np.array([sstp(max(abs(Xc[c][0]) - (XC + MARGIN + SM_BND), (z_lo(Xc[c][0]) - MARGIN - SM_BND) - Xc[c][2], Xc[c][2] - (z_up(Xc[c][0]) + MARGIN + SM_BND)), 0.0, .0040) if Xc[c][1] < -.060 else 0.0 for c in range(ncP)])
X = Xc.copy(); act = wc > 1e-4
def lap(Y):
    sm = np.zeros_like(Y); np.add.at(sm, ea, Y[eb]); return sm / deg[:, None] - Y
for it in range(30):
    X += .5 * (wc * act)[:, None] * lap(X)
    X += -.53 * (wc * act)[:, None] * lap(X)
# folded faces: (1) faces whose orientation the smoothing flipped get their displacement halved, (2) faces that are already folded or
# back-facing in the Meshy rest shape inside the region get a few plain Laplacian passes
face_cs = []
for f in bm.faces:
    if any(v.index >= N for v in f.verts): continue
    cs = [cidP[v.index] for v in f.verts]
    if len(set(cs[:3])) == 3 and wc[cs].max() > 0: face_cs.append(cs[:3])
FC = np.array(face_cs)
def fnorm(Y): 
    q = Y[FC]; return np.cross(q[:, 1] - q[:, 0], q[:, 2] - q[:, 0])
n0 = fnorm(Xc)
for rnd in range(8):
    n1 = fnorm(X); bad = (n1 * n0).sum(1) < .25 * np.maximum((n0 * n0).sum(1), 1e-18)
    if not bad.any(): break
    cb = np.unique(FC[bad].ravel()); X[cb] = Xc[cb] + (X[cb] - Xc[cb]) * .5
for rnd2 in range(30):                      # still folded: give those vertices their original place back, ease their neighbours
    n1 = fnorm(X); bad = (n1 * n0).sum(1) < .25 * np.maximum((n0 * n0).sum(1), 1e-18)
    if not bad.any(): break
    cb = np.unique(FC[bad].ravel()); X[cb] = Xc[cb]
    nb_ = set()
    for c in cb.tolist(): nb_.update(nbr.get(c, ()))
    nb_ = np.array(sorted(nb_ - set(cb.tolist())), dtype=int)
    if len(nb_): X[nb_] = Xc[nb_]
print("FOLD repair rounds", rnd, rnd2, "faces still folded", int(bad.sum()))

dX = X - Xc; mag = np.linalg.norm(dX, axis=1)
big = mag > 2.0e-3
dX[big] *= (2.0e-3 / mag[big])[:, None]
print("SMOOTHED perioral band: clusters", int(act.sum()), "max shift %.2f mm" % (np.linalg.norm(dX, axis=1).max() * 1000))
for v in bm.verts:
    if v.index >= N: continue
    d_ = dX[cidP[v.index]]
    if d_[0] or d_[1] or d_[2]: shift_all(v, Vector(d_))
# (c) the same low-pass on the shape-key DELTAS of the mouth keys in that band (stretched corners / cheeks / chin crumple in A, O, ...)
verts_by_c = [[] for _ in range(ncP)]
for v in bm.verts:
    if v.index < N and act[cidP[v.index]]: verts_by_c[cidP[v.index]].append(v)
actc = np.where(act)[0]
for ks, kn in enumerate(KN):
    if ks == 0 or not kn.startswith("Mouth_"): continue
    Dk = np.zeros((ncP, 3))
    for c in actc:
        m_ = verts_by_c[c]
        Dk[c] = np.mean([tuple(Mw @ v[shp[ks]] - Mw @ v[shp[0]]) for v in m_], axis=0)
    D0 = Dk.copy()
    for it in range(24):
        Dk += .5 * (wc * act)[:, None] * lap(Dk)
        Dk += -.53 * (wc * act)[:, None] * lap(Dk)
    chg = np.linalg.norm(Dk - D0, axis=1)
    for c in actc:
        dd = Dk[c] - D0[c]
        for v in verts_by_c[c]:
            q_ = Mw @ v[shp[ks]] + Vector(dd) + (Vector(D0[c]) - (Mw @ v[shp[ks]] - Mw @ v[shp[0]]))   # members share the cluster mean delta
            v[shp[ks]] = Mi @ q_
    print("SMOOTHED key delta", kn, "max change %.2f mm" % (chg.max() * 1000))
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

# ---------------------------------------------------------------- 2b. flipped Meshy triangles around the mouth
bm.normal_update(); flip = []
# adjacency is taken through position-welded clusters: Meshy splits vertices along UV seams, so link_faces alone misses neighbours
_wk = {}
def wkey(v): q = Pw[v.index]; return (round(q.x / 2e-6), round(q.y / 2e-6), round(q.z / 2e-6))
_edge = {}
for f in bm.faces:
    if max(v.index for v in f.verts) >= N: continue
    ks = [wkey(v) for v in f.verts]
    for a_ in range(len(ks)):
        k = (ks[a_], ks[(a_ + 1) % len(ks)]); k = k if k[0] <= k[1] else (k[1], k[0])
        if k[0] != k[1]: _edge.setdefault(k, []).append(f)
for rnd_ in range(3):
    found = []
    for f in bm.faces:
        if max(v.index for v in f.verts) >= N: continue
        c = Mw @ f.calc_center_median()
        if not (abs(c.x) < .075 and 1.410 < c.z < 1.540 and c.y < -.02): continue
        ks = [wkey(v) for v in f.verts]; nb = set()
        for a_ in range(len(ks)):
            k = (ks[a_], ks[(a_ + 1) % len(ks)]); k = k if k[0] <= k[1] else (k[1], k[0])
            for g in _edge.get(k, ()):
                if g is not f: nb.add(g)
        if len(nb) < 2: continue
        m_ = sum((g.normal for g in nb), Vector())
        if m_.length > 1e-9 and f.normal.dot(m_.normalized()) < -.15: found.append(f)
    if not found: break
    bmesh.ops.reverse_faces(bm, faces=found); bm.normal_update(); flip += found
print("FLIPPED inconsistent skin faces", len(flip))
# Meshy cracks: open edges whose vertices nearly coincide (< 0.1 mm) with another open-edge vertex (e.g. a slit on the chin
# that shows as a white tick, and opens once the chin moves) are snapped together in the rest pose and every key
bverts = [v for v in bm.verts if v.index < N and any(e.is_boundary for e in v.link_edges)]
bverts = [v for v in bverts if (lambda q: abs(q.x) < .06 and 1.44 < q.z < 1.52 and q.y < -.02 and not in_footprint(q.x, q.z, .003))(Pw[v.index])]
kdb = KDTree(len(bverts))
for n_, v in enumerate(bverts): kdb.insert(Pw[v.index], n_)
kdb.balance(); snapped = 0; done_ = set()
for n_, v in enumerate(bverts):
    if n_ in done_: continue
    grp = [m for _, m, d in kdb.find_range(Pw[v.index], .0001)]
    if len(grp) < 2: continue
    done_.update(grp)
    if max((Pw[bverts[m].index] - Pw[v.index]).length for m in grp) < 1e-6: continue    # exact UV-seam twins: already fine
    for sl in shp:
        avg = sum((bverts[m][sl] for m in grp), Vector()) / len(grp)
        for m in grp: bverts[m][sl] = avg.copy()
    for m in grp: bverts[m].co = bverts[m][shp[0]].copy(); Pw[bverts[m].index] = Mw @ bverts[m].co
    snapped += 1
print("SNAPPED near-coincident crack vertices", snapped)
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
R_ROLL, GAP = .0013, -.0008          # lips touch (slight overlap) at rest: no see-through slit in profile
YB, RINGS = -.030, 14
# cavity front ring (row NR) sits just in front of the teeth, so the lips are a rounded bulb ~5 mm thick, not a 2 cm tube
RX0 = .0200
ZU_C, ZL_C = 1.4945, 1.4790          # upper / lower vestibule (above the upper gum, below the lower teeth crowns)
YU_C, YL_C = -.0803, -.0730          # depth of the front ring at the upper / lower centre
def zcav(t, sa, kk=1.0):
    """cavity ring height: palate rises a little, the floor drops quickly to make room for the tongue"""
    top = ZU_C + .0035 * min(1, t / .3); flo = ZL_C - .0070 * min(1, t / .2) ** .7
    zc = (top + flo) / 2 if t > 0 else ZL
    return zc + ((top - zc) if sa > 0 else (zc - flo)) * kk * sa
xb = max(abs(Pw[v.index].x) for v in cols)
YC = max(depth(.0192, ZL), depth(-.0192, ZL)) + .0025              # cavity front at the mouth corners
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
    r = R_ROLL * (1.4 if s > 0 else 1.2) * max(c, .25)       # rounded rims: the upper lip reads as a bulb in profile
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
        y += ((.0016 - UL_BUL) if s > 0 else .0006) * c * ((k - 1) / (K_OUT - 1)) ** 1.2   # less pouty: vermilion eased back towards the rim
        pts.append(Vector((x, y, z)))
    E2 = pts[-1]
    for k in range(1, K_ROLL + 1):
        ph = math.pi / 2 * k / K_ROLL
        pts.append(Vector((E2.x, E2.y + r * (1 - math.cos(ph)), E2.z - s * r * math.sin(ph))))
    Rend = pts[-1]
    a = math.acos(max(-1, min(1, xe / XC))) * s
    cav_a.append(a)
    sa = math.sin(a); cx = RX0 * math.cos(a); cz = zcav(0, sa)
    yt = YC + ((YU_C if sa > 0 else YL_C) - YC) * abs(sa) ** .7
    dz_ = depth(cx, cz)
    C0 = Vector((cx, max(yt, dz_ + .003) if math.isfinite(dz_) else yt, cz))
    Lh = (C0 - Rend).length * .9
    for k in range(1, K_LIN + 1):
        t = k / K_LIN
        h00 = 2 * t ** 3 - 3 * t * t + 1; h10 = t ** 3 - 2 * t * t + t; h01 = -2 * t ** 3 + 3 * t * t; h11 = t ** 3 - t * t
        pts.append(Rend * h00 + Vector((0, Lh, 0)) * h10 + C0 * h01 + Vector((0, Lh * .6, 0)) * h11)
    grid.append(pts)
NR = K_OUT + K_ROLL + K_LIN            # rows after row 0; last row = cavity ring 0
# cavity rings 1..RINGS with the same columns
for j in range(NC):
    a = cav_a[j]; y0_ = grid[j][-1].y
    for i in range(1, RINGS + 1):
        t = i / RINGS; y = y0_ + (YB - y0_) * t
        kk = 1.0 if t < .45 else math.cos((t - .45) / .55 * math.pi / 2)
        grid[j].append(Vector((RX0 * kk * math.cos(a), y, zcav(t, math.sin(a), kk))))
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
cap = new_vert(Vector((0, YB, zcav(1, 0))), {head_g: 1.0})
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
class Arch:
    """dental arch y = y0 + curve*(x/xr)^2 at the incisal level, sampled by arc length from the midline"""
    def __init__(s_, xr, y0, curve):
        s_.xr, s_.y0, s_.curve = xr, y0, curve
        us = np.linspace(0, 1.6, 4001); xs = us * xr; ys = y0 + curve * us * us
        s_.xs, s_.ys = xs, ys; s_.ss = np.concatenate([[0], np.cumsum(np.hypot(np.diff(xs), np.diff(ys)))])
    def at(s_, sv):
        """point and inward normal (towards the tongue) at signed arc length sv"""
        sg = 1 if sv >= 0 else -1; sv = abs(sv)
        x = float(np.interp(sv, s_.ss, s_.xs)); y = float(np.interp(sv, s_.ss, s_.ys))
        tx, ty = 1.0, 2 * s_.curve * x / s_.xr ** 2; l = math.hypot(tx, ty)
        return sg * x, y, (-sg * ty / l, tx / l)
def make_tooth(ar, sc, wid, thick, z_root, z_edge, tilt, cusp, upper):
    """one rounded tooth: superellipse cross-section that follows the arch, tilted (crown leans out), narrowing and
    thinning towards the incisal edge with rounded corners; a canine/premolar gets a cusp of height 'cusp'"""
    hw = wid / 2; NS = 20
    rows = [0, .25, .5, .7, .82, .9, .95, .985, 1.0]
    rings = []
    for v in rows:
        lat_s = (.84 + .16 * min(1.0, v / .6) ** .8) if v < .82 else max(0.0, 1 - min((v - .82) / .18, 1.0) ** 2.2) ** .5 * .14 + .86
        th = thick * (1 - .35 * v * v)
        ring = []
        for n in range(NS):
            ph = 2 * math.pi * n / NS; c_, s2 = math.cos(ph), math.sin(ph)
            lat = hw * lat_s * math.copysign(abs(c_) ** (2 / 4.0), c_)
            dep = th * (.5 - .5 * math.copysign(abs(s2) ** (2 / 2.6), s2))      # 0 = labial face
            ze = z_edge + cusp * min(abs(lat) / hw, 1) ** 1.3 * (1 if upper else -1)
            z = z_root + (ze - z_root) * v
            x, y, nrm = ar.at(sc + lat)
            y = y + nrm[1] * dep + tilt * (z - z_edge); x = x + nrm[0] * dep
            ring.append(new_vert(Vector((x, y, z)), {head_g: 1.0}))
        rings.append(ring)
    fs = []
    for r0, r1 in zip(rings[:-1], rings[1:]):
        for n in range(NS): fs.append(bm.faces.new((r0[n], r0[(n + 1) % NS], r1[(n + 1) % NS], r1[n])))
    caps = [bm.faces.new(rings[0][::-1]), bm.faces.new(rings[-1])]
    fs += bmesh.ops.triangulate(bm, faces=caps, quad_method="BEAUTY", ngon_method="BEAUTY")["faces"]   # no n-gons (tangents)
    vs = [v for r in rings for v in r]
    ctr = sum((Mw @ v.co for v in vs), Vector()) / len(vs)
    bm.normal_update()
    bad = [f for f in fs if f.normal.dot(Mi @ ctr - f.calc_center_median()) > 0]
    if bad: bmesh.ops.reverse_faces(bm, faces=bad)
    for f in fs:
        f.smooth = True; f.material_index = 0
        for l in f.loops:
            p = Mw @ l.vert.co
            n_ = l.vert.index; ri = vs.index(l.vert) // NS; ni = vs.index(l.vert) % NS
            ph = 2 * math.pi * ni / NS
            l[uvl].uv = uv_tooth(rows[ri], .0100 * math.copysign(abs(math.cos(ph)) ** .5, math.cos(ph)))
            if coll: l[coll] = (0, 0, 0, 0)
    return fs, vs
def dentition(ar, widths, thicks, z_root, edges, cusps, tilt, upper, gap=.00012):
    allV = []; teeth = []
    for sg in (1, -1):
        sacc = gap / 2
        for w_, t_, ze, cu in zip(widths, thicks, edges, cusps):
            sc = sg * (sacc + w_ / 2); sacc += w_ + gap
            fs, vs = make_tooth(ar, sc, w_ - .00004, t_, z_root, ze, tilt, cu, upper)
            teeth.append(vs); allV += vs
    return teeth, allV
UPA = Arch(.0124, -.0785, .0170)
LOA = Arch(.0108, -.0722, .0130)
# upper: central, lateral, canine, two premolars (crowns hang below the mouth line, roots hidden under the vestibule)
upT, tbV = dentition(UPA, [.0033, .0027, .0026, .0024, .0023], [.0017, .0016, .0019, .0022, .0022], 1.4905,
                     [1.4855, 1.4857, 1.4857, 1.4863, 1.4869], [0, 0, .0003, .0002, .0002], .245, True)
loT, lbV = dentition(LOA, [.0023, .0025, .0026, .0024], [.0013, .0014, .0017, .0020], 1.4770,
                     [1.4837, 1.4835, 1.4838, 1.4828], [0, 0, .0004, .0003], -.28, False)
def make_gum(ar, half_w, z_root, sz, tilt, z_ref, thick=.0020):
    """R6: gum crescent hugging the tooth roots (labial bulge, over the root, hanging behind the teeth), ends tapering to the root line.
    Seen from below the teeth now grow out of a pink arch instead of hanging as separate posts."""
    prof = [(-.0005, -.0008), (-.0009, .0002), (-.0007, .0015), (-.0001, .0026), (.0009, .0030), (thick + .0006, .0024), (thick + .0014, .0010), (thick + .0016, -.0006)]
    ns = 61; rows = []
    for i in range(ns):
        sv = -half_w + 2 * half_w * i / (ns - 1)
        x0, y0, nr = ar.at(sv)
        fd = sstp(half_w - abs(sv), 0.0, .0025)
        ring = []
        for dn, dz in prof:
            dn_, dz_ = dn * fd, dz * fd
            z = z_root + sz * dz_
            ring.append(new_vert(Vector((x0 + nr[0] * dn_, y0 + nr[1] * dn_ + tilt * (z - z_ref), z)), {head_g: 1.0}))
        rows.append(ring)
    fs = [bm.faces.new((r0[k], r1[k], r1[k + 1], r0[k + 1])) for r0, r1 in zip(rows[:-1], rows[1:]) for k in range(len(prof) - 1)]
    bm.normal_update()
    votes = sum(1 if (Mw.to_3x3() @ f.normal).y < 0 else -1 for f in fs[:: len(prof) - 1])   # labial strip must face the camera
    if votes < 0: bmesh.ops.reverse_faces(bm, faces=fs)
    for f in fs:
        f.smooth = True; f.material_index = 0
        for l in f.loops:
            l[uvl].uv = ((1310.5) / TEX, 1 - (162 + 60 * .4) / TEX)
            if coll: l[coll] = (0, 0, 0, 0)
    return [v for r in rows for v in r]
gumU = make_gum(UPA, .0145, 1.4905, +1, .245, 1.486)
gumL = make_gum(LOA, .0105, 1.4770, -1, -.28, 1.4825)
tbV = tbV + gumU; lbV = lbV + gumL
tg = bmesh.ops.create_uvsphere(bm, u_segments=24, v_segments=12, radius=1.0)
tgV = tg["verts"]
for v in tgV:
    # tongue: tip low behind the lower teeth, dorsum high (shows at the bottom of the opening when the jaw drops)
    fr = max(0.0, -v.co.y)
    p = Vector((v.co.x * .0105 * (1 - .25 * fr * fr), -.0515 + v.co.y * .0165, 1.4805 + v.co.z * .0058 - .0035 * fr * fr)); v.co = Mi @ p
    for s in shp: v[s] = v.co.copy()
    v[dfl][head_g] = 1.0
tgF = list({f for v in tgV for f in v.link_faces})
bm.normal_update()
_tc = Mi @ Vector((0, -.0515, 1.4800))
bad = [f for f in tgF if f.normal.dot(_tc - f.calc_center_median()) > 0]
if bad: bmesh.ops.reverse_faces(bm, faces=bad)
for f in tgF:
    f.smooth = True; f.material_index = 0
    for l in f.loops:
        l[uvl].uv = uv_tongue((Mw @ l.vert.co).y)
        if coll: l[coll] = (0, 0, 0, 0)
# keep teeth/tongue behind the rebuilt lips (ray from the front against the new skin); whole teeth move rigidly
bm.verts.ensure_lookup_table(); bm.faces.ensure_lookup_table()
Pn = [Mw @ v.co for v in bm.verts]
front_tris = []
for f in bm.faces:
    vs = [v.index for v in f.verts]
    if f in lipS or max(vs) < N:
        for k in range(1, len(vs) - 1): front_tris.append((vs[0], vs[k], vs[k + 1]))
bvh2 = BVHTree.FromPolygons(Pn, front_tris)
for grp_ in upT + loT + [tgV, gumU, gumL]:
    need = 0.0; mg = .0035 if grp_ is tgV else .0020          # teeth may sit inside the closed lips' volume

    for v in grp_:
        p = Mw @ v.co; h = bvh2.ray_cast(Vector((p.x, -1.0, p.z)), Vector((0, 1, 0)))
        if h[0] is not None and -.095 < h[0].y < -.050 and p.y < h[0].y + mg: need = max(need, h[0].y + mg - p.y)
    if need > 0:
        for v in grp_:
            p = Mw @ v.co; p.y += need; v.co = Mi @ p
            for s in shp: v[s] = v.co.copy()
        print("PUSHED tooth/tongue back by %.2f mm" % (need * 1000))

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
rimD = {}; SEALED = []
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
    fin = np.zeros((NC, K_OUT, 3))
    for j in range(NC):
        for k in range(1, K_OUT + 1):
            dd = Vector(raw[si, j, k - 1])
            if k == 1: dd = (dd + delta(GV[j][0].index, s)) * .5   # first row: half the outline vertex's own motion
            fin[j, k - 1] = tuple(dd)
    # mouth corners: upper and lower lip meet in a point instead of a vertical cut, so near the corner both lips move
    # towards their common mean motion (full at the corner column, none at 70 % of the half-width; rim rows most)
    fin2 = fin.copy()
    lo_drop = -min((fin[j, K_OUT - 1, 2] for j in range(NC) if side[j] < 0 and abs(XE[j]) < .004), default=0)
    sealed = lo_drop < .0012           # smile / sad / pout: the lips stay closed, no slit of teeth between them
    print("SEAL", KN[s], "lower-lip drop %.2f mm" % (lo_drop * 1000), sealed)
    if sealed: SEALED.append(s)
    for j in range(NC):
        cw = min(max((abs(XE[j]) / XC - .70) / .30, 0), 1); cw = cw * cw * (3 - 2 * cw)
        if sealed: cw = 1.0
        if cw <= 0: continue
        pj = min((jj for jj in range(NC) if side[jj] != side[j]), key=lambda jj: abs(XE[jj] - XE[j]))
        for k in range(K_OUT):
            rw = min(1.0, (k + 1) / 4.0) if not sealed else min(1.0, max(0.0, (k - 3) / 5.0))
            fin2[j, k] = fin[j, k] + cw * rw * ((fin[j, k] + fin[pj, k]) / 2 - fin[j, k])
    if not sealed:
        for j in range(NC):
            if side[j] < 0: continue
            cj = math.sqrt(max(0.0, 1 - (XE[j] / XC) ** 2))
            for k in range(K_OUT):
                fin2[j, k, 2] += .0011 * min(1.0, lo_drop / .0087) * cj * ((k + 1) / K_OUT) ** 1.5
    for j in range(NC):
        for k in range(1, K_OUT + 1):
            dd = Vector(fin2[j, k - 1])
            p = Mw @ GV[j][k][shp[0]]; GV[j][k][shp[s]] = Mi @ (p + dd)
            if k == K_OUT: rimD[(j, s)] = dd
# ---------------------------------------------------------------- 7b. jaw: the lower jaw rotates about the jaw joint
# The Meshy keys open the mouth by stretching the lower lip only (Mouth_A: lip -9 mm, chin -0.4 mm). Each key gets a jaw
# rotation sized from its lower-lip drop; skin below the mouth gets whatever part of that rotation it is not already doing,
# the lower teeth, tongue and the cavity floor follow the jaw, upper teeth and palate stay with the skull.
HJ = Vector((0.0, 0.000, 1.500))
def jaw(p, phi):
    q = p - HJ; c_, s_ = math.cos(phi), math.sin(phi)
    return Vector((p.x, HJ.y + q.y * c_ - q.z * s_, HJ.z + q.y * s_ + q.z * c_)) - p
def sstep(v, a, b):
    t = min(max((v - a) / (b - a), 0), 1); return t * t * (3 - 2 * t)
def jaw_mask(p):
    lo = ZL - .009 - .4 * max(0, abs(p.x) - .02)
    return sstep(p.z, ZL - .001, lo) * sstep(p.z, 1.440, 1.456) * sstep(p.y, .015, -.010)
PHI = {}
for s in moving:
    dz = [delta(i, s).z for i in src_lo if abs(Pw[i].x) < .004]
    drop = max(0.0, -min(dz)) if dz else 0.0
    PHI[s] = .8 * drop / .083
print("JAW angles (deg)", {KN[s]: round(math.degrees(PHI[s]), 2) for s in moving})
def add_shortfall(v, p, s, m):
    J = jaw(p, PHI[s]); L = J.length
    if L < 1e-7 or m <= 0: return
    d_old = (Mw @ v[shp[s]]) - p; Jh = J / L
    pr = min(max(d_old.dot(Jh), 0.0), L)
    v[shp[s]] = Mi @ (p + d_old + (J - Jh * pr) * m)
nj = 0
for i in range(N):
    p = Pw[i]
    if not (1.438 < p.z < ZL and p.y < .016 and abs(p.x) < .09): continue
    m = jaw_mask(p)
    if m <= 0: continue
    nj += 1
    for s in moving: add_shortfall(bm.verts[i], p, s, m)
for j in range(NC):
    for k in range(1, K_OUT + 1):
        v = GV[j][k]; p = Mw @ v[shp[0]]; m = jaw_mask(p)
        for s in moving: add_shortfall(v, p, s, m)
    for s in moving: rimD[(j, s)] = (Mw @ GV[j][K_OUT][shp[s]]) - (Mw @ GV[j][K_OUT][shp[0]])
print("JAW skin vertices", nj)
ring_ids = {v.index for v in cols}
reg = {}
for i in range(N):
    p = Pw[i]
    if not bm.verts[i].link_faces or cidR[i] in reg: continue
    if 1.452 < p.z < ZL - .0004 and abs(p.x) < .045 and p.y < -.03 and not in_footprint(p.x, p.z, .0004):
        reg[cidR[i]] = 1
nbr = defaultdict(set); memA = defaultdict(list)
for i in range(N):
    if cidR[i] in reg: memA[cidR[i]].append(i)
for f in bm.faces:
    vs = [v.index for v in f.verts]
    if max(vs) >= N: continue
    for a_ in range(len(vs)):
        ca, cb = cidR[vs[a_]], cidR[vs[(a_ + 1) % len(vs)]]
        if ca != cb and (ca in reg or cb in reg): nbr[ca].add(cb); nbr[cb].add(ca)
fixed = {cidR[i] for i in ring_ids}
rep_of = {}
for i in range(N): rep_of.setdefault(cidR[i], i)
for s in moving:
    if PHI[s] <= 0: continue
    D = {}
    for c in set(reg) | {n for c in reg for n in nbr[c]}:
        ms_ = memA[c] if c in memA else [rep_of[c]]
        D[c] = sum((delta(i, s) for i in ms_), Vector()) / len(ms_)
    for it in range(10):
        Dn = {}
        for c in reg:
            if c in fixed or not nbr[c]: continue
            avg = sum((D[n] for n in nbr[c]), Vector()) / len(nbr[c])
            w_ = sstep(Pw[rep_of[c]].z, ZL - .0004, ZL - .0030)        # full smoothing below the lower lip, none at its edge
            Dn[c] = D[c] + (avg - D[c]) * .5 * w_
        D.update(Dn)
    for c in reg:
        if c in fixed: continue
        for i in memA[c]: bm.verts[i][shp[s]] = Mi @ (Pw[i] + D[c])
print("SMOOTHED chin deltas, clusters", len(reg))
def lowerness(a):
    t = min(max((.3 - math.sin(a)) / .6, 0), 1); return t * t * (3 - 2 * t)
for j in range(NC):
    Lj = lowerness(cav_a[j])
    p0 = Mw @ GV[j][NR][shp[0]]
    for s in moving:
        D0 = jaw(p0, PHI[s]) * Lj + rimD[(j, s)] * (1 - Lj) * .6          # front ring of the cavity
        for k in range(K_OUT + 1, NROW + 1):
            v = GV[j][k]; p = Mw @ v[shp[0]]
            if k <= K_OUT + K_ROLL: d = rimD[(j, s)]                                  # rolled rim: with the lip
            elif k <= NR: u = (k - K_OUT - K_ROLL) / K_LIN; d = rimD[(j, s)] * (1 - u) + D0 * u   # lining
            else:
                i_ = k - NR
                d = jaw(p, PHI[s]) * Lj + rimD[(j, s)] * (1 - Lj) * .6 * max(0.0, 1 - i_ / 3)
            v[shp[s]] = Mi @ (p + d)
for s in moving:
    p = Mw @ cap[shp[0]]; cap[shp[s]] = Mi @ (p + jaw(p, PHI[s]) * .5)
# keep cavity rings (not the lining) behind the deformed skin + lips at rest
skin_polys = [tuple(v.index for v in f.verts) for f in bm.faces if all(v.index < N for v in f.verts) or f in lipS]
Pk = [Mw @ v[shp[0]] for v in bm.verts]
bt = BVHTree.FromPolygons(Pk, skin_polys); moved = 0
for j in range(NC):
    for k in range(NR + 1, NROW + 1):
        v = GV[j][k]; pw = Mw @ v[shp[0]]
        h = bt.ray_cast(Vector((pw.x, -1.0, pw.z)), Vector((0, 1, 0)))
        if h[0] is None: continue
        yh = h[0].y + .0030
        if pw.y < yh and (h[0].y - pw.y) < .012:
            dy = yh - pw.y; pw.y = yh; v[shp[0]] = Mi @ pw; moved += 1
            v.co = v[shp[0]].copy()
            for s2 in moving: v[shp[s2]] = Mi @ ((Mw @ v[shp[s2]]) + Vector((0, dy, 0)))
print("CLAMP rest", moved)
# closed mouth (rest, smile, sad, pout): no tooth may show between the lips from any usual camera angle. Rays from every
# tooth vertex towards the camera must hit lips/skin/cavity; a tooth that can be seen moves back 0.25 mm at a time.
inner = set(tbV) | set(lbV) | set(tgV)
occ = [tuple(v.index for v in f.verts) for f in bm.faces if not any(v in inner for v in f.verts)]
dirs = []
for yw in (0, 20, -20, 35, -35, 45, -45, 55, -55, 70, -70):
    for pt in (0, 15, -15):
        r_, q_ = math.radians(yw), math.radians(pt)
        dirs.append(Vector((math.sin(r_) * math.cos(q_), -math.cos(r_) * math.cos(q_), math.sin(q_))))   # towards the camera
trees = []
_R = [Mw @ v[shp[0]] for v in bm.verts]
trees.append(BVHTree.FromPolygons(_R, occ))
for s in [s_ for s_ in SEALED if KN[s_].startswith("Mouth_")]:   # shape keys are linear but the lip contact can open part-way: test 1/3, 2/3, full
    _K = [Mw @ v[shp[s]] for v in bm.verts]
    for w_ in (1 / 3, 2 / 3, 1.0): trees.append(BVHTree.FromPolygons([a_ + (b_ - a_) * w_ for a_, b_ in zip(_R, _K)], occ))
def seen(vs_):
    """number of (vertex, direction, pose) rays from the tooth that reach the camera unobstructed; single rays slipping
    through a shared mesh edge are ignored, a real slit between the lips lets dozens through"""
    n = 0; ex = None
    for v in vs_:
        p = Mw @ v.co
        for d in dirs:
            for t_ in trees:
                if t_.ray_cast(p + d * 2e-5, d, .5)[0] is None: n += 1; ex = ex or (tuple(round(c, 4) for c in p), tuple(round(c, 2) for c in d), trees.index(t_))
    return n, ex
for grp_ in upT + loT:
    n_ = 0
    while n_ < 12:
        cnt, ex = seen(grp_)
        if n_ == 0 and cnt: print("  tooth rays escaping:", cnt, "e.g.", ex)
        if cnt < 6: break
        n_ += 1
        for v in grp_:
            p = Mw @ v.co; p.y += .00025; v.co = Mi @ p
            for s in shp: v[s] = v.co.copy()
    if n_: print("HIDDEN tooth behind closed lips: moved back %.2f mm%s" % (n_ * .25, "" if n_ < 12 else " (still visible!)"))
# lower teeth rotate with the jaw, the tongue a little less
for s in moving:
    for vs_, f in ((lbV, 1.0), (tgV, .85)):
        for v in vs_:
            p = Mw @ v[shp[0]]; v[shp[s]] = Mi @ (p + jaw(p, PHI[s] * f))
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
# R7.6 experiment A: corrective for the upper-lip wedge in the open-mouth keys. The wedge (outer lip rows in front of the skin line) is only
# 2-3 mm tall and sticks 4-6 mm out of the skin line, which reads as a horizontal shelf at 90 degrees once the jaw drops. In the key (not in
# Basis) the part of the wedge that is in front of the skin line is curled: pulled back by CURL_Y and down by CURL_Z of its excess.
A_CURL = float(os.environ.get("A_CURL", "0"))
if A_CURL > 0:
    SKIN_Y = -.0800; nchg = 0
    for ki in [KN.index(k_) for k_ in os.environ.get("A_CURL_KEYS", "Mouth_A").split(",")]:
        for v in bm.verts:
            if v.index < N: continue
            p0 = Mw @ v[shp[0]]
            if not (p0.z >= ZL - .0008 and p0.y < -.0790 and abs(p0.x) < XC + .0005): continue
            pk = Mw @ v[shp[ki]]; e = max(0.0, SKIN_Y - pk.y)
            if e <= 0: continue
            d = Vector((0, A_CURL * .65 * e, -A_CURL * .35 * e))
            v[shp[ki]] = v[shp[ki]] + Mi3 @ d; nchg += 1
    print("A_CURL applied to", nchg, "vertex-key pairs")
# n-gons (grid-fill leftovers) are triangulated here: a concave n-gon is split by the importer's fan triangulation into
# triangles that can face backwards and vanish under back-face culling (visible as see-through triangles on the cheek)
_ng = [f for f in bm.faces if len(f.verts) > 3]
bmesh.ops.triangulate(bm, faces=_ng, quad_method='BEAUTY', ngon_method='BEAUTY')
print("TRIANGULATED faces", len(_ng))
bm.to_mesh(me); bm.free(); me.update()
print("FINAL verts", len(me.vertices), "faces", len(me.polygons), "keys", len(me.shape_keys.key_blocks))
bpy.ops.object.select_all(action="DESELECT")
for o in bpy.context.scene.objects: o.select_set(True)
bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={"ARMATURE", "MESH"}, use_mesh_modifiers=False,
    mesh_smooth_type="FACE", use_tspace=True, add_leaf_bones=False, bake_anim=False, path_mode="STRIP")
