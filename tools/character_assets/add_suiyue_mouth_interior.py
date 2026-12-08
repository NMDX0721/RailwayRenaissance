"""SUPERSEDED (2026-12-08) by rebuild_suiyue_mouth.py, which rebuilds the lips and the mouth as one closed surface.
Kept for history; running it on the current FBX would not work.

Add solid mouth interior to Suiyue_Body: dark cavity (inward-facing ellipsoid), upper/lower tooth rows, tongue.
All new faces use material slot 0 and UVs into a small patch of the body albedo that no other island uses (painted by
paint_suiyue_mouth_interior_patch.py), weighted 100% to mixamorig:Head, zero shape-key deltas.
Run: blender -b --factory-startup -P add_suiyue_mouth_interior.py -- <in.fbx> <out.fbx>"""
import sys, math
import bpy, bmesh
from mathutils import Vector
src, out = sys.argv[sys.argv.index("--") + 1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src, use_anim=False)
body = bpy.data.objects["Suiyue_Body"]; arm = bpy.data.objects["Armature"]
TEX = 4096.0
N_BODY_BASE = 220956   # body vertex count after the old shell is deleted, before the interior is appended
if len(body.data.vertices) > N_BODY_BASE:
    bpy.context.view_layer.objects.active = body
    bpy.ops.object.select_all(action="DESELECT"); body.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="DESELECT"); bpy.ops.object.mode_set(mode="OBJECT")
    for i in range(N_BODY_BASE, len(body.data.vertices)): body.data.vertices[i].select = True
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.delete(type="VERT"); bpy.ops.object.mode_set(mode="OBJECT")
    print("REMOVED previous interior, body verts now", len(body.data.vertices))
# old interior was a thin shell just behind the lips (dark-red UV island ~x2700-2900,y3190-3330 of 4096): remove it
import numpy as _np
_me = body.data; _uv = _me.uv_layers.active.data; _M = body.matrix_world; _del = []
for p in _me.polygons:
    u = _np.mean([_uv[l].uv[:] for l in p.loop_indices], 0) * TEX; yi = TEX - u[1]
    if 2700 <= u[0] <= 2900 and 3190 <= yi <= 3330:
        c = _np.mean([(_M @ _me.vertices[v].co)[:] for v in p.vertices], 0)
        if abs(c[0]) < .035 and 1.465 < c[2] < 1.5 and c[1] < 0.0: _del.append(p.index)
print("DELETE shell faces", len(_del))
bpy.context.view_layer.objects.active = body
bpy.ops.object.select_all(action="DESELECT"); body.select_set(True)
bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="DESELECT"); bpy.ops.object.mode_set(mode="OBJECT")
for i in _del: _me.polygons[i].select = True
bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.delete(type="FACE"); bpy.ops.object.mode_set(mode="OBJECT")
# inner-lip sheet just behind the lip front: in A/I/E it swings in front of the teeth as a pink dome -> delete its faces (loose verts kept so the vertex count stays N_BODY_BASE)
_me = body.data; _uv = _me.uv_layers.active.data; _M = body.matrix_world; _fl = []
for p in _me.polygons:
    u = _np.mean([_uv[l].uv[:] for l in p.loop_indices], 0) * TEX
    if 2650 <= u[0] <= 2900 and 1100 <= u[1] <= 1400:
        c = _np.mean([(_M @ _me.vertices[v].co)[:] for v in p.vertices], 0)
        if abs(c[0]) < .03 and 1.475 < c[2] < 1.495 and c[1] < 0.0 and c[1] > -0.0835: _fl.append(p.index)
print("DELETE inner-lip sheet faces", len(_fl))
bpy.ops.object.select_all(action="DESELECT"); body.select_set(True)
bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="DESELECT"); bpy.ops.object.mode_set(mode="OBJECT")
for i in _fl: _me.polygons[i].select = True
bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.delete(type="ONLY_FACE"); bpy.ops.object.mode_set(mode="OBJECT")
def uv(px, py): return (px / TEX, 1 - py / TEX)
UV_GUM = uv(1310, 192)
def uv_cavity(y): t = min(max((y + 0.072) / 0.042, 0), 1); return uv(1274, 162 + 60 * t)
def uv_tooth(t, x=0.0): return uv(1294 + 8.5 * max(-1, min(1, x / .0100)), 162 + 60 * min(max(t, 0), 1))
def uv_tongue(y):  # y in world: back (-0.045) dark -> front (-0.075) pink
    t = min(max((y + 0.038) / -0.030, 0), 1); return uv(1322, 162 + 60 * t)
