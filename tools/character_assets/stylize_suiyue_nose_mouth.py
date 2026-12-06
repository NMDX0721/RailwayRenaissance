"""Stylize Suiyue's nose and upper lip by editing the Basis and every shape key with the same delta.

Shape keys are absolute positions, so adding one delta to Basis and all keys keeps every viseme / expression
motion (Mouth_A/I/U/E/O, smile, blink ...) exactly as relative offsets.
Run: blender -b --factory-startup -P stylize_suiyue_nose_mouth.py -- <in.fbx> <out.fbx>
Mesh space: Y up, Z toward the camera, metres.
"""
import sys
import bpy
import numpy as np

src, out = sys.argv[sys.argv.index("--") + 1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src, use_anim=False)
ob = bpy.data.objects["Suiyue_Body"]
me = ob.data
basis = np.array([v.co[:] for v in me.vertices])
kbs = me.shape_keys.key_blocks
n = len(basis)

# vertices that the mouth keys move a lot sit on the lip edge: keep their shape, only shift them
seam = np.zeros(n, bool)
for name in ("Mouth_A", "Mouth_I", "Mouth_U", "Mouth_E", "Mouth_O"):
    k = np.array([d.co[:] for d in kbs[name].data])
    seam |= np.linalg.norm(k - basis, axis=1) > 0.0045

# weld groups so duplicate (UV seam) vertices are smoothed together
keys = np.round(basis, 6)
_, group = np.unique(keys, axis=0, return_inverse=True)
group = group.reshape(-1)
ng = group.max() + 1
edges = np.array([e.vertices[:] for e in me.edges])
ga, gb = group[edges[:, 0]], group[edges[:, 1]]
rep = np.zeros(ng, int)
rep[group] = np.arange(n)


def gauss(d2, s):
    return np.exp(-d2 / (2 * s * s))


x, y, z = basis[:, 0], basis[:, 1], basis[:, 2]
front = z > 0.06

# nose: pull the tip back and round it
tip = np.array([0.0, 1.512, 0.095])
d2 = ((basis - tip) ** 2).sum(1)
w_nose = gauss(d2, 0.009) * front
w_nose_wide = gauss(d2, 0.016) * front
# upper lip / lower lip: ease the protrusion, keep the corners
w_up = gauss((y - 1.4945) ** 2, 0.0045) * gauss(x ** 2, 0.016) * front
w_lo = gauss((y - 1.4790) ** 2, 0.0040) * gauss(x ** 2, 0.014) * front
w_smooth = np.maximum(w_nose_wide, w_up * 0.8)

pos = basis.copy()
dz = -0.0035 * w_nose - 0.0019 * w_up - 0.0009 * w_lo
pos[:, 2] += dz
pos[:, 0] *= 1 - 0.08 * w_nose          # slightly narrower tip

# Laplacian rounding on welded groups
for _ in range(6):
    sums = np.zeros((ng, 3)); cnt = np.zeros(ng)
    np.add.at(sums, ga, pos[rep[gb]]); np.add.at(cnt, ga, 1)
    np.add.at(sums, gb, pos[rep[ga]]); np.add.at(cnt, gb, 1)
    avg = sums / np.maximum(cnt, 1)[:, None]
    avg_v = avg[group]
    lam = 0.55 * w_smooth * (~seam)
    pos = pos + (avg_v - pos) * lam[:, None]

delta = pos - basis
print("max delta mm", np.abs(delta).max() * 1000, "moved verts", int((np.abs(delta).max(1) > 1e-5).sum()))
for kb in kbs:
    co = np.array([d.co[:] for d in kb.data]) + delta
    if kb.name == "Mouth_U":      # Japanese u: light compression, not protruding lips
        rel = co - pos
        rel[:, 2] = np.where(rel[:, 2] > 0, rel[:, 2] * 0.55, rel[:, 2])
        co = pos + rel
    for i, d in enumerate(kb.data):
        d.co = co[i]
for i, v in enumerate(me.vertices):
    v.co = pos[i]

bpy.ops.object.select_all(action="DESELECT")
for o in bpy.context.scene.objects:
    o.select_set(True)
bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={"ARMATURE", "MESH"}, use_mesh_modifiers=False,
                         mesh_smooth_type="FACE", use_tspace=True, add_leaf_bones=False, bake_anim=False, path_mode="STRIP")
