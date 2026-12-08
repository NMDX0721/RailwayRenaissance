"""Add solid mouth interior to Suiyue_Body: dark cavity (inward-facing ellipsoid), upper/lower tooth rows, tongue.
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
def uv(px, py): return (px / TEX, 1 - py / TEX)
UV_GUM = uv(1310, 192)
def uv_cavity(y): t = min(max((y + 0.072) / 0.042, 0), 1); return uv(1274, 162 + 60 * t)
def uv_tooth(t): return uv(1294, 162 + 60 * min(max(t, 0), 1))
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
def finish(faces, uvfun, ref=None, inward=False):
    bm.normal_update()
    if ref: orient(faces, ref, inward)
    for f in faces:
        f.smooth = True; f.material_index = 0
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
def cavity(cz=1.4855, rx=.0205, rz=.0095, yf=-.072, yb=-.030, seg=28, rings=14):
    rv = []
    for i in range(rings + 1):
        t = i / rings; y = yf + (yb - yf) * t
        k = 1.0 if t < .45 else math.cos((t - .45) / .55 * math.pi / 2)
        row = []
        for j in range(seg):
            a = 2 * math.pi * j / seg; x = rx * k * math.cos(a); z = cz + rz * k * math.sin(a)
            yy = y if t > 0 else yf + .0060 * min((abs(x) / rx) ** 2, 1.0)  # rim: retreat at the corners (skin is shallower there)
            row.append(bm.verts.new((x, behind_skin(x, yy, z), z)))
        rv.append(row)
    fs = []
    for i in range(rings):
        for j in range(seg): fs.append(bm.faces.new((rv[i][j], rv[i][(j + 1) % seg], rv[i + 1][(j + 1) % seg], rv[i + 1][j])))
    cap = bm.verts.new((0, yb, cz))
    for j in range(seg): fs.append(bm.faces.new((rv[-1][j], rv[-1][(j + 1) % seg], cap)))
    return fs
cav = cavity(); finish(cav, lambda co: uv_cavity(co.y), ref=lambda c: Vector((0, c.y, 1.4855)), inward=True)
# teeth: individual rounded teeth along a curved arch, gum strips above/below them
def tooth(cx, zc, hx, hz, ht, top):
    res = bmesh.ops.create_uvsphere(bm, u_segments=12, v_segments=7, radius=1.0)
    ycv = lambda x: -0.0600 + 0.0080 * min((x / .0105) ** 2, 1.5)
    sq = lambda c: math.copysign(abs(c) ** .55, c)       # squarer than a sphere: rounded-box tooth
    for v in res["verts"]:
        x = cx + sq(v.co.x) * hx; v.co = Vector((x, ycv(x) + sq(v.co.y) * ht, zc + sq(v.co.z) * hz))
    fs = list({f for v in res["verts"] for f in v.link_faces})
    zt, zb = zc + hz, zc - hz
    uvf = (lambda co: uv_tooth((zt - co.z) / (2 * hz))) if top else (lambda co: uv_tooth((co.z - zb) / (2 * hz)))
    finish(fs, uvf, ref=lambda c, cx=cx, zc=zc, ycv=ycv: Vector((cx, ycv(cx), zc)))
for i in range(-3, 3):
    cx = (i + .5) * .0034; m = abs(i + .5)
    hx = .00170 if m < 1 else (.00165 if m < 2 else .00150)
    hz = .0016 if m < 1 else (.0014 if m < 2 else .0013)
    tooth(cx, 1.4848 - (.0002 if m > 2 else 0), hx, hz, .0011, True)
    tooth(cx * .93, 1.4801, .00155 if m < 2 else .0014, .0011, .0009, False)
gu = strip(1.4896, 1.4860, 0.0098, -0.0605, 0.0080, 0.0018); finish(gu, lambda co: UV_GUM, ref=lambda c: Vector((c.x, c.y + .0009, 1.4884)))
gl = strip(1.4790, 1.4768, 0.0094, -0.0600, 0.0076, 0.0018); finish(gl, lambda co: UV_GUM, ref=lambda c: Vector((c.x, c.y + .0009, 1.4779)))
# tongue (with a shallow centre groove on top)
tg = ellipsoid((0, -0.050, 1.4795), (0.0120, 0.0150, 0.0040), 24, 12)
for f in tg:
    for v in f.verts:
        if v.co.z > 1.4795 and not getattr(v, "_g", False): v.co.z -= .0007 * math.exp(-(v.co.x / .0022) ** 2)
finish(tg, lambda co: uv_tongue(co.y), ref=lambda c: Vector((0, -0.050, 1.4795)))
for v in bm.verts: v.co.y = behind_skin(v.co.x, v.co.y, v.co.z, .0045)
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
bpy.ops.object.select_all(action="DESELECT")
for o in bpy.context.scene.objects: o.select_set(True)
bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={"ARMATURE", "MESH"}, use_mesh_modifiers=False,
    mesh_smooth_type="FACE", use_tspace=True, add_leaf_bones=False, bake_anim=False, path_mode="STRIP")
