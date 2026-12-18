"""Hand eye-material triangles that poke out of the eye opening back to the skin material.

The painted-eye surface (material slot 1) kept a few skin triangles whose corners lie outside the
opening outline; their eye-texture rim/lash pixels showed as shards around the eye. These faces are
moved to slot 0 and take body-albedo UVs from the skin faces sharing each corner (nearest skin
vertex when a corner has none), so they read as ordinary skin.
Run: blender -b --factory-startup -P fix_suiyue_eye_spikes.py -- <in.fbx> <out.fbx> [threshold_m=0.0004]
"""
import sys
import bpy
import numpy as np

args = sys.argv[sys.argv.index("--") + 1:]
src, out = args[:2]
thr = float(args[2]) if len(args) > 2 else 0.0004
mode = args[3] if len(args) > 3 else "skin"   # skin | delete

code = open(__file__.replace("fix_suiyue_eye_spikes", "cut_suiyue_eyes"), encoding="utf8").read()
ns = {"np": np}
head = "MARKER" + code.split("MARKER")[1].split("def inside")[0]
body_fn = code[code.index("def inside"):code.index("def crossing")] + "\n" + code[code.index("def smooth"):].split("\n\n")[0]
exec(head + "\n" + body_fn, ns)
outline, inside = ns["outline"], ns["inside"]


def segdist(p, poly):
    best = 1e9
    for a, b in zip(poly, np.roll(poly, -1, axis=0)):
        ab = b - a
        t = np.clip(np.dot(p - a, ab) / np.dot(ab, ab), 0, 1)
        best = min(best, np.linalg.norm(p - (a + t * ab)))
    return best


bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src, use_anim=False)
objects = list(bpy.context.scene.objects)
body = bpy.data.objects["Suiyue_Body"]
me = body.data
M = body.matrix_world
uv = me.uv_layers.active.data
world = np.array([(M @ v.co)[:] for v in me.vertices])

skin_uv = {}          # vertex -> uv from a slot-0 loop
for p in me.polygons:
    if p.material_index == 0:
        for li in p.loop_indices:
            skin_uv.setdefault(me.loops[li].vertex_index, tuple(uv[li].uv))
skin_vs = np.array(list(skin_uv.keys()))
skin_pos = world[skin_vs][:, [0, 2, 1]]

fixed = 0
to_delete = []
for p in me.polygons:
    if p.material_index != 1:
        continue
    pts = world[list(p.vertices)]
    poly = outline("R" if pts[:, 0].mean() < 0 else "L")
    worst = -1e9
    for q in pts:
        pt = np.array([q[0], q[2]])
        d = segdist(pt, poly)
        worst = max(worst, -d if inside(pt[0], pt[1], poly) else d)
    if worst <= thr:
        continue
    if mode == "delete":
        to_delete.append(p.index)
        fixed += 1
        continue
    new_uv = []
    for vi in p.vertices:
        if vi in skin_uv:
            new_uv.append(skin_uv[vi])
        else:
            j = int(np.argmin(np.linalg.norm(skin_pos - world[vi][[0, 2, 1]], axis=1)))
            new_uv.append(skin_uv[int(skin_vs[j])])
    for li, u in zip(p.loop_indices, new_uv):
        uv[li].uv = u
    p.material_index = 0
    fixed += 1
print("EYESPIKES faces handled", fixed, mode)
me.update()
if to_delete:
    bpy.context.view_layer.objects.active = body
    import bmesh
    bpy.ops.object.mode_set(mode="EDIT")
    bm = bmesh.from_edit_mesh(me)
    bm.faces.ensure_lookup_table()
    kill = [bm.faces[i] for i in to_delete]
    bmesh.ops.delete(bm, geom=kill, context="FACES_ONLY")
    bmesh.update_edit_mesh(me)
    bpy.ops.object.mode_set(mode="OBJECT")
    print("EYESPIKES polys now", len(me.polygons), "verts", len(me.vertices))
bpy.ops.object.select_all(action="DESELECT")
for o in objects:
    o.select_set(True)
bpy.ops.export_scene.fbx(
    filepath=out, use_selection=True, object_types={"ARMATURE", "MESH"},
    use_mesh_modifiers=False, mesh_smooth_type="FACE", use_tspace=True,
    add_leaf_bones=False, bake_anim=False, path_mode="STRIP",
)