bm = bmesh.new(); uvl = bm.loops.layers.uv.new(body.data.uv_layers.active.name)
def orient(faces, ref_fn, inward):
    """make face normals point away from (inward=False) or toward (inward=True) ref_fn(face centre) so back-face culling is safe"""
    bad = []
    for f in faces:
        c = f.calc_center_median(); d = ref_fn(c) - c
        if (f.normal.dot(d) > 0) != inward: bad.append(f)
    if bad: bmesh.ops.reverse_faces(bm, faces=bad)
def finish(faces, uvfun, ref=None, inward=False, smooth=True):
    bm.normal_update()
    if ref: orient(faces, ref, inward)
    for f in faces:
        f.smooth = smooth; f.material_index = 0
        for l in f.loops: l[uvl].uv = uvfun(l.vert.co)
def ellipsoid(c, r, seg=24, ring=12, flat_front=None):
    vs = []
    res = bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=ring, radius=1.0)
    verts = res["verts"]
    for v in verts: v.co = Vector((c[0] + v.co.x * r[0], c[1] + v.co.y * r[1], c[2] + v.co.z * r[2]))
    faces = list({f for v in verts for f in v.link_faces})
    return faces
def strip(zt, zb, xr, y0, curve, th, n=16):
    secs = []
    for i in range(n + 1):
        t = -1 + 2 * i / n; x = t * xr; y = y0 + curve * t * t
        secs.append([bm.verts.new((x, y, zt)), bm.verts.new((x, y, zb)), bm.verts.new((x, y + th, zb)), bm.verts.new((x, y + th, zt))])
    fs = []
    for a, b in zip(secs[:-1], secs[1:]):
        for k in range(4): fs.append(bm.faces.new((a[k], a[(k + 1) % 4], b[(k + 1) % 4], b[k])))
    fs.append(bm.faces.new(secs[0][::-1])); fs.append(bm.faces.new(secs[-1]))
    return fs
# cavity (faces inward): elliptical tube from the lips backwards, rounded end
from mathutils.bvhtree import BVHTree
_bvh = BVHTree.FromObject(body, bpy.context.evaluated_depsgraph_get())
def behind_skin(x, y, z, margin=.0060):
    """push a point behind the first skin surface hit when looking from the front (+y) so nothing pokes through the face"""
    h = _bvh.ray_cast(Vector((x, -1.0, z)), Vector((0, 1, 0)))
    return y if h[0] is None else max(y, h[0].y + margin)
def cavity(cz=1.4868, rx=.0182, rz=.0078, yf=-.069, yb=-.030, seg=28, rings=14):
    rv = []
    for i in range(rings + 1):
        t = i / rings; y = yf + (yb - yf) * t
        k = 1.0 if t < .45 else math.cos((t - .45) / .55 * math.pi / 2)
        row = []
        for j in range(seg):
            a = 2 * math.pi * j / seg; x = rx * (1 + .30 * max(0, 1 - t / .35)) * k * math.cos(a); z = cz + rz * k * math.sin(a)
            yy = y if t > 0 else yf + .0060 * min((abs(x) / rx) ** 2, 1.0)  # rim: retreat at the corners (skin is shallower there)
            row.append(bm.verts.new((x, behind_skin(x, yy, z), z)))
        rv.append(row)
    fs = []
    for i in range(rings):
        for j in range(seg): fs.append(bm.faces.new((rv[i][j], rv[i][(j + 1) % seg], rv[i + 1][(j + 1) % seg], rv[i + 1][j])))
    cap = bm.verts.new((0, yb, cz))
    for j in range(seg): fs.append(bm.faces.new((rv[-1][j], rv[-1][(j + 1) % seg], cap)))
    return fs
