# R8-T1 runtime assembly. usage: blender -b --factory-startup -P t1_runtime.py -- r8A3.blend teeth_master.blend out_runtime.blend
# Builds the experimental runtime scene: Armature + Suiyue_Body (old teeth faces removed) + Suiyue_Hair + 4 new skinned meshes
#   Suiyue_Teeth_Upper / Suiyue_Teeth_Lower / Suiyue_Gum_Upper / Suiyue_Gum_Lower   (all weight 1.0 to mixamorig:Head)
# Lower teeth/gum carry shape keys that replay the rigid jaw motion fitted from the old teeth's Mouth_* keys (no new bones).
import bpy, bmesh, sys, os, math, numpy as np
from mathutils import Vector, Matrix
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
a = sys.argv[sys.argv.index("--") + 1:]; SRC, MASTER, OUT = a[0], a[1], a[2]
bpy.ops.wm.open_mainfile(filepath=SRC)
body = bpy.data.objects["Suiyue_Body"]; arm = bpy.data.objects["Armature"]; me = body.data; n = len(me.vertices)
M = np.array(body.matrix_world); Mw = M[:3, :3]; off = M[:3, 3]; Mwi = np.linalg.inv(Mw)
def to_local(Vw): return (Vw - off) @ Mwi.T      # new meshes are authored in character world metres; Body object matrix (FBX-imported, rotated) needs local coords
kb = me.shape_keys.key_blocks
def key_pos(k):
    v = np.zeros(n * 3); kb[k].data.foreach_get('co', v); return v.reshape(-1, 3) @ Mw.T + off
# ---- classify old teeth by UV block (same rule as r8_A.py)
bm = bmesh.new(); bm.from_mesh(me); uvl = bm.loops.layers.uv.active
tface = []
for f in bm.faces:
    u = f.loops[0][uvl].uv; px, py = u.x * 4096, (1 - u.y) * 4096
    if 1284 <= px < 1304 and 160 <= py <= 224: tface.append(f)
tv = sorted({v.index for f in tface for v in f.verts})
B0 = key_pos('Basis'); zt = B0[tv][:, 2]; lower = np.array(tv)[zt < 1.4843]; upper = np.array(tv)[zt >= 1.4843]
print("old teeth verts", len(tv), "upper", len(upper), "lower", len(lower))
def fit(idx, k):
    P = B0[idx]; Q = key_pos(k)[idx]; pc = P.mean(0); qc = Q.mean(0)
    H = (P - pc).T @ (Q - qc); U, S, Vt = np.linalg.svd(H); R = Vt.T @ U.T
    if np.linalg.det(R) < 0: Vt[-1] *= -1; R = Vt.T @ U.T
    res = Q - ((P - pc) @ R.T + qc)
    ang = math.degrees(math.acos(np.clip((np.trace(R) - 1) / 2, -1, 1)))
    return R, pc, qc, float(np.abs(res).max() * 1e3), ang
MOUTH = [k for k in kb.keys() if k.startswith("Mouth_")]
rigid = {}
for k in MOUTH:
    for nm, idx in (("L", lower), ("U", upper)):
        R, pc, qc, res, ang = fit(idx, k); rigid[(k, nm)] = (R, pc, qc)
        print(f"RIGID {k} {nm}: angle {ang:.3f} deg, centroid move {(qc-pc)*1e3}, residual max {res:.4f} mm")
