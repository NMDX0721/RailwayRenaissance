"""Delete the stray hair strand lying on Suiyue's cheek next to the mouth (screen-left of the mouth close-up, -x in Blender).
Faces are found by casting rays from the mouth close-up camera through the strand's screen centreline, then grown a few rings
while they stay inside the strand's screen band.
Run: blender -b --factory-startup -P delete_suiyue_stray_strand.py -- <in.fbx> <out.fbx> [rings=4] [band_px=11]
Camera = SuiyueMouthEyeCloseup mouth view (pos (0,-0.58,1.488) looking +Y, fov 9, 900x600, Blender -x is screen-left)."""
import bpy, bmesh, sys, math
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
args = sys.argv[sys.argv.index("--") + 1:]
src, out = args[0], args[1]
RINGS = int(args[2]) if len(args) > 2 else 4
BAND = float(args[3]) if len(args) > 3 else 11
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src, use_anim=False)
ho = bpy.data.objects["Suiyue_Hair"]; hm = ho.data; mw = ho.matrix_world
deps = bpy.context.evaluated_depsgraph_get()
bvh = BVHTree.FromObject(ho, deps)
t = math.tan(math.radians(4.5)); cam = Vector((0, -0.58, 1.488))
# strand end points in mouth-close-up pixels (default: the left cheek strand); optional args 5..8 = Ax Ay Bx By (e.g. right strand 893 165 765 350)
A = np.array([70., 200.]); B = np.array([190., 360.])
if len(args) >= 8: A = np.array([float(args[4]), float(args[5])]); B = np.array([float(args[6]), float(args[7])])
ab = B - A; L = ab @ ab
def proj(p):
    d = p[1] + 0.58
    return np.array([450 + (p[0] / d) / (t * 1.5) * 450, 300 - ((p[2] - 1.488) / d) / t * 300]), d
def band_dist(s):
    p = s - A; u = min(max(p @ ab / L, 0), 1); return np.linalg.norm(p - u * ab)
mi = mw.inverted()
hit = set()
n = (np.array([-ab[1], ab[0]])) / np.linalg.norm(ab)
for u in np.linspace(0, 1, 60):
    for off in (-6, -3, 0, 3, 6):
        p = A + ab * u + n * off
        d = Vector(((p[0] - 450) / 450 * t * 1.5, 1.0, -(p[1] - 300) / 300 * t)).normalized()
        h = bvh.ray_cast(mi @ cam, (mi.to_3x3() @ d).normalized())
        if h[0] is not None: hit.add(h[2])
print("hit faces", len(hit))
bm = bmesh.new(); bm.from_mesh(hm); bm.faces.ensure_lookup_table()
def fscr(f):
    return np.mean([proj(np.array(list(mw @ v.co)))[0] for v in f.verts], 0)
sel = set(hit)
for r in range(RINGS):
    new = set()
    for fi in sel:
        for e in bm.faces[fi].edges:
            for g in e.link_faces:
                if g.index not in sel and band_dist(fscr(g)) < BAND: new.add(g.index)
    sel |= new
print("selected faces", len(sel))
bm.free()
bpy.context.view_layer.objects.active = ho
bpy.ops.object.select_all(action="DESELECT"); ho.select_set(True)
bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="DESELECT"); bpy.ops.object.mode_set(mode="OBJECT")
for fi in sel: hm.polygons[fi].select = True
bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.delete(type="FACE"); bpy.ops.object.mode_set(mode="OBJECT")
print("hair polys now", len(hm.polygons))
bpy.ops.object.select_all(action="DESELECT")
for o in bpy.context.scene.objects: o.select_set(True)
bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={"ARMATURE", "MESH"}, use_mesh_modifiers=False,
    mesh_smooth_type="FACE", use_tspace=True, add_leaf_bones=False, bake_anim=False, path_mode="STRIP")