cav = cavity(); N_CAV = len(bm.verts); finish(cav, lambda co: uv_cavity(co.y), ref=lambda c: Vector((0, c.y, 1.4855)), inward=True)
# teeth (anime style): one smooth upper tooth band, no individual teeth, no lower row, no gums
def band(xr=.0092, zt=1.4888, y0=-0.0605, curve=.0120, th=.0016, n=72):
    """upper tooth arch: six touching teeth (central incisors longest, laterals, canines) with softly scalloped lower edges and an arch that curves back"""
    def tooth_h(x):
        ax = abs(x)
        if ax < .0034: return .0034, .0017, 0.0               # centre, half-width
        if ax < .0068: return .0032, .0017, .0034
        return .0030, .0012, .0068
    secs = []
    for i in range(n + 1):
        x = -xr + 2 * xr * i / n; y = y0 + curve * (x / xr) ** 2
        h, hw, off = tooth_h(x)
        c = math.copysign(off + hw, x) if off else math.copysign(hw, x) if x != 0 else 0
        zb = zt - h + .00035 * min(abs((abs(x) - (off + hw)) / hw), 1.4) ** 3
        zb = max(zb, zt - h - .0001)
        secs.append([bm.verts.new((x, y, zt)), bm.verts.new((x, y, zb)), bm.verts.new((x, y + th, zb)), bm.verts.new((x, y + th, zt))])
    fs = []
    for a_, b_ in zip(secs[:-1], secs[1:]):
        for k in range(4): fs.append(bm.faces.new((a_[k], a_[(k + 1) % 4], b_[(k + 1) % 4], b_[k])))
    fs.append(bm.faces.new(secs[0][::-1])); fs.append(bm.faces.new(secs[-1]))
    return fs
def lower_band(xr=.0085, zb=1.4778, y0=-0.0598, curve=.0100, th=.0015, n=56):
    """simplified lower tooth arch (shorter, lightly scalloped top edge, flat bottom hidden behind the lower lip)"""
    def hh(x):
        ax = abs(x)
        return (.0026, .0016, 0.0) if ax < .0032 else ((.0024, .0016, .0032) if ax < .0064 else (.0022, .0011, .0064))
    secs = []
    for i in range(n + 1):
        x = -xr + 2 * xr * i / n; y = y0 + curve * (x / xr) ** 2
        h, hw, off = hh(x)
        zt = zb + h - .0003 * min(abs((abs(x) - (off + hw)) / hw), 1.4) ** 3
        secs.append([bm.verts.new((x, y, zt)), bm.verts.new((x, y, zb)), bm.verts.new((x, y + th, zb)), bm.verts.new((x, y + th, zt))])
    fs = []
    for a_, b_ in zip(secs[:-1], secs[1:]):
        for k in range(4): fs.append(bm.faces.new((a_[k], a_[(k + 1) % 4], b_[(k + 1) % 4], b_[k])))
    fs.append(bm.faces.new(secs[0][::-1])); fs.append(bm.faces.new(secs[-1]))
    return fs
lb = lower_band(); N_LB = len(bm.verts); finish(lb, lambda co: uv_tooth((co.z - 1.4778) / .0026, co.x * 1.17), ref=lambda c: Vector((c.x, c.y + .0008, 1.4791)), smooth=False)
tb = band(); N_TB = len(bm.verts); finish(tb, lambda co: uv_tooth((1.4888 - co.z) / .0038, co.x * 1.087), ref=lambda c: Vector((c.x, c.y + .0008, 1.4869)), smooth=False)
# tongue (with a shallow centre groove on top)
tg = ellipsoid((0, -0.048, 1.4780), (0.0112, 0.0138, 0.0042), 24, 12)
for f in tg:
    for v in f.verts:
        if v.co.z > 1.4816 and not getattr(v, "_g", False): pass  # no centre groove: tongue is one continuous rounded surface