# ---- remove old teeth faces from the experimental Body copy (R7.2/Preview.1a untouched: this is a separate blend session)
bmesh.ops.delete(bm, geom=tface, context='FACES'); bm.to_mesh(me); bm.free(); me.update()
print("body verts after removing old teeth", len(me.vertices))
from mathutils.bvhtree import BVHTree
_Vb = key_pos('Basis')
SKIN = BVHTree.FromPolygons([tuple(v) for v in _Vb], [tuple(p.vertices) for p in me.polygons])
def skinfit(V, margin, F=None, smooth_iters=4):
    """lower arch only: keep every vertex behind the first outer skin surface seen from the front at rest (lip / chin sulcus of the A3 face).
    Clamp, then relax only the moved vertices (Laplacian on mesh neighbours) and clamp again, so the gum does not get torn ripples."""
    V = V.copy(); moved = np.zeros(len(V), bool)
    nb = None
    if F is not None:
        nb = [set() for _ in range(len(V))]
        for f in F:
            for i in range(len(f)): nb[f[i]].add(f[(i + 1) % len(f)]); nb[f[i]].add(f[i - 1])
    def clamp():
        cnt = 0
        for i, p in enumerate(V):
            h = SKIN.ray_cast(Vector((p[0], -0.4, p[2])), Vector((0, 1, 0)))
            if h[0] is not None and h[0].y + margin > p[1]: V[i, 1] = h[0].y + margin; moved[i] = True; cnt += 1
        return cnt
    n = clamp()
    if nb is not None and n:
        grow = moved.copy()
        for _ in range(3):
            for i in np.where(grow)[0]:
                for j in nb[i]: grow[j] = True
        idx = np.where(grow)[0]
        for _ in range(smooth_iters):
            W = V.copy()
            for i in idx: W[i] = 0.5 * V[i] + 0.5 * np.mean([V[j] for j in nb[i]], axis=0)
            V = W; clamp()
    print("SKINFIT moved", n, "of", len(V)); return V
# Preview.1a vertex-colour fix: default-white corners on the perioral patch (R=faceMask,G=hairMask in RRAnimeToon) -> skin value (0,0,0,1)
_ca = me.color_attributes["Color"]; _nfix = 0
for l in me.loops:
    c = _ca.data[l.index].color
    if c[0] > .99 and c[1] > .99 and c[2] > .99: _ca.data[l.index].color = (0.0, 0.0, 0.0, 1.0); _nfix += 1
me.update(); print("body white corners recoloured", _nfix)
# ---- import master teeth
with bpy.data.libraries.load(MASTER) as (src, dst):
    dst.objects = [o for o in src.objects]
uvname = me.uv_layers.active.name; cname = me.color_attributes.active_color.name if me.color_attributes.active_color else "Color"
masters = [o for o in dst.objects if o]
for o in masters: bpy.context.scene.collection.objects.link(o)
bpy.context.view_layer.update()
import t2_conform
def world_mesh(objs, name, tile_fn, fitm=None, post=None):
    V = []; F = []; UV = []; base = 0; global ROOT; ROOT = []
    for i, o in enumerate(objs):
        mw = np.array(o.matrix_world); vs = np.array([v.co[:] for v in o.data.vertices]); vs = (vs @ mw[:3, :3].T) + mw[:3, 3]
        uvl_ = o.data.uv_layers["UVMap"].data
        for p in o.data.polygons:
            F.append([base + vi for vi in p.vertices]); UV.append([tile_fn(i, uvl_[li].uv) for li in p.loop_indices])
        ROOT.append(np.array([v.co.z < ROOTZ for v in o.data.vertices]))   # root stub + neck below the gum margin (tooth-local z<0.45 mm; margin is >=0.45 mm)
        V.append(vs); base += len(vs)
    V = np.concatenate(V)
    if fitm is not None: V = skinfit(V, fitm, F)
    if post is not None: V = post(V, F)
    m = bpy.data.meshes.new(name); m.from_pydata([tuple(v) for v in to_local(V)], [], [tuple(f) for f in F]); m.update()
    uv = m.uv_layers.new(name=uvname); li = 0
    for f, fu in zip(F, UV):
        for q in range(len(f)): uv.data[li].uv = fu[q]; li += 1
    # T2.2: fix the triangulation of the runtime mesh (non-planar quads were split differently by the checks, the renderer and the engine -> needle specks). The master stays quad.
    import bmesh
    bm = bmesh.new(); bm.from_mesh(m); bmesh.ops.triangulate(bm, faces=bm.faces[:], quad_method='BEAUTY', ngon_method='BEAUTY'); bm.to_mesh(m); bm.free()
    F[:] = [tuple(p.vertices) for p in m.polygons]
    for p in m.polygons: p.use_smooth = True
    ca = m.color_attributes.new(cname, "BYTE_COLOR", "CORNER")
    for d in ca.data: d.color = (0.0, 1.0, 0.0, 1.0)      # explicit teeth/gum mask (R=faceMask 0, G=hairMask 1); material neutralises the hair features
    return m, V
