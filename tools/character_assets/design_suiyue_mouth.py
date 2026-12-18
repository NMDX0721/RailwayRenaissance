"""Give Suiyue's mouth real lip volume (stylized, not flat) and graded interior UVs.

Same delta on the Basis and every shape key, so all expressions keep their relative motion.
  * upper / lower lip bulge toward the camera, soft groove under the lower lip, small corner dimples
  * the mouth interior (cavity / teeth / tongue sheets) moves with the lips and gets UV gradients
  * writes two masks (lip tint, shade) in texture space for paint_suiyue_mouth.py

Run: blender -b --factory-startup -P design_suiyue_mouth.py -- <in.fbx> <out.fbx> <work_dir>
Blender world: +Z up, the face looks toward -Y (forward = smaller Y).
"""
import sys
from pathlib import Path
import bpy
import numpy as np

src, out, work = sys.argv[sys.argv.index("--") + 1:]
work = Path(work)

LIP = [(180, 683), (250, 698), (300, 712), (400, 733), (500, 745), (600, 750), (700, 751),
       (800, 749), (900, 743), (1000, 729), (1100, 707), (1150, 695), (1210, 684)]
LIP_X = np.array([(u - 700) * .00004 for u, _ in LIP])
LIP_Z = np.array([1.4885 - (v - 700) * .00004 for _, v in LIP])
HALF = float(min(-LIP_X[0], LIP_X[-1]))
INSIDE = 1092
CAV, TEETH, TONGUE = (630, 14, 45), (165, 5, 33), (297, 9, 33)
BLOCK = {"cav": (2784, 3232), "tongue": (624, 3184), "teeth": (2736, 2848)}   # px, top-left, 48 px
TEX = 4096


def sm(t):
    t = np.clip(t, 0, 1)
    return t * t * (3 - 2 * t)


def bump(d, peak, end, start_level=.0):
    """0..1 profile: start_level at d=0 rising to 1 at peak, back to 0 at end."""
    up = start_level + (1 - start_level) * sm(d / peak)
    down = 1 - sm((d - peak) / (end - peak))
    return np.where(d < peak, up, down) * (d >= 0) * (d <= end)


def fields(P):
    """P: N x 3 world positions. Returns forward displacement (m, +forward) and lip / shade weights."""
    x, z = P[:, 0], P[:, 2]
    line = np.interp(np.clip(x, -HALF, HALF), LIP_X, LIP_Z)
    d = z - line
    lat = sm(1 - np.abs(x) / (HALF + .0016))
    lat_c = np.exp(-(x / (HALF * .62)) ** 2)            # fuller toward the middle
    ok = (np.abs(x) < .045) & (z > 1.458) & (z < 1.515) & (P[:, 1] < -.019)
    up_w = bump(d, .0024, .0054, .50) * lat * (.55 + .45 * lat_c)
    lo_w = bump(-d, .0028, .0062, .50) * lat * (.60 + .40 * lat_c)
    phil = np.exp(-(x / .0032) ** 2) * bump(d, .0032, .0080) * .75                # groove above the lip line
    sulcus = np.exp(-((d + .0090) / .0016) ** 2) * sm(1 - np.abs(x) / .016)      # groove under the lower lip
    dimple = np.exp(-(((np.abs(x) - (HALF + .0015)) / .0030) ** 2 + (d / .0030) ** 2))
    forward = .00265 * up_w + .00370 * lo_w - .00060 * phil - .00090 * sulcus - .00110 * dimple
    lip = np.clip(up_w * 1.25 + lo_w * 1.25, 0, 1)
    shade = np.clip(sulcus * .0 + dimple * .25 + phil * .0, 0, 1)
    hi = np.exp(-((-d - .0046) / .0019) ** 2) * np.exp(-(x / (HALF * .42)) ** 2) * (d < 0)      # soft highlight on the lower lip
    edge = np.exp(-(d / .0010) ** 2) * lat                                                        # lip-line definition
    return forward * ok, lip * ok, shade * ok, hi * ok, edge * ok, ok


bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src, use_anim=False)
objects = list(bpy.context.scene.objects)
body = bpy.data.objects["Suiyue_Body"]
me = body.data
M = body.matrix_world
n = len(me.vertices)
first = n - INSIDE
kb = me.shape_keys.key_blocks
basis = np.array([(M @ d.co)[:] for d in kb[0].data])
fwd, lipw, shadew, hiw, edgew, ok = fields(basis)
print("DESIGN moved", int((np.abs(fwd) > 1e-6).sum()), "max forward mm", fwd.max() * 1000, "min", fwd.min() * 1000)