finish(tg, lambda co: uv_tongue(co.y), ref=lambda c: Vector((0, -0.048, 1.4816)))
for v in bm.verts: v.co.y = behind_skin(v.co.x, v.co.y, v.co.z, .0045 + .0075 * min(max((1.482 - v.co.z) / .004, 0), 1))
inv = body.matrix_world.inverted()
for v in bm.verts: v.co = inv @ v.co
me = bpy.data.meshes.new("MouthInterior"); bm.to_mesh(me); bm.free()
ob = bpy.data.objects.new("MouthInterior", me); bpy.context.scene.collection.objects.link(ob)
ob.data.materials.append(body.data.materials[0])
vg = ob.vertex_groups.new(name="mixamorig:Head"); vg.add(list(range(len(me.vertices))), 1.0, "REPLACE")
ob.matrix_world = body.matrix_world.copy()   # same space as the body so join keeps the vertices where they were built
n0 = len(body.data.vertices)
bpy.ops.object.select_all(action="DESELECT"); ob.select_set(True); body.select_set(True)
bpy.context.view_layer.objects.active = body
bpy.ops.object.join()
print("JOINED verts", n0, "->", len(body.data.vertices), "shapekeys", len(body.data.shape_keys.key_blocks))
# front rings of the cavity follow the lips: copy the Mouth_* shape-key deltas of the nearest lip skin vertex (weight 1 at the rim, 0 from ring 6 on)
from mathutils.kdtree import KDTree
_me = body.data; _kb = _me.shape_keys.key_blocks; _basis = _kb[0]
_kd = KDTree(N_BODY_BASE); _ok = []
for i in range(N_BODY_BASE):
    c = body.matrix_world @ _basis.data[i].co
    if abs(c.x) < .035 and abs(c.y + .075) < .03 and 1.465 < c.z < 1.51: _ok.append(i)
_kd = KDTree(len(_ok))
for n, i in enumerate(_ok): _kd.insert(_basis.data[i].co, n)
_kd.balance()
_SEG = 28
import math as _m
for r in range(6):
    w = (1.0 - r / 6.0) * .85
    for j in range(_SEG):
        vi = N_BODY_BASE + r * _SEG + j
        hits = _kd.find_n(_basis.data[vi].co, 14)
        for kbk in _kb[1:]:
            if not kbk.name.startswith("Mouth_"): continue
            acc = Vector((0, 0, 0)); ws = 0.0
            for co, n, d in hits:
                g = _m.exp(-(d / .004) ** 2) + 1e-6; src = _ok[n]
                acc += (kbk.data[src].co - _basis.data[src].co) * g; ws += g
            kbk.data[vi].co = _basis.data[vi].co + acc / ws * w

# per-pose clamp: keep every cavity vertex behind the DEFORMED skin (rays against body deformed by that key)
import numpy as _np2
from mathutils.bvhtree import BVHTree as _BT
_Mw = body.matrix_world; _Mi = _Mw.inverted(); _n0 = N_BODY_BASE
_polys = [tuple(p.vertices) for p in _me.polygons if max(p.vertices) < _n0]
_ring_n = 14 * 28 + 28 + 1
_cav = range(_n0, _n0 + _ring_n)
for kbk in _kb[1:]:
    if not kbk.name.startswith("Mouth_"): continue
    _bt = _BT.FromPolygons([_Mw @ kbk.data[i].co for i in range(_n0)], _polys)
    _moved = 0
    for vi in _cav:
        pw = _Mw @ kbk.data[vi].co
        h = _bt.ray_cast(Vector((pw.x, -1.0, pw.z)), Vector((0, 1, 0)))
        if h[0] is None: continue
        yh = h[0].y + .0045 + .0075 * min(max((1.482 - pw.z) / .004, 0), 1)
        if pw.y < yh and (h[0].y - pw.y) < .012:
            pw.y = yh; kbk.data[vi].co = _Mi @ pw; _moved += 1
    print("CLAMP", kbk.name, _moved)

# jaw follow: lower teeth move with the lower lip, tongue follows at 60 %
_lw = [i for i in _ok if (lambda c: abs(c.x) < .004 and abs(c.y + .0835) < .004 and 1.4775 < c.z < 1.4860)(_Mw @ _basis.data[i].co)]
print("JAW ref verts", len(_lw))
for kbk in _kb[1:]:
    if not kbk.name.startswith("Mouth_") or not _lw: continue
    dj = sum(((kbk.data[i].co - _basis.data[i].co) for i in _lw), Vector()) / len(_lw)
    for lo, hi, f in ((_n0 + N_CAV, _n0 + N_LB, 1.0), (_n0 + N_TB, len(_me.vertices), .6)):
        for vi in range(lo, hi): kbk.data[vi].co = _basis.data[vi].co + dj * f
print("RIM FOLLOW ok verts", len(_ok))
bpy.ops.object.select_all(action="DESELECT")
for o in bpy.context.scene.objects: o.select_set(True)
bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={"ARMATURE", "MESH"}, use_mesh_modifiers=False,
    mesh_smooth_type="FACE", use_tspace=True, add_leaf_bones=False, bake_anim=False, path_mode="STRIP")