def tile_teeth(i, uv): c, r = i % 8, i // 8; return ((c + uv[0]) / 8.0, (r + uv[1]) / 4.0)
def tile_gum_u(i, uv): return (uv[0], 0.5 * uv[1])         # upper gum: lower half of... see below
def tile_gum_l(i, uv): return (uv[0], 0.5 + 0.5 * uv[1])
def mk_obj(name, m, mat):
    ob = body.copy(); ob.name = name; ob.data = m; ob.animation_data_clear()
    for md in list(ob.modifiers):
        if md.type != 'ARMATURE': ob.modifiers.remove(md)
    ob.vertex_groups.clear()
    g = ob.vertex_groups.new(name="mixamorig:Head"); g.add(list(range(len(m.vertices))), 1.0, 'REPLACE')
    if not any(md.type == 'ARMATURE' for md in ob.modifiers):
        md = ob.modifiers.new("Armature", 'ARMATURE'); md.object = arm
    m.materials.clear(); m.materials.append(bpy.data.materials.get(mat) or bpy.data.materials.new(mat))
    bpy.context.scene.collection.objects.link(ob)
    return ob
def add_keys(ob, V, jaw):
    ob.shape_key_add(name="Basis")
    for k in MOUTH:
        R, pc, qc = rigid[(k, jaw)]
        sk = ob.shape_key_add(name=k, from_mix=False); sk.value = 0.0
        newp = (V - pc) @ R.T + qc
        for i, p in enumerate(to_local(newp)): sk.data[i].co = tuple(p)
res = {}
for jaw, jn in (("U", "Upper"), ("L", "Lower")):
    teeth = sorted([o for o in masters if o.name.startswith("Tooth_") and ((o.name[6] in "12") == (jaw == "U"))], key=lambda o: (o.name[6:7], o.name[7:]))
    order = sorted(teeth, key=lambda o: (int(o.name[6]), int(o.name[7:])))
    gm = [o for o in masters if o.name == f"Gum_{jn}"][0]
    FITM = 0.00015 if jaw == "L" else None
    ROOTZ = 0.0002 if jaw == "U" else 0.00045
    mg0, Vg0 = world_mesh([gm], f"Suiyue_Gum_{jn}_pre", tile_gum_u if jaw == "U" else tile_gum_l, FITM)
    Fg = [tuple(p.vertices) for p in mg0.polygons]
    mt, Vt = world_mesh(order, f"Suiyue_Teeth_{jn}", tile_teeth if jaw == "U" else (lambda i, uv: tile_teeth(i + 14, uv)), FITM)
    ROOT_T = list(ROOT); Ft = [tuple(p.vertices) for p in mt.polygons]
    Vg = t2_conform.gum_cover(Vg0, Fg, Vt, Ft, label=jn)                 # gum margin follows each real crown section
    Vt = t2_conform.conform(Vt, Ft, Vg, Fg, np.concatenate(ROOT_T), label=jn)   # hidden neck / root stub kept inside the gum
    Vg = t2_conform.cover_spurs(Vt, Ft, Vg, Fg, label=jn)                 # T2.2: crown spurs at the gum edge (labial and tongue side)
    Vt = t2_conform.despeckle(Vt, Ft, Vg, Fg, label=jn)                   # T2.2: last needle-point specks (view based)
    ROOT_T = None
    for m_, V_ in ((mt, Vt), (mg0, Vg)):
        for v, p in zip(m_.vertices, to_local(V_)): v.co = tuple(p)
    mg = mg0; mg.name = f"Suiyue_Gum_{jn}"; mt.update(); mg.update()
    ot = mk_obj(f"Suiyue_Teeth_{jn}", mt, "Suiyue_Teeth_T1")   # one 2048 gum atlas: upper gum v 0..0.5, lower gum v 0.5..1
    og = mk_obj(f"Suiyue_Gum_{jn}", mg, "Suiyue_Gum_T1")
    if jaw == "L":
        add_keys(ot, Vt, "L"); add_keys(og, Vg, "L")
    # upper arch: rigid fits are identity for every Mouth_* key (verified above) -> no blend shapes needed
    res[jn] = (len(mt.polygons), sum(len(p.vertices) - 2 for p in mt.polygons), sum(len(p.vertices) - 2 for p in mg.polygons))
for o in masters: bpy.data.objects.remove(o)
print("RUNTIME tris (teeth faces, teeth tris, gum tris):", res)
bpy.ops.wm.save_as_mainfile(filepath=OUT)
