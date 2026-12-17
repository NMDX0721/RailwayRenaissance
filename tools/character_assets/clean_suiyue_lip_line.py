"""Clean the crumpled Meshy geometry along Suiyue's mouth line (folded sliver triangles that render as dark strokes, tiny holes
that let the mouth interior show through as a dark ring).  Weld-aware Taubin smoothing: vertices split at UV seams are grouped
by position and moved together, so no seam opens.  Open-edge (lip rim) vertices are smoothed only along the rim so the lips do
not shrink.  Basis and every shape key are smoothed separately with the same rest-pose mask, so each mouth pose is clean too.
Only body skin vertices (index < N_BODY_BASE) are touched; run before add_suiyue_mouth_interior.py.
Run: blender -b --factory-startup -P clean_suiyue_lip_line.py -- <in.fbx> <out.fbx> [iterations=12]"""
import sys
import bpy
import numpy as np
args = sys.argv[sys.argv.index("--") + 1:]
src, out = args[:2]; IT = int(args[2]) if len(args) > 2 else 12
N_BODY_BASE = 220956
LAM, MU = .55, -.58
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src, use_anim=False)
objs = list(bpy.context.scene.objects)
body = bpy.data.objects["Suiyue_Body"]; me = body.data; kb = me.shape_keys.key_blocks
M = np.array(body.matrix_world); R, Tr = M[:3, :3], M[:3, 3]; Ri = np.linalg.inv(R)
n = N_BODY_BASE
def world(key): a = np.empty(len(key.data) * 3, np.float32); key.data.foreach_get("co", a); return a.reshape(-1, 3)[:n] @ R.T + Tr
P0 = world(kb[0])
# weld: cluster vertices that share a position in EVERY shape key (UV-seam duplicates); lips that only touch at rest stay apart
q = np.concatenate([np.round(world(k) / 2e-6).astype(np.int64) for k in kb], axis=1)
_, cid, inv_cnt = np.unique(q, axis=0, return_inverse=True, return_counts=True)
cid = cid.ravel(); C = cid.max() + 1
# mask around the mouth line (rest pose, world metres)
x, y, z = P0[:, 0], P0[:, 1], P0[:, 2]
def sm(t): t = np.clip(t, 0, 1); return t * t * (3 - 2 * t)
zl = 1.4868 + .0005 * (np.abs(x) / .02) ** 2
w = (1 - sm((np.abs(x) - .024) / .006)) * (1 - sm((np.abs(z - zl) - .0045) / .003)) * (y < -0.060)
wc = np.zeros(C); np.maximum.at(wc, cid, w)
# cluster-level edges and boundary (edge used by one face)
fl = []
for p in me.polygons:
    vs = [v for v in p.vertices]
    if max(vs) < n: fl.append([cid[v] for v in vs])
from collections import Counter
ec = Counter()
for f in fl:
    for i in range(len(f)):
        a, b = f[i], f[(i + 1) % len(f)]
        if a != b: ec[(min(a, b), max(a, b))] += 1
E = np.array(list(ec.keys()), np.int64); bnd_e = np.array([ec[tuple(e)] == 1 for e in E])
is_b = np.zeros(C, bool); is_b[E[bnd_e].ravel()] = True
# neighbour lists: interior clusters use all edges, rim clusters only rim edges
use = np.where(is_b[E[:, 0]] | is_b[E[:, 1]], bnd_e & is_b[E[:, 0]] & is_b[E[:, 1]], True)
Eu = E[use]
act = wc > 1e-3
print("LIPLINE clusters active", int(act.sum()), "rim", int((act & is_b).sum()), "iterations", IT)
def smooth(Q):
    for it in range(IT * 2):
        f = LAM if it % 2 == 0 else MU
        acc = np.zeros_like(Q); cnt = np.zeros(C)
        np.add.at(acc, Eu[:, 0], Q[Eu[:, 1]]); np.add.at(cnt, Eu[:, 0], 1)
        np.add.at(acc, Eu[:, 1], Q[Eu[:, 0]]); np.add.at(cnt, Eu[:, 1], 1)
        ok = cnt > 0
        avg = np.where(ok[:, None], acc / np.maximum(cnt, 1)[:, None], Q)
        Q = Q + (avg - Q) * (f * wc)[:, None]
    return Q
for key in kb:
    Pk = world(key)
    Qc = np.zeros((C, 3)); np.add.at(Qc, cid, Pk); Qc /= np.bincount(cid, minlength=C)[:, None]
    Qs = smooth(Qc)
    d = (Qs - Qc)[cid]                                   # same move for every member of a cluster
    d[~act[cid]] = 0
    newP = Pk + d
    loc = (newP - Tr) @ Ri.T
    full = np.empty(len(key.data) * 3, np.float32); key.data.foreach_get("co", full); full = full.reshape(-1, 3)
    full[:n] = loc; key.data.foreach_set("co", full.ravel())
    if key == kb[0]: me.vertices.foreach_set("co", full.ravel())
    print("  key", key.name, "max move mm %.3f" % (np.linalg.norm(d, axis=1).max() * 1000))
me.update()
bpy.ops.object.select_all(action="DESELECT")
for o in objs: o.select_set(True)
bpy.ops.export_scene.fbx(filepath=out, use_selection=True, object_types={"ARMATURE", "MESH"}, use_mesh_modifiers=False,
    mesh_smooth_type="FACE", use_tspace=True, add_leaf_bones=False, bake_anim=False, path_mode="STRIP")