# displacement in world -Y (forward) -> object space via inverse matrix (rotation only)
Minv = M.inverted()
for key in kb:
    for i in np.nonzero(np.abs(fwd) > 1e-7)[0]:
        wp = M @ key.data[i].co
        wp.y -= fwd[i]
        key.data[i].co = Minv @ wp
me.update()

# graded UVs for the three interior sheets
uv = me.uv_layers.active.data
def block_uv(name, r, c, rows, cols):
    bx, by = BLOCK[name]
    px = bx + 4 + (c / (cols - 1)) * 39
    py = by + 4 + (r / (rows - 1)) * 39
    return (px / TEX, 1 - py / TEX)
def part(i):
    k = i - first
    if k < CAV[0]: return "cav", k, CAV[1], CAV[2]
    k -= CAV[0]
    if k < TEETH[0]: return "teeth", k, TEETH[1], TEETH[2]
    return "tongue", k - TEETH[0], TONGUE[1], TONGUE[2]
for poly in me.polygons:
    if min(poly.vertices) < first: continue
    for li in poly.loop_indices:
        vi = me.loops[li].vertex_index
        name, k, rows, cols = part(vi)
        uv[li].uv = block_uv(name, k // cols, k % cols, rows, cols)

# masks in texture space: rasterize skin triangles near the mouth with per-vertex weights
lipm = np.zeros((TEX, TEX), np.uint8)
shm = np.zeros((TEX, TEX), np.uint8)
cov = np.zeros((TEX, TEX), np.uint8)
him = np.zeros((TEX, TEX), np.uint8)
edm = np.zeros((TEX, TEX), np.uint8)
uvl = me.uv_layers.active.data
me.calc_loop_triangles()
count = 0
for t in me.loop_triangles:
    v = t.vertices
    if max(v) >= first or not all(ok[i] for i in v): continue
    lw = np.array([lipw[i] for i in v]); sw = np.array([shadew[i] for i in v])
    hw = np.array([hiw[i] for i in v]); ew = np.array([edgew[i] for i in v])
    p = np.array([uvl[l].uv[:] for l in t.loops]) * TEX
    x0, y0 = np.floor(p.min(0)).astype(int) - 1; x1, y1 = np.ceil(p.max(0)).astype(int) + 1
    gx, gy = np.meshgrid(np.arange(x0, x1 + 1) + .5, np.arange(y0, y1 + 1) + .5)
    a, b, c = p
    den = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
    if abs(den) < 1e-9: continue
    w0 = ((b[1] - c[1]) * (gx - c[0]) + (c[0] - b[0]) * (gy - c[1])) / den
    w1 = ((c[1] - a[1]) * (gx - c[0]) + (a[0] - c[0]) * (gy - c[1])) / den
    w2 = 1 - w0 - w1
    inside = (w0 >= -.05) & (w1 >= -.05) & (w2 >= -.05)
    ys, xs = np.nonzero(inside)
    if not len(ys): continue
    px_, py_ = xs + x0, ys + y0
    sel = (px_ >= 0) & (px_ < TEX) & (py_ >= 0) & (py_ < TEX)
    px_, py_, ys, xs = px_[sel], py_[sel], ys[sel], xs[sel]
    L = (w0[ys, xs] * lw[0] + w1[ys, xs] * lw[1] + w2[ys, xs] * lw[2]) * 255
    S = (w0[ys, xs] * sw[0] + w1[ys, xs] * sw[1] + w2[ys, xs] * sw[2]) * 255
    H_ = (w0[ys, xs] * hw[0] + w1[ys, xs] * hw[1] + w2[ys, xs] * hw[2]) * 255
    E_ = (w0[ys, xs] * ew[0] + w1[ys, xs] * ew[1] + w2[ys, xs] * ew[2]) * 255
    row = TEX - 1 - py_                                            # image row from the top
    him[row, px_] = np.maximum(him[row, px_], H_.astype(np.uint8))
    edm[row, px_] = np.maximum(edm[row, px_], E_.astype(np.uint8))
    lipm[row, px_] = np.maximum(lipm[row, px_], L.astype(np.uint8))
    shm[row, px_] = np.maximum(shm[row, px_], S.astype(np.uint8))
    cov[row, px_] = 255
    count += 1
np.save(work / "mask_lip.npy", lipm); np.save(work / "mask_shade.npy", shm); np.save(work / "mask_cover.npy", cov); np.save(work / "mask_hi.npy", him); np.save(work / "mask_edge.npy", edm)
print("DESIGN triangles", count)

bpy.ops.object.select_all(action="DESELECT")
for o in objects: o.select_set(True)
bpy.ops.export_scene.fbx(
    filepath=out, use_selection=True, object_types={"ARMATURE", "MESH"},
    use_mesh_modifiers=False, mesh_smooth_type="FACE", use_tspace=True,
    add_leaf_bones=False, bake_anim=False, path_mode="STRIP")
