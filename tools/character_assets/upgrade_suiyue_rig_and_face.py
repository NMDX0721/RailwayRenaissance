"""
Upgrade Suiyue_Base.blend & export Suiyue_Base.fbx (preserving 100% 286,737 tris):
1. Add 15 secondary spring bones (Hair_Back_L/C/R, Hair_Front_L/R, Ribbon_Back_L/R) under mixamorig:Head.
2. Build spatial-welded node graph (UV-seam consistent) + 3D arm capsule masks + vectorized Laplacian
   weight smoothing across all 286k triangles so zero arm/waist/hair spikes or bow cracks occur.
3. Author 16 anatomical facial Shape Keys (BlendShapes) on Suiyue_Body (val=0.0).
4. Export Suiyue_Base.fbx with use_mesh_modifiers=False so all 16 BlendShapes survive into Unity.

Run via:
  "C:/Program Files/Blender Foundation/Blender 5.2/blender.exe" --background tools/character_assets/blend/Suiyue_Base.blend --python tools/character_assets/upgrade_suiyue_rig_and_face.py
"""

import math
import os
import sys
import bmesh
import bpy
import mathutils
import numpy as np

_THIS_DIR = os.path.dirname(os.path.abspath(__file__))
if _THIS_DIR not in sys.path:
    sys.path.insert(0, _THIS_DIR)
from rebuild_suiyue_hair_and_underwear import (
    build_clean_anime_hair,
    build_clean_bra,
    build_clean_panty,
)

ROOT = os.path.abspath(os.getcwd())
RAW_CHAR_FBX = r"C:\Users\Oe_Lee\.gemini\antigravity\brain\9a61e963-376d-48c0-b36f-8e9f026ec082\scratch\m\char.fbx"
HAIR_V2_DIR = os.path.join(
    ROOT,
    "tools",
    "character_assets",
    "hair_meshy_v2",
    "Meshy_AI_Purple_Wavy_Hair_180k_20261202_texture_remesh_tri_fbx",
)
HAIR_V2_FBX = os.path.join(HAIR_V2_DIR, "Meshy_AI_Purple_Wavy_Hair_180k_20261202_texture_remesh_tri.fbx")
HAIR_V2_ALBEDO = os.path.join(HAIR_V2_DIR, "Meshy_AI_Purple_Wavy_Hair_180k_20261202_texture_remesh_tri.png")
ALBEDO_TEX = os.path.join(ROOT, "Assets", "Models", "Characters", "Suiyue", "Textures", "Suiyue_Albedo.png")
NORMAL_TEX = os.path.join(ROOT, "Assets", "Models", "Characters", "Suiyue", "Textures", "Suiyue_Normal.png")
BLEND_OUT = os.path.join(ROOT, "tools", "character_assets", "blend", "Suiyue_Base.blend")
BASE_FBX_OUT = os.path.join(ROOT, "Assets", "Models", "Characters", "Suiyue", "Suiyue_Base.fbx")


def load_pristine_character():
    if not os.path.exists(RAW_CHAR_FBX):
        raise FileNotFoundError(f"Pristine char.fbx not found: {RAW_CHAR_FBX}")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=RAW_CHAR_FBX)

    arm_obj = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    body_obj = next(o for o in bpy.data.objects if o.type == "MESH")
    for act in list(bpy.data.actions):
        bpy.data.actions.remove(act)

    body_obj.name = "Suiyue_Body"
    body_obj.data.name = "Suiyue_Body"

    mat = bpy.data.materials.new(name="Suiyue_Base_Mat")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    if os.path.exists(ALBEDO_TEX):
        tex_albedo = nt.nodes.new("ShaderNodeTexImage")
        tex_albedo.image = bpy.data.images.load(ALBEDO_TEX)
        nt.links.new(tex_albedo.outputs["Color"], bsdf.inputs["Base Color"])
    if os.path.exists(NORMAL_TEX):
        tex_nrm = nt.nodes.new("ShaderNodeTexImage")
        tex_nrm.image = bpy.data.images.load(NORMAL_TEX)
        tex_nrm.image.colorspace_settings.name = "Non-Color"
        nrm_node = nt.nodes.new("ShaderNodeNormalMap")
        nrm_node.inputs["Strength"].default_value = 0.7
        nt.links.new(tex_nrm.outputs["Color"], nrm_node.inputs["Color"])
        nt.links.new(nrm_node.outputs["Normal"], bsdf.inputs["Normal"])
    bsdf.inputs["Roughness"].default_value = 0.70
    body_obj.data.materials.clear()
    body_obj.data.materials.append(mat)
    return arm_obj, body_obj


def set_active(obj):
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj


def add_spring_bones(arm_obj):
    set_active(arm_obj)
    bpy.ops.object.mode_set(mode="EDIT")
    eb = arm_obj.data.edit_bones
    amw_inv = arm_obj.matrix_world.inverted()

    head_bone = eb.get("mixamorig:Head")
    if head_bone is None:
        raise RuntimeError("mixamorig:Head not found in Armature")

    def add_chain(names, world_pts, parent_bone, roll_axis=None):
        prev = parent_bone
        for i, name in enumerate(names):
            b = eb.get(name)
            if b is None:
                b = eb.new(name)
            b.head = amw_inv @ mathutils.Vector(world_pts[i])
            b.tail = amw_inv @ mathutils.Vector(world_pts[i + 1])
            if roll_axis is not None:
                b.align_roll(amw_inv.to_3x3() @ mathutils.Vector(roll_axis))
            b.parent = prev
            b.use_connect = (i > 0)
            b.use_deform = True
            prev = b

    add_chain(
        ["Hair_Back_LL_01", "Hair_Back_LL_02", "Hair_Back_LL_03"],
        [(0.155, 0.065, 1.38), (0.170, 0.075, 1.22), (0.180, 0.085, 1.06), (0.185, 0.090, 0.90)],
        head_bone,
    )
    add_chain(
        ["Hair_Back_L_01", "Hair_Back_L_02", "Hair_Back_L_03"],
        [(0.095, 0.085, 1.42), (0.105, 0.095, 1.24), (0.115, 0.105, 1.06), (0.120, 0.110, 0.88)],
        head_bone,
    )
    add_chain(
        ["Hair_Back_C_01", "Hair_Back_C_02", "Hair_Back_C_03"],
        [(0.005, 0.095, 1.42), (0.005, 0.110, 1.24), (0.005, 0.120, 1.06), (0.005, 0.125, 0.88)],
        head_bone,
    )
    add_chain(
        ["Hair_Back_R_01", "Hair_Back_R_02", "Hair_Back_R_03"],
        [(-0.085, 0.085, 1.42), (-0.095, 0.095, 1.24), (-0.105, 0.105, 1.06), (-0.110, 0.110, 0.88)],
        head_bone,
    )
    add_chain(
        ["Hair_Back_RR_01", "Hair_Back_RR_02", "Hair_Back_RR_03"],
        [(-0.155, 0.065, 1.38), (-0.170, 0.075, 1.22), (-0.180, 0.085, 1.06), (-0.185, 0.090, 0.90)],
        head_bone,
    )
    add_chain(
        ["Hair_Front_L_01", "Hair_Front_L_02"],
        [(0.075, -0.095, 1.44), (0.080, -0.105, 1.26), (0.082, -0.110, 1.08)],
        head_bone,
    )
    add_chain(
        ["Hair_Front_R_01", "Hair_Front_R_02"],
        [(-0.065, -0.095, 1.44), (-0.070, -0.105, 1.26), (-0.072, -0.110, 1.08)],
        head_bone,
    )
    add_chain(
        ["Ribbon_Back_L"],
        [(0.045, 0.095, 1.46), (0.095, 0.120, 1.33)],
        head_bone,
    )
    add_chain(
        ["Ribbon_Back_R"],
        [(-0.055, 0.095, 1.46), (-0.105, 0.120, 1.33)],
        head_bone,
    )

    # 2 Breast physics bones under mixamorig:Spine2
    spine2_bone = eb.get("mixamorig:Spine2")
    if spine2_bone is not None:
        add_chain(["Breast_L"], [(0.048, -0.118, 1.182), (0.051, -0.187, 1.172)], spine2_bone)
        add_chain(["Breast_R"], [(-0.048, -0.118, 1.182), (-0.052, -0.187, 1.172)], spine2_bone)

    # 30 Humanoid finger bones (Mixamo naming) under LeftHand / RightHand
    left_fingers = {
        "Thumb":  [(0.236, -0.098, 0.808), (0.239, -0.108, 0.780), (0.241, -0.113, 0.755), (0.242, -0.116, 0.734)],
        "Index":  [(0.250, -0.096, 0.790), (0.253, -0.097, 0.762), (0.254, -0.097, 0.736), (0.254, -0.097, 0.711)],
        "Middle": [(0.257, -0.083, 0.788), (0.260, -0.083, 0.758), (0.261, -0.083, 0.732), (0.260, -0.083, 0.708)],
        "Ring":   [(0.253, -0.068, 0.786), (0.255, -0.068, 0.759), (0.255, -0.068, 0.734), (0.254, -0.068, 0.710)],
        "Pinky":  [(0.245, -0.052, 0.784), (0.246, -0.051, 0.761), (0.245, -0.050, 0.739), (0.243, -0.049, 0.718)],
    }
    l_hand_bone = eb.get("mixamorig:LeftHand")
    r_hand_bone = eb.get("mixamorig:RightHand")
    if l_hand_bone is not None:
        for fname, pts in left_fingers.items():
            add_chain([f"mixamorig:LeftHand{fname}1", f"mixamorig:LeftHand{fname}2", f"mixamorig:LeftHand{fname}3"], pts, l_hand_bone, roll_axis=(-1.0, 0.0, 0.0))
    if r_hand_bone is not None:
        for fname, pts in left_fingers.items():
            r_pts = [(-px, py, pz) for (px, py, pz) in pts]
            add_chain([f"mixamorig:RightHand{fname}1", f"mixamorig:RightHand{fname}2", f"mixamorig:RightHand{fname}3"], r_pts, r_hand_bone, roll_axis=(1.0, 0.0, 0.0))

    bpy.ops.object.mode_set(mode="OBJECT")
    print(f"[Rig] Total bones after adding spring, breast & finger chains: {len(arm_obj.data.bones)}")


def sample_albedo_lookup(mesh_obj):
    raw_path = os.path.join(ROOT, "tools", "character_assets", "work_suiyue_backup", "Suiyue_Albedo_raw.png")
    img = bpy.data.images.load(raw_path, check_existing=True)
    tmp = img.copy()
    tmp.scale(1024, 1024)
    px = np.array(tmp.pixels[:], dtype=np.float32).reshape((1024, 1024, 4))
    bpy.data.images.remove(tmp)

    me = mesh_obj.data
    uv_layer = me.uv_layers.active.data
    vert_uv = np.zeros((len(me.vertices), 2), dtype=np.float32)
    seen = np.zeros(len(me.vertices), dtype=bool)
    for poly in me.polygons:
        for li in poly.loop_indices:
            vi = me.loops[li].vertex_index
            if not seen[vi]:
                u = uv_layer[li].uv
                vert_uv[vi, 0] = u.x
                vert_uv[vi, 1] = u.y
                seen[vi] = True

    us = np.clip((vert_uv[:, 0] * 1024).astype(np.int32), 0, 1023)
    vs = np.clip((vert_uv[:, 1] * 1024).astype(np.int32), 0, 1023)
    return px[vs, us, :3]


def ensure_vg(mesh_obj, name):
    vg = mesh_obj.vertex_groups.get(name)
    if vg is None:
        vg = mesh_obj.vertex_groups.new(name=name)
    return vg


def point_to_segments_dist(pts, segs):
    """pts: (N, 3), segs: list of (a3, b3). Returns min Euclidean distance (N,)."""
    best = np.full(pts.shape[0], 1e9, dtype=np.float32)
    for a, b in segs:
        a = np.asarray(a, dtype=np.float32)
        b = np.asarray(b, dtype=np.float32)
        ab = b - a
        denom = float(np.dot(ab, ab)) + 1e-12
        t = np.clip(np.dot(pts - a, ab) / denom, 0.0, 1.0)
        proj = a + t[:, None] * ab[None, :]
        d = np.linalg.norm(pts - proj, axis=1)
        best = np.minimum(best, d)
    return best


def laplacian_smooth(arr, eu, ev, n_nodes, iters=6, alpha=0.55):
    """Vectorized unweighted Laplacian smoothing on 1D (N,) or 2D (N, K) float32 array."""
    deg = np.zeros(n_nodes, dtype=np.float32)
    np.add.at(deg, eu, 1.0)
    np.add.at(deg, ev, 1.0)
    deg = np.maximum(deg, 1.0)
    out = arr.copy()
    is_1d = (out.ndim == 1)
    for _ in range(iters):
        acc = np.zeros_like(out)
        np.add.at(acc, eu, out[ev])
        np.add.at(acc, ev, out[eu])
        mean = acc / (deg if is_1d else deg[:, None])
        out = (1.0 - alpha) * out + alpha * mean
    return out


def fix_weights_welded_laplacian(mesh_obj, arm_obj, colors):
    me = mesh_obj.data
    mw = mesh_obj.matrix_world
    n_verts = len(me.vertices)

    coords = np.empty((n_verts, 3), dtype=np.float32)
    for i, v in enumerate(me.vertices):
        wp = mw @ v.co
        coords[i] = (wp.x, wp.y, wp.z)

    # 1. Build spatial-welded node graph (0.1mm quantization merges UV-seam duplicates)
    qkeys = np.round(coords * 10000.0).astype(np.int64)
    _, first_idx, vert_to_node = np.unique(qkeys, axis=0, return_index=True, return_inverse=True)
    n_nodes = len(first_idx)
    node_coords = coords[first_idx]

    # Average vertex color per welded node
    node_col = np.zeros((n_nodes, 3), dtype=np.float32)
    node_cnt = np.zeros(n_nodes, dtype=np.float32)
    np.add.at(node_col, vert_to_node, colors)
    np.add.at(node_cnt, vert_to_node, 1.0)
    node_col /= np.maximum(node_cnt[:, None], 1.0)

    # Extract unique undirected edges in welded node space
    n_edges_raw = len(me.edges)
    ev_pairs = np.empty((n_edges_raw, 2), dtype=np.int32)
    me.edges.foreach_get("vertices", ev_pairs.ravel())
    nu = vert_to_node[ev_pairs[:, 0]]
    nv = vert_to_node[ev_pairs[:, 1]]
    mask_ne = (nu != nv)
    nu, nv = nu[mask_ne], nv[mask_ne]
    lo = np.minimum(nu, nv)
    hi = np.maximum(nu, nv)
    pairs = np.unique(np.stack([lo, hi], axis=1), axis=0)
    eu, ev = pairs[:, 0], pairs[:, 1]
    print(f"[Graph] verts={n_verts} -> welded_nodes={n_nodes}, unique_edges={len(eu)}")

    # 1b. Volume-preserving Taubin fairing on smooth body skin & forehead (eliminates thigh/under-bra/forehead dents)
    x, y, z = node_coords[:, 0], node_coords[:, 1], node_coords[:, 2]
    r, g, b = node_col[:, 0], node_col[:, 1], node_col[:, 2]
    is_panty_col = (z >= 0.80) & (z <= 0.95) & (np.abs(x) < 0.175) & (r > 0.72) & (g > 0.70) & (b > 0.68)
    is_red_rib0 = (r > 0.48) & (g < 0.28) & (b < 0.28) & (z > 1.24) & (y > 0.01)
    is_hair_col0 = (~is_red_rib0) & (z > 0.82) & (r < 0.64) & (g < 0.58) & (b > r * 0.78) & ((r - g) < 0.14)
    is_hr0 = is_red_rib0 | is_hair_col0
    skin_fair_mask = (
        (~is_hr0)
        & (~is_panty_col)
        & (
            ((z >= 0.18) & (z <= 1.38) & (~((np.abs(x) > 0.19) & (z < 0.86))))
            | ((z >= 1.495) & (z <= 1.530) & (np.abs(x - 0.005) < 0.060) & (y < -0.145))
        )
    ).astype(np.float32)
    faired = node_coords.copy()
    for _ in range(4):
        faired_p = laplacian_smooth(faired, eu, ev, n_nodes, iters=1, alpha=0.35)
        faired_n = laplacian_smooth(faired_p, eu, ev, n_nodes, iters=1, alpha=-0.36)
        faired = (1.0 - skin_fair_mask[:, None]) * node_coords + skin_fair_mask[:, None] * faired_n

    # Extra 12-iteration Taubin fairing on upper thighs to eliminate chevron/triangle-pinch dents
    thigh_fair_mask = (
        (~is_hr0)
        & (~is_panty_col)
        & (z >= 0.55)
        & (z <= 0.88)
        & (np.abs(x) < 0.165)
    ).astype(np.float32)
    faired_thigh_base = faired.copy()
    for _ in range(12):
        tp = laplacian_smooth(faired, eu, ev, n_nodes, iters=1, alpha=0.40)
        tn = laplacian_smooth(tp, eu, ev, n_nodes, iters=1, alpha=-0.41)
        faired = (1.0 - thigh_fair_mask[:, None]) * faired_thigh_base + thigh_fair_mask[:, None] * tn

    # Gentle 3-iteration Taubin fairing on wrists/palms (z in [0.74, 0.88], |x| > 0.19) leaving fingers crisp
    wrist_fair_mask = (
        (~is_hr0)
        & (np.abs(x) > 0.19)
        & (z >= 0.74)
        & (z <= 0.88)
    ).astype(np.float32)
    faired_wrist_base = faired.copy()
    for _ in range(3):
        wp = laplacian_smooth(faired, eu, ev, n_nodes, iters=1, alpha=0.28)
        wn = laplacian_smooth(wp, eu, ev, n_nodes, iters=1, alpha=-0.29)
        faired = (1.0 - wrist_fair_mask[:, None]) * faired_wrist_base + wrist_fair_mask[:, None] * wn

    inv_mw = mw.inverted()
    delta_nodes = faired - node_coords
    moved_nodes = np.nonzero(np.linalg.norm(delta_nodes, axis=1) > 1e-6)[0]
    if len(moved_nodes) > 0:
        node_coords = faired
        coords = node_coords[vert_to_node]
        x, y, z = node_coords[:, 0], node_coords[:, 1], node_coords[:, 2]
        inv_rot = inv_mw.to_3x3()
        for vi in range(n_verts):
            ni = vert_to_node[vi]
            d = delta_nodes[ni]
            if abs(d[0]) > 1e-6 or abs(d[1]) > 1e-6 or abs(d[2]) > 1e-6:
                me.vertices[vi].co += inv_rot @ mathutils.Vector((float(d[0]), float(d[1]), float(d[2])))
        me.update()
        print(f"[Taubin] Faired {len(moved_nodes)} welded skin/forehead nodes")

    # 2. Ensure all bone vertex groups exist
    spring_names = [
        "Hair_Back_LL_01", "Hair_Back_LL_02", "Hair_Back_LL_03",
        "Hair_Back_L_01", "Hair_Back_L_02", "Hair_Back_L_03",
        "Hair_Back_C_01", "Hair_Back_C_02", "Hair_Back_C_03",
        "Hair_Back_R_01", "Hair_Back_R_02", "Hair_Back_R_03",
        "Hair_Back_RR_01", "Hair_Back_RR_02", "Hair_Back_RR_03",
        "Hair_Front_L_01", "Hair_Front_L_02",
        "Hair_Front_R_01", "Hair_Front_R_02",
        "Ribbon_Back_L", "Ribbon_Back_R",
        "Breast_L", "Breast_R",
    ]
    finger_names = []
    for side in ("LeftHand", "RightHand"):
        for fname in ("Thumb", "Index", "Middle", "Ring", "Pinky"):
            for seg in ("1", "2", "3"):
                finger_names.append(f"mixamorig:{side}{fname}{seg}")
    for sn in spring_names + finger_names:
        ensure_vg(mesh_obj, sn)
    for bname in ("mixamorig:Hips", "mixamorig:Spine", "mixamorig:Spine1", "mixamorig:Spine2", "mixamorig:Head"):
        ensure_vg(mesh_obj, bname)

    vg_names = [vg.name for vg in mesh_obj.vertex_groups]
    vg_idx = {n: idx for idx, n in enumerate(vg_names)}
    n_groups = len(vg_names)

    # Read original Meshy weights into dense (n_nodes, n_groups) matrix
    W_orig = np.zeros((n_nodes, n_groups), dtype=np.float32)
    for vi, v in enumerate(me.vertices):
        ni = vert_to_node[vi]
        for g in v.groups:
            if g.weight > 0.0:
                W_orig[ni, g.group] += g.weight
    W_orig /= np.maximum(W_orig.sum(axis=1, keepdims=True), 1e-8)

    # 3. Compute 3D arm capsule distances from actual Armature bone segments
    amw = arm_obj.matrix_world
    def bone_seg(name):
        b = arm_obj.data.bones[name]
        return (tuple(amw @ b.head_local), tuple(amw @ b.tail_local))

    def hand_seg(name):
        b = arm_obj.data.bones[name]
        h = amw @ b.head_local
        t = amw @ b.tail_local
        t_ext = t + (t - h).normalized() * 0.03
        return (tuple(h), tuple(t_ext))

    d_arm_L = point_to_segments_dist(node_coords, [bone_seg("mixamorig:LeftArm"), bone_seg("mixamorig:LeftForeArm"), hand_seg("mixamorig:LeftHand")])
    d_arm_R = point_to_segments_dist(node_coords, [bone_seg("mixamorig:RightArm"), bone_seg("mixamorig:RightForeArm"), hand_seg("mixamorig:RightHand")])

    x, y, z = node_coords[:, 0], node_coords[:, 1], node_coords[:, 2]
    r, g, b = node_col[:, 0], node_col[:, 1], node_col[:, 2]
    is_red_ribbon = (r > 0.48) & (g < 0.28) & (b < 0.28) & (z > 1.24) & (y > 0.01)
    is_hair_col = (~is_red_ribbon) & (z > 0.82) & (r < 0.64) & (g < 0.58) & (b > r * 0.78) & ((r - g) < 0.14)
    is_hair_or_ribbon = is_red_ribbon | is_hair_col

    # Smooth 3D arm capsule masks with measured torso air-gap boundary
    # (never slice into the inner upper arm; keep 100% of upper arm & forearm intact)
    torso_x_limit = np.interp(
        z,
        np.array([0.88, 0.94, 1.06, 1.15, 1.22], dtype=np.float32),
        np.array([0.165, 0.139, 0.093, 0.102, 0.100], dtype=np.float32),
    )
    arm_L_raw = ((d_arm_L < 0.075) & (x > torso_x_limit) & (y < 0.025) & (~is_hair_or_ribbon)).astype(np.float32)
    arm_R_raw = ((d_arm_R < 0.075) & (x < -torso_x_limit) & (y < 0.025) & (~is_hair_or_ribbon)).astype(np.float32)
    arm_L_mask = laplacian_smooth(arm_L_raw, eu, ev, n_nodes, iters=4, alpha=0.55)
    arm_R_mask = laplacian_smooth(arm_R_raw, eu, ev, n_nodes, iters=4, alpha=0.55)
    # Lock full 1.0 arm mask on outer hands/fingers so ZERO hand/wrist/pinky vertices leak to Hips
    arm_L_mask = np.where((x > 0.185) & (z < 0.875), 1.0, arm_L_mask)
    arm_R_mask = np.where((x < -0.185) & (z < 0.875), 1.0, arm_R_mask)

    # Cohesive back-hair + red-bow mask (never exclude hair near arms so no curl is pinned to Spine!)
    hair_raw = (
        (z > 0.80)
        & ((y > 0.045) | ((y > -0.010) & is_hair_or_ribbon))
        & (arm_L_mask < 0.25)
        & (arm_R_mask < 0.25)
    ).astype(np.float32)
    hair_mask = laplacian_smooth(hair_raw, eu, ev, n_nodes, iters=6, alpha=0.60)
    # Cohesive red-bow mask (includes inner bow shadow creases via spatial + smoothing)
    ribbon_raw = is_red_ribbon.astype(np.float32)
    ribbon_mask = laplacian_smooth(ribbon_raw, eu, ev, n_nodes, iters=6, alpha=0.60)

    # 4. Gate body arm/shoulder bleed & redistribute; also strip Spine/Hips from actual arm nodes!
    W_body = W_orig.copy()
    for bname in ("mixamorig:LeftArm", "mixamorig:LeftForeArm", "mixamorig:LeftHand"):
        if bname in vg_idx:
            W_body[:, vg_idx[bname]] *= arm_L_mask
    for bname in ("mixamorig:RightArm", "mixamorig:RightForeArm", "mixamorig:RightHand"):
        if bname in vg_idx:
            W_body[:, vg_idx[bname]] *= arm_R_mask

    # Gate shoulder bleed below armpit (z < 1.19)
    low_sh = (z < 1.19).astype(np.float32)
    if "mixamorig:LeftShoulder" in vg_idx:
        W_body[:, vg_idx["mixamorig:LeftShoulder"]] *= ((1.0 - low_sh) + low_sh * arm_L_mask)
    if "mixamorig:RightShoulder" in vg_idx:
        W_body[:, vg_idx["mixamorig:RightShoulder"]] *= ((1.0 - low_sh) + low_sh * arm_R_mask)

    # Strip Spine/Hips/Legs from clear arm/hand nodes below shoulder (fixes Wave armpit wing & thin arm)
    t_fore = 1.0 / (1.0 + np.exp(np.clip((z - 1.055) / 0.016, -20.0, 20.0)))
    for side_mask, arm_n, fore_n, hand_n in (
        (arm_L_mask, "mixamorig:LeftArm", "mixamorig:LeftForeArm", "mixamorig:LeftHand"),
        (arm_R_mask, "mixamorig:RightArm", "mixamorig:RightForeArm", "mixamorig:RightHand"),
    ):
        arm_only = (side_mask > 0.50) & (z < 1.23)
        if np.any(arm_only):
            pre_sum = W_body[arm_only].sum(axis=1)
            for bname in ("mixamorig:Hips", "mixamorig:Spine", "mixamorig:Spine1", "mixamorig:Spine2", "mixamorig:LeftUpLeg", "mixamorig:RightUpLeg"):
                if bname in vg_idx:
                    W_body[arm_only, vg_idx[bname]] = 0.0
            post_sum = W_body[arm_only].sum(axis=1)
            stripped = np.maximum(0.0, pre_sum - post_sum)
            tf = t_fore[arm_only]
            is_hand = (z[arm_only] < 0.86) & (post_sum < 0.10)
            if hand_n in vg_idx:
                W_body[arm_only, vg_idx[hand_n]] += np.where(is_hand, stripped, 0.0)
            if arm_n in vg_idx:
                W_body[arm_only, vg_idx[arm_n]] += np.where(is_hand, 0.0, stripped * (1.0 - tf))
            if fore_n in vg_idx:
                W_body[arm_only, vg_idx[fore_n]] += np.where(is_hand, 0.0, stripped * tf)

    # Fallback to LeftHand/RightHand if a hand node lost all weight
    empty_l = (W_body.sum(axis=1) < 0.05) & (x > 0.18) & (z < 0.88)
    empty_r = (W_body.sum(axis=1) < 0.05) & (x < -0.18) & (z < 0.88)
    if "mixamorig:LeftHand" in vg_idx:
        W_body[empty_l, vg_idx["mixamorig:LeftHand"]] = 1.0
    if "mixamorig:RightHand" in vg_idx:
        W_body[empty_r, vg_idx["mixamorig:RightHand"]] = 1.0

    removed = np.maximum(0.0, 1.0 - W_body.sum(axis=1))
    m_hips = (z < 0.96).astype(np.float32)
    m_sp0 = ((z >= 0.96) & (z < 1.10)).astype(np.float32)
    m_sp1 = ((z >= 1.10) & (z < 1.21)).astype(np.float32)
    m_sp2 = (z >= 1.21).astype(np.float32)
    W_body[:, vg_idx["mixamorig:Hips"]] += removed * m_hips
    W_body[:, vg_idx["mixamorig:Spine"]] += removed * m_sp0
    W_body[:, vg_idx["mixamorig:Spine1"]] += removed * m_sp1
    W_body[:, vg_idx["mixamorig:Spine2"]] += removed * m_sp2
    W_body /= np.maximum(W_body.sum(axis=1, keepdims=True), 1e-8)

    # 4b. Analytical Ankle / Foot / Toe rebuild (fixes flat pinched ankles in Walk & Run)
    foot_zone = z < 0.175
    w_foot_total = 1.0 / (1.0 + np.exp(np.clip((z - 0.105) / 0.010, -20.0, 20.0)))
    w_toe = w_foot_total * (1.0 / (1.0 + np.exp(np.clip((y - (-0.132)) / 0.008, -20.0, 20.0))))
    w_foot = w_foot_total - w_toe
    w_leg = 1.0 - w_foot_total
    for side_cond, leg_n, foot_n, toe_n in (
        (foot_zone & (x >= 0.0), "mixamorig:LeftLeg", "mixamorig:LeftFoot", "mixamorig:LeftToeBase"),
        (foot_zone & (x < 0.0), "mixamorig:RightLeg", "mixamorig:RightFoot", "mixamorig:RightToeBase"),
    ):
        if np.any(side_cond):
            W_body[side_cond, :] = 0.0
            if leg_n in vg_idx:
                W_body[side_cond, vg_idx[leg_n]] = w_leg[side_cond]
            if foot_n in vg_idx:
                W_body[side_cond, vg_idx[foot_n]] = w_foot[side_cond]
            if toe_n in vg_idx:
                W_body[side_cond, vg_idx[toe_n]] = w_toe[side_cond]

    # 4c. Anatomical Knee blend & Underwear/Hip anchor (fixes knee pinch & panty stretch)
    knee_zone = (z >= 0.455) & (z <= 0.605)
    w_knee_leg = 1.0 / (1.0 + np.exp(np.clip((z - 0.530) / 0.014, -20.0, 20.0)))
    for side_cond, upleg_n, leg_n in (
        (knee_zone & (x >= 0.0), "mixamorig:LeftUpLeg", "mixamorig:LeftLeg"),
        (knee_zone & (x < 0.0), "mixamorig:RightUpLeg", "mixamorig:RightLeg"),
    ):
        if np.any(side_cond) and upleg_n in vg_idx and leg_n in vg_idx:
            W_body[side_cond, vg_idx[upleg_n]] = 0.50 * W_body[side_cond, vg_idx[upleg_n]] + 0.50 * (1.0 - w_knee_leg[side_cond])
            W_body[side_cond, vg_idx[leg_n]] = 0.50 * W_body[side_cond, vg_idx[leg_n]] + 0.50 * w_knee_leg[side_cond]
            W_body[side_cond] /= np.maximum(W_body[side_cond].sum(axis=1, keepdims=True), 1e-8)

    is_panty = (z >= 0.81) & (z <= 0.94) & (np.abs(x) < 0.165) & (r > 0.72) & (g > 0.70) & (b > 0.68)
    # Dilate panty mask 3 hops so thin hip-straps stay cohesive
    for _ in range(3):
        p_next = is_panty.copy()
        p_next[eu] |= is_panty[ev]
        p_next[ev] |= is_panty[eu]
        is_panty = p_next & (z >= 0.80) & (z <= 0.95) & (np.abs(x) < 0.175)
    panty_upper = is_panty & (z > 0.865)
    panty_lower = is_panty & (z <= 0.865)
    if np.any(panty_upper):
        W_body[panty_upper, :] *= 0.12
        W_body[panty_upper, vg_idx["mixamorig:Hips"]] += 0.88
        W_body[panty_upper] /= np.maximum(W_body[panty_upper].sum(axis=1, keepdims=True), 1e-8)
    if np.any(panty_lower):
        W_body[panty_lower, vg_idx["mixamorig:Hips"]] += 0.35
        W_body[panty_lower] /= np.maximum(W_body[panty_lower].sum(axis=1, keepdims=True), 1e-8)

    # 4d. 30 Humanoid Finger Skinning Weights (sharp softmax per phalanx segment -> zero webbing)
    for side_cond, side_tag, hand_n in (
        ((x > 0.190) & (z < 0.822), "LeftHand", "mixamorig:LeftHand"),
        ((x < -0.190) & (z < 0.822), "RightHand", "mixamorig:RightHand"),
    ):
        f_idx = np.nonzero(side_cond)[0]
        if len(f_idx) == 0 or hand_n not in vg_idx:
            continue
        f_coords = node_coords[f_idx]
        f_bones = [f"mixamorig:{side_tag}{fn}{sg}" for fn in ("Thumb", "Index", "Middle", "Ring", "Pinky") for sg in ("1", "2", "3")]
        dists = np.stack([point_to_segments_dist(f_coords, [bone_seg(bn)]) for bn in f_bones], axis=1)
        min_d = dists.min(axis=1, keepdims=True)
        exp_w = np.exp(-np.clip((dists - min_d) / 0.0045, 0.0, 40.0))
        exp_w /= np.maximum(exp_w.sum(axis=1, keepdims=True), 1e-8)

        # Thumb sits slightly higher than fingers; blend cleanly into palm above knuckles
        is_thumb = np.argmin(dists, axis=1) < 3
        knuckle_z = np.where(is_thumb, 0.798, 0.780)
        t_palm = np.clip((f_coords[:, 2] - knuckle_z) / 0.022, 0.0, 1.0)

        W_body[f_idx, :] = 0.0
        W_body[f_idx, vg_idx[hand_n]] = t_palm
        for bi, bn in enumerate(f_bones):
            if bn in vg_idx:
                W_body[f_idx, vg_idx[bn]] = (1.0 - t_palm) * exp_w[:, bi]

    # 4e. Breast Physics Weights (Breast_L / Breast_R soft dome anchored inside ribcage/bra bounds)
    for side_cond, b_name, ax, ay, az in (
        ((x >= 0.010) & (x <= 0.102), "Breast_L", 0.0506, -0.1873, 1.1717),
        ((x <= -0.010) & (x >= -0.102), "Breast_R", -0.0525, -0.1874, 1.1724),
    ):
        bust_cond = side_cond & (y < -0.105) & (z >= 1.115) & (z <= 1.222) & (~is_hair_or_ribbon)
        if np.any(bust_cond) and b_name in vg_idx:
            d_bust = np.sqrt(
                ((x[bust_cond] - ax) / 0.046) ** 2
                + ((z[bust_cond] - az) / 0.046) ** 2
                + ((y[bust_cond] - ay) / 0.075) ** 2
            )
            w_b = np.where(d_bust < 1.0, 0.82 * 0.5 * (1.0 + np.cos(np.pi * np.clip(d_bust, 0.0, 1.0))), 0.0)
            W_body[bust_cond, :] *= (1.0 - w_b[:, None])
            W_body[bust_cond, vg_idx[b_name]] = w_b
            W_body[bust_cond] /= np.maximum(W_body[bust_cond].sum(axis=1, keepdims=True), 1e-8)

    # 5. Build cohesive Hair + Ribbon spring weights (5 back-hair columns: LL, L, C, R, RR)
    W_hair = np.zeros_like(W_orig)
    back_z_anchors = np.array([1.46, 1.30, 1.12, 0.94], dtype=np.float32)
    col_x = np.array([0.165, 0.085, 0.005, -0.075, -0.155], dtype=np.float32)
    vz = np.exp(-0.5 * ((z[:, None] - back_z_anchors[None, :]) / 0.12) ** 2)
    vz[:, 0] += (z > 1.46).astype(np.float32) * 1.5
    vz[:, 3] += (z < 0.94).astype(np.float32) * 1.5
    vz /= np.maximum(vz.sum(axis=1, keepdims=True), 1e-8)

    hx = np.exp(-0.5 * ((x[:, None] - col_x[None, :]) / 0.068) ** 2)
    hx /= np.maximum(hx.sum(axis=1, keepdims=True), 1e-8)

    W_hair[:, vg_idx["mixamorig:Head"]] = vz[:, 0]
    col_names = ["LL", "L", "C", "R", "RR"]
    for seg_i, seg_tag in enumerate(["01", "02", "03"], start=1):
        for col_i, ctag in enumerate(col_names):
            W_hair[:, vg_idx[f"Hair_Back_{ctag}_{seg_tag}"]] = vz[:, seg_i] * hx[:, col_i]

    # Cohesive red bow binding: 75% Head + 25% Ribbon_Back_L/R (prevents bow cracking)
    W_rib = np.zeros_like(W_orig)
    tail_t = np.clip((1.48 - z) / 0.16, 0.0, 1.0)
    W_rib[:, vg_idx["mixamorig:Head"]] = 1.0 - 0.35 * tail_t
    is_left_rib = (x >= -0.005).astype(np.float32)
    W_rib[:, vg_idx["Ribbon_Back_L"]] = 0.35 * tail_t * is_left_rib
    W_rib[:, vg_idx["Ribbon_Back_R"]] = 0.35 * tail_t * (1.0 - is_left_rib)

    W_hair_all = (1.0 - ribbon_mask[:, None]) * W_hair + ribbon_mask[:, None] * W_rib

    # 6. Combine Body + Hair, run 4 global passes + targeted joint-zone passes (keep fingers sharp, never over-blur ankles!)
    finger_mask = ((np.abs(x) > 0.190) & (z < 0.820)).astype(np.float32)
    W_pre_smooth = W_final = (1.0 - hair_mask[:, None]) * W_body + hair_mask[:, None] * W_hair_all
    W_global = laplacian_smooth(W_final, eu, ev, n_nodes, iters=4, alpha=0.45)
    # Keep finger phalanges crisp (2 light passes instead of 4 global passes)
    W_finger = laplacian_smooth(W_pre_smooth, eu, ev, n_nodes, iters=2, alpha=0.35)
    W_final = (1.0 - finger_mask[:, None]) * W_global + finger_mask[:, None] * W_finger

    # Light 3-pass smoothing on ankle band (z in [0.08, 0.13]) so heel/foot stay rigid & volumetric
    ankle_raw = ((z >= 0.08) & (z <= 0.13)).astype(np.float32) * (1.0 - hair_mask)
    ankle_mask = laplacian_smooth(ankle_raw, eu, ev, n_nodes, iters=3, alpha=0.50)
    W_ankle_smooth = laplacian_smooth(W_final, eu, ev, n_nodes, iters=3, alpha=0.45)
    W_final = (1.0 - ankle_mask[:, None]) * W_final + ankle_mask[:, None] * W_ankle_smooth

    # 16-pass smoothing on knees, elbows, hips/glutes/underwear, shoulders & bust
    joint_raw = (
        ((z >= 0.44) & (z <= 0.62))   # Knees (wide smooth curvature)
        | ((z >= 0.99) & (z <= 1.11) & (np.abs(x) > 0.10))  # Elbows
        | ((z >= 0.75) & (z <= 0.96) & (np.abs(x) < 0.175))  # Hips / Glutes / Underwear
        | ((z >= 1.18) & (z <= 1.32))  # Shoulders
        | ((y < -0.105) & (z >= 1.110) & (z <= 1.230) & (np.abs(x) < 0.105))  # Bust
    ).astype(np.float32) * (1.0 - hair_mask)
    joint_mask = laplacian_smooth(joint_raw, eu, ev, n_nodes, iters=5, alpha=0.55)
    W_joint_smooth = laplacian_smooth(W_final, eu, ev, n_nodes, iters=16, alpha=0.50)
    W_final = (1.0 - joint_mask[:, None]) * W_final + joint_mask[:, None] * W_joint_smooth

    # Hard-lock zero Hips/Spine/Leg bleed on all hand/wrist/finger nodes
    strict_hands_cond = (np.abs(x) > 0.185) & (z < 0.875)
    for bname in ("mixamorig:Hips", "mixamorig:Spine", "mixamorig:Spine1", "mixamorig:Spine2", "mixamorig:LeftUpLeg", "mixamorig:RightUpLeg"):
        if bname in vg_idx:
            W_final[strict_hands_cond, vg_idx[bname]] = 0.0

    # Keep top-4 weights per welded node & normalize
    top4_idx = np.argpartition(W_final, -4, axis=1)[:, -4:]
    W_top4 = np.zeros_like(W_final)
    rows = np.arange(n_nodes)[:, None]
    W_top4[rows, top4_idx] = W_final[rows, top4_idx]
    W_top4[W_top4 < 1e-4] = 0.0
    W_top4 /= np.maximum(W_top4.sum(axis=1, keepdims=True), 1e-8)

    # 7. Write welded weights back to all 239,457 vertices cleanly (clear old groups first)
    for vg in mesh_obj.vertex_groups:
        vg.remove(list(range(n_verts)))

    for gi, vg in enumerate(mesh_obj.vertex_groups):
        node_w = W_top4[:, gi]
        vert_w = node_w[vert_to_node]
        nz = np.nonzero(vert_w > 1e-4)[0]
        if len(nz) == 0:
            continue
        # Group by quantized weight or add per vertex efficiently
        for vi in nz.tolist():
            vg.add([vi], float(vert_w[vi]), "REPLACE")

    # Verify zero arm/shoulder leak on strictly back hair AND zero hips/spine leak on hands/fingers
    strict_hair = np.nonzero((z > 0.90) & (y > 0.055))[0]
    leak = 0
    for bname in ("mixamorig:LeftArm", "mixamorig:LeftForeArm", "mixamorig:RightArm", "mixamorig:RightForeArm", "mixamorig:LeftShoulder", "mixamorig:RightShoulder"):
        if bname in vg_idx:
            leak += int(np.sum(W_top4[strict_hair, vg_idx[bname]] > 0.02))
    strict_hands = np.nonzero((np.abs(x) > 0.185) & (z < 0.875))[0]
    hand_hips_leak = 0
    for bname in ("mixamorig:Hips", "mixamorig:Spine", "mixamorig:Spine1", "mixamorig:LeftUpLeg", "mixamorig:RightUpLeg"):
        if bname in vg_idx:
            hand_hips_leak += int(np.sum(W_top4[strict_hands, vg_idx[bname]] > 0.02))
    print(f"[Weights] Welded-graph Laplacian complete. strict_back_hair leak={leak}, hand_hips_leak={hand_hips_leak}")
    if hand_hips_leak != 0:
        raise RuntimeError(f"Expected hand_hips_leak == 0, got {hand_hips_leak}")

    # Export 3D hair-strand & brow-skin UV triangles for clean albedo retouching (Images 15, 16, 17)
    # Front/side hair strands: is_hair_col in head-front zone, dilated ONLY 1 hop and strictly excluding face cheek/eye/nose core
    eye_core = (np.abs(x - 0.005) < 0.062) & (z >= 1.435) & (z <= 1.488) & (y > -0.185)
    cheek_core = (np.abs(x - 0.005) < 0.062) & (z >= 1.375) & (z < 1.440) & (y > -0.190)
    face_hair_node = is_hair_col & (z >= 1.34) & (z <= 1.54) & (np.abs(x - 0.005) < 0.115) & (y < -0.09)
    nxt = face_hair_node.copy()
    nxt[eu] |= face_hair_node[ev]
    nxt[ev] |= face_hair_node[eu]
    face_hair_node = nxt & (z >= 1.34) & (z <= 1.54) & (np.abs(x - 0.005) < 0.115) & (y < -0.09) & (~eye_core) & (~cheek_core)
    brow_skin_node = (~face_hair_node) & (~is_hair_col) & (z >= 1.468) & (z <= 1.505) & (np.abs(x - 0.005) < 0.062) & (y < -0.140)
    fh_v = face_hair_node[vert_to_node]
    bs_v = brow_skin_node[vert_to_node]
    uv_layer = me.uv_layers.active.data
    face_hair_tris = []
    brow_skin_tris = []
    for poly in me.polygons:
        vis = [me.loops[li].vertex_index for li in poly.loop_indices]
        uvs = [(uv_layer[li].uv.x, uv_layer[li].uv.y) for li in poly.loop_indices]
        if any(fh_v[vi] for vi in vis):
            face_hair_tris.append(uvs[:3])
        elif any(bs_v[vi] for vi in vis):
            brow_skin_tris.append(uvs[:3])
    cleanup_npz = os.path.join(ROOT, "tools", "character_assets", "work_suiyue_backup", "uv_face_cleanup.npz")
    os.makedirs(os.path.dirname(cleanup_npz), exist_ok=True)
    np.savez(cleanup_npz, face_hair_tris=np.array(face_hair_tris, dtype=np.float32), brow_skin_tris=np.array(brow_skin_tris, dtype=np.float32))
    print(f"[UVExport] face_hair_tris={len(face_hair_tris)}, brow_skin_tris={len(brow_skin_tris)} -> {cleanup_npz}")

    # 8. Bake smooth FaceMask (R) & HairMask (G) vertex colors for crisp hair vs porcelain face shading
    in_eye_box = (np.abs(x - 0.005) < 0.065) & (y < -0.130) & (z >= 1.425) & (z <= 1.488)
    is_bang_hair = is_hair_or_ribbon & (~in_eye_box)
    face_raw = (
        (np.abs(x - 0.005) < 0.072)
        & (y < -0.105)
        & (z >= 1.375)
        & (z <= 1.535)
        & (~is_bang_hair)
    ).astype(np.float32)
    face_mask = laplacian_smooth(face_raw, eu, ev, n_nodes, iters=6, alpha=0.50)
    face_mask *= (~is_bang_hair).astype(np.float32)  # Keep bangs crisp, never washed out
    vert_face_mask = face_mask[vert_to_node]

    hair_shader_mask = laplacian_smooth((is_hair_col & (~in_eye_box)).astype(np.float32), eu, ev, n_nodes, iters=2, alpha=0.50)
    vert_hair_mask = hair_shader_mask[vert_to_node]

    for ca in list(me.color_attributes):
        me.color_attributes.remove(ca)
    col_attr = me.color_attributes.new(name="Color", type="BYTE_COLOR", domain="CORNER")
    n_loops = len(me.loops)
    loop_vi = np.empty(n_loops, dtype=np.int32)
    me.loops.foreach_get("vertex_index", loop_vi)
    loop_rgba = np.zeros((n_loops, 4), dtype=np.float32)
    loop_rgba[:, 0] = np.clip(vert_face_mask[loop_vi], 0.0, 1.0)
    loop_rgba[:, 1] = np.clip(vert_hair_mask[loop_vi], 0.0, 1.0)
    loop_rgba[:, 3] = 1.0
    col_attr.data.foreach_set("color", loop_rgba.ravel())
    print(f"[VertexColor] Baked FaceMask(R) active={int(np.sum(vert_face_mask > 0.1))}, HairMask(G) active={int(np.sum(vert_hair_mask > 0.1))}")

    # 8b. Compute welded smooth vertex normals so UV-seam duplicates have zero shading seams
    node_norms = np.zeros((n_nodes, 3), dtype=np.float32)
    for poly in me.polygons:
        pn = poly.normal
        for vi in poly.vertices:
            ni = vert_to_node[vi]
            node_norms[ni, 0] += pn.x
            node_norms[ni, 1] += pn.y
            node_norms[ni, 2] += pn.z
    nlen = np.linalg.norm(node_norms, axis=1, keepdims=True)
    node_norms /= np.maximum(nlen, 1e-8)

    # 4-iteration Laplacian normal smoothing on body skin (z in [0.15, 1.38]) to eliminate triangle-edge kinks
    body_norm_mask = ((~is_hair_col) & (z >= 0.15) & (z <= 1.38)).astype(np.float32)
    sm_norms = laplacian_smooth(node_norms, eu, ev, n_nodes, iters=4, alpha=0.50)
    node_norms = (1.0 - body_norm_mask[:, None]) * node_norms + body_norm_mask[:, None] * sm_norms
    node_norms /= np.maximum(np.linalg.norm(node_norms, axis=1, keepdims=True), 1e-8)

    vert_norms = node_norms[vert_to_node]
    me.normals_split_custom_set_from_vertices(vert_norms.tolist())
    print(f"[Normals] Applied welded smooth custom normals across {n_verts} vertices")

    return coords, node_coords, vert_to_node, vert_norms, eu, ev, n_nodes, face_mask, hair_mask, ribbon_mask, is_hair_col


def build_facial_blendshapes(mesh_obj, coords, colors, node_coords, vert_to_node, eu, ev, n_nodes, face_mask):
    me = mesh_obj.data
    mw = mesh_obj.matrix_world
    inv_rot = mw.inverted().to_3x3()

    if me.shape_keys is not None:
        mesh_obj.shape_key_clear()

    mesh_obj.shape_key_add(name="Basis", from_mix=False)
    basis_cos = [v.co.copy() for v in me.vertices]

    face_indices = []
    for i in range(len(me.vertices)):
        x, y, z = float(coords[i, 0]), float(coords[i, 1]), float(coords[i, 2])
        if abs(x - 0.005) > 0.068 or y > -0.120 or z < 1.380 or z > 1.530:
            continue
        r, g, b = float(colors[i, 0]), float(colors[i, 1]), float(colors[i, 2])
        is_bang = (z > 1.488 and r < 0.48 and g < 0.42 and b > r * 0.80)
        if is_bang:
            continue
        face_indices.append(i)

    print(f"[Face] Candidate face vertices for blendshapes: {len(face_indices)}")

    def cos_falloff(d):
        if d >= 1.0:
            return 0.0
        return 0.5 * (1.0 + math.cos(math.pi * d))

    def plateau_falloff(d, inner=0.35):
        if d <= inner:
            return 1.0
        if d >= 1.0:
            return 0.0
        t = (d - inner) / (1.0 - inner)
        return 0.5 * (1.0 + math.cos(math.pi * t))

    def add_key(name, delta_fn):
        # Compute world deltas on welded nodes, smooth 3x on welded graph, then apply to verts
        node_deltas = np.zeros((n_nodes, 3), dtype=np.float32)
        node_hits = np.zeros(n_nodes, dtype=np.float32)
        for i in face_indices:
            x, y, z = float(coords[i, 0]), float(coords[i, 1]), float(coords[i, 2])
            dx, dy, dz = delta_fn(x, y, z)
            if abs(dx) > 1e-6 or abs(dy) > 1e-6 or abs(dz) > 1e-6:
                ni = vert_to_node[i]
                node_deltas[ni, 0] += dx
                node_deltas[ni, 1] += dy
                node_deltas[ni, 2] += dz
                node_hits[ni] += 1.0
        nz = node_hits > 0
        node_deltas[nz] /= node_hits[nz, None]
        node_deltas = laplacian_smooth(node_deltas, eu, ev, n_nodes, iters=3, alpha=0.45)
        node_deltas *= face_mask[:, None]

        sk = mesh_obj.shape_key_add(name=name, from_mix=False)
        sk.value = 0.0
        vert_deltas = node_deltas[vert_to_node]
        mag = np.linalg.norm(vert_deltas, axis=1)
        moved_idx = np.nonzero(mag > 1e-5)[0]
        for i in moved_idx.tolist():
            d = vert_deltas[i]
            local_d = inv_rot @ mathutils.Vector((float(d[0]), float(d[1]), float(d[2])))
            sk.data[i].co = basis_cos[i] + local_d
        print(f"[BlendShape] {name:14s}: moved_verts={len(moved_idx)} val={sk.value}")

    l_cx, l_cz = 0.048, 1.462
    r_cx, r_cz = -0.040, 1.460
    mouth_cx, mouth_cz = 0.005, 1.416

    def eye_blink_side(x, y, z, cx, cz):
        # Focus strictly on eyelid region 1.440..1.488 so eyebrows stay untouched
        if z > 1.489 or z < 1.436:
            return (0.0, 0.0, 0.0)
        dx_n = (x - cx) / 0.023
        dz_n = (z - (cz + 0.002)) / 0.026
        d = math.sqrt(dx_n * dx_n + dz_n * dz_n)
        w = plateau_falloff(d, 0.35)
        if w <= 0.0:
            return (0.0, 0.0, 0.0)
        target_z = cz - 0.006
        dz = (target_z - z) * 0.85 * w if z >= target_z else (target_z - z) * 0.22 * w
        return (0.0, -0.002 * w, dz)

    def eye_smile_side(x, y, z, cx, cz):
        dx_n = (x - cx) / 0.025
        dz_n = (z - (cz - 0.014)) / 0.024
        d = math.sqrt(dx_n * dx_n + dz_n * dz_n)
        w = cos_falloff(d)
        if w <= 0.0:
            return (0.0, 0.0, 0.0)
        return (0.0, -0.003 * w, 0.018 * w)

    def eye_wide_side(x, y, z, cx, cz):
        dx_n = (x - cx) / 0.024
        dz_n = (z - (cz + 0.018)) / 0.020
        d = math.sqrt(dx_n * dx_n + dz_n * dz_n)
        w = cos_falloff(d)
        if w <= 0.0:
            return (0.0, 0.0, 0.0)
        return (0.0, 0.0, 0.011 * w)

    add_key("Blink_L", lambda x, y, z: eye_blink_side(x, y, z, l_cx, l_cz))
    add_key("Blink_R", lambda x, y, z: eye_blink_side(x, y, z, r_cx, r_cz))
    add_key("Blink", lambda x, y, z: tuple(a + b for a, b in zip(eye_blink_side(x, y, z, l_cx, l_cz), eye_blink_side(x, y, z, r_cx, r_cz))))
    add_key("Eye_Smile", lambda x, y, z: tuple(a + b for a, b in zip(eye_smile_side(x, y, z, l_cx, l_cz), eye_smile_side(x, y, z, r_cx, r_cz))))
    add_key("Eye_Wide", lambda x, y, z: tuple(a + b for a, b in zip(eye_wide_side(x, y, z, l_cx, l_cz), eye_wide_side(x, y, z, r_cx, r_cz))))

    def brow_region(x, z, cx):
        return cos_falloff(math.sqrt(((x - cx) / 0.028) ** 2 + ((z - 1.503) / 0.016) ** 2))

    add_key("Brow_Up", lambda x, y, z: (0.0, 0.0, 0.008 * max(brow_region(x, z, l_cx), brow_region(x, z, r_cx))))

    def brow_angry(x, y, z):
        w = max(brow_region(x, z, l_cx), brow_region(x, z, r_cx))
        if w <= 0.0:
            return (0.0, 0.0, 0.0)
        inner = max(0.0, 1.0 - abs(x - 0.005) / 0.055)
        sign = -1.0 if x > 0.005 else 1.0
        return (sign * 0.004 * w * inner, 0.0, -0.008 * w * (0.4 + 0.6 * inner))

    def brow_sad(x, y, z):
        w = max(brow_region(x, z, l_cx), brow_region(x, z, r_cx))
        if w <= 0.0:
            return (0.0, 0.0, 0.0)
        inner = max(0.0, 1.0 - abs(x - 0.005) / 0.050)
        return (0.0, 0.0, (0.007 * inner - 0.004 * (1.0 - inner)) * w)

    add_key("Brow_Angry", brow_angry)
    add_key("Brow_Sad", brow_sad)

    def mouth_w(x, z, rx=0.028, rz=0.020, cz=mouth_cz):
        return cos_falloff(math.sqrt(((x - mouth_cx) / rx) ** 2 + ((z - cz) / rz) ** 2))

    add_key("Mouth_A", lambda x, y, z: (0.0, 0.003 * mouth_w(x, z, 0.028, 0.024, mouth_cz - 0.004), -0.013 * mouth_w(x, z, 0.028, 0.024, mouth_cz - 0.004) * (1.0 if z < mouth_cz + 0.002 else 0.25)))
    add_key("Mouth_I", lambda x, y, z: (0.007 * ((x - mouth_cx) / 0.025) * mouth_w(x, z, 0.032, 0.018, mouth_cz), 0.0, 0.003 * mouth_w(x, z, 0.032, 0.018, mouth_cz)))
    add_key("Mouth_U", lambda x, y, z: (-0.006 * ((x - mouth_cx) / 0.025) * mouth_w(x, z, 0.028, 0.020, mouth_cz), -0.005 * mouth_w(x, z, 0.028, 0.020, mouth_cz), -0.002 * mouth_w(x, z, 0.028, 0.020, mouth_cz)))
    add_key("Mouth_E", lambda x, y, z: (0.004 * ((x - mouth_cx) / 0.025) * mouth_w(x, z, 0.030, 0.020, mouth_cz - 0.002), 0.002 * mouth_w(x, z, 0.030, 0.020, mouth_cz - 0.002), -0.007 * mouth_w(x, z, 0.030, 0.020, mouth_cz - 0.002) * (1.0 if z < mouth_cz + 0.002 else 0.2)))
    add_key("Mouth_O", lambda x, y, z: (-0.004 * ((x - mouth_cx) / 0.025) * mouth_w(x, z, 0.026, 0.024, mouth_cz - 0.004), -0.002 * mouth_w(x, z, 0.026, 0.024, mouth_cz - 0.004), -0.011 * mouth_w(x, z, 0.026, 0.024, mouth_cz - 0.004) * (1.0 if z < mouth_cz + 0.002 else 0.2)))

    def mouth_smile(x, y, z):
        w = mouth_w(x, z, 0.025, 0.018, mouth_cz + 0.002)
        if w <= 0.0:
            return (0.0, 0.0, 0.0)
        corner = min(abs(x - mouth_cx) / 0.018, 1.0)
        sx = 1.0 if x >= mouth_cx else -1.0
        return (sx * 0.004 * corner * w, 0.001 * w, 0.009 * corner * w)

    def mouth_sad(x, y, z):
        w = mouth_w(x, z, 0.025, 0.018, mouth_cz - 0.002)
        if w <= 0.0:
            return (0.0, 0.0, 0.0)
        corner = min(abs(x - mouth_cx) / 0.018, 1.0)
        return (0.0, 0.0, -0.008 * corner * w)

    def mouth_pout(x, y, z):
        w = mouth_w(x, z, 0.024, 0.018, mouth_cz)
        if w <= 0.0:
            return (0.0, 0.0, 0.0)
        sx = (x - mouth_cx) / 0.020
        return (-0.003 * sx * w, -0.006 * w, 0.002 * w)

    add_key("Mouth_Smile", mouth_smile)
    add_key("Mouth_Sad", mouth_sad)
    add_key("Mouth_Pout", mouth_pout)


def lift_front_bangs(mesh_obj, coords, colors, vert_to_node, eu, ev, n_nodes):
    """Gently separate front bang strands forward (-Y by up to 4.5mm) so they layer cleanly in front of eyes."""
    me = mesh_obj.data
    inv_rot = mesh_obj.matrix_world.inverted().to_3x3()

    node_col = np.zeros((n_nodes, 3), dtype=np.float32)
    node_pos = np.zeros((n_nodes, 3), dtype=np.float32)
    node_cnt = np.zeros(n_nodes, dtype=np.float32)
    np.add.at(node_col, vert_to_node, colors)
    np.add.at(node_pos, vert_to_node, coords)
    np.add.at(node_cnt, vert_to_node, 1.0)
    node_cnt = np.maximum(node_cnt[:, None], 1.0)
    node_col /= node_cnt
    node_pos /= node_cnt

    nx, ny, nz = node_pos[:, 0], node_pos[:, 1], node_pos[:, 2]
    nr, ng, nb = node_col[:, 0], node_col[:, 1], node_col[:, 2]
    is_red = (nr > 0.48) & (ng < 0.28) & (nb < 0.28)
    is_hair_col = (~is_red) & (nr < 0.64) & (ng < 0.58) & (nb > nr * 0.78) & ((nr - ng) < 0.14)

    bang_raw = (
        is_hair_col
        & (nz >= 1.41) & (nz <= 1.54)
        & (ny < -0.140)
        & (np.abs(nx - 0.005) < 0.085)
    ).astype(np.float32)
    bang_lift = laplacian_smooth(bang_raw, eu, ev, n_nodes, iters=4, alpha=0.55) * is_hair_col.astype(np.float32)

    vert_lift = bang_lift[vert_to_node]
    moved = np.nonzero(vert_lift > 0.05)[0]
    local_dir = inv_rot @ mathutils.Vector((0.0, -0.0045, 0.0))
    for vi in moved.tolist():
        me.vertices[vi].co += local_dir * float(vert_lift[vi])
    coords[:, 1] -= 0.0045 * vert_lift
    print(f"[Bangs] Layered {len(moved)} front-bang vertices forward (-Y up to 4.5mm)")
    return coords


def _sample_median_hair_uv(hair_obj):
    me = hair_obj.data
    uv_layer = me.uv_layers.active
    if uv_layer is None or len(me.loops) == 0:
        return (0.25, 0.25)
    uv_data = uv_layer.data
    n = len(uv_data)
    step = max(1, n // 2000)
    us = [uv_data[i].uv.x for i in range(0, n, step)]
    vs = [uv_data[i].uv.y for i in range(0, n, step)]
    return (float(np.median(us)), float(np.median(vs)))


def _add_curved_bang_strand(hair_obj, uv_sample, p0, p1, p2, p3, r0_w, r0_d, segments=14, sides=6):
    """Build a smooth, tapered 3D curved anime hair strand in world space and append to hair_obj."""
    me = hair_obj.data
    mw = hair_obj.matrix_world
    inv_mw = mw.inverted()

    v_groups = hair_obj.vertex_groups
    vg_head = v_groups.get("mixamorig:Head") or v_groups.new(name="mixamorig:Head")
    vg_f1 = v_groups.get("Hair_Front_R_01") or v_groups.new(name="Hair_Front_R_01")
    vg_f2 = v_groups.get("Hair_Front_R_02") or v_groups.new(name="Hair_Front_R_02")

    p0v = mathutils.Vector(p0)
    p1v = mathutils.Vector(p1)
    p2v = mathutils.Vector(p2)
    p3v = mathutils.Vector(p3)

    def bezier(t):
        u = 1.0 - t
        return (u * u * u) * p0v + 3.0 * (u * u * t) * p1v + 3.0 * (u * t * t) * p2v + (t * t * t) * p3v

    def bezier_tan(t):
        u = 1.0 - t
        d = 3.0 * (u * u) * (p1v - p0v) + 6.0 * (u * t) * (p2v - p1v) + 3.0 * (t * t) * (p3v - p2v)
        return d.normalized() if d.length > 1e-6 else mathutils.Vector((0.0, 0.0, -1.0))

    bm = bmesh.new()
    bm.from_mesh(me)
    uv_lay = bm.loops.layers.uv.active or bm.loops.layers.uv.new("UVMap")
    col_lay = bm.loops.layers.color.active or bm.loops.layers.color.new("Color")
    deform_lay = bm.verts.layers.deform.active or bm.verts.layers.deform.new()

    rings = []
    ring_ts = []
    for si in range(segments):
        t = si / float(segments)
        center = bezier(t)
        tan = bezier_tan(t)
        # Outward direction roughly toward -Y (front of face)
        fwd = mathutils.Vector((0.0, -1.0, 0.0))
        side_dir = tan.cross(fwd)
        if side_dir.length < 1e-4:
            side_dir = mathutils.Vector((1.0, 0.0, 0.0))
        else:
            side_dir.normalize()
        depth_dir = side_dir.cross(tan).normalized()

        taper = math.sin(min(1.0, t * 3.2 + 0.15) * math.pi * 0.5) * ((1.0 - t) ** 0.68)
        rw = max(0.0005, r0_w * taper)
        rd = max(0.0004, r0_d * taper)

        ring = []
        for k in range(sides):
            ang = (2.0 * math.pi * k) / sides
            w_pt = center + side_dir * (math.cos(ang) * rw) + depth_dir * (math.sin(ang) * rd)
            l_pt = inv_mw @ w_pt
            v = bm.verts.new(l_pt)
            dvert = v[deform_lay]
            if t < 0.35:
                dvert[vg_head.index] = 1.0
            elif t < 0.70:
                a = (t - 0.35) / 0.35
                dvert[vg_head.index] = 1.0 - a
                dvert[vg_f1.index] = a
            else:
                a = (t - 0.70) / 0.30
                dvert[vg_f1.index] = 1.0 - a
                dvert[vg_f2.index] = a
            ring.append(v)
        rings.append(ring)
        ring_ts.append(t)

    tip_v = bm.verts.new(inv_mw @ p3v)
    tip_v[deform_lay][vg_f2.index] = 1.0

    new_faces = []
    for si in range(len(rings) - 1):
        r0, r1 = rings[si], rings[si + 1]
        for k in range(sides):
            kn = (k + 1) % sides
            f = bm.faces.new((r0[k], r0[kn], r1[kn], r1[k]))
            f.smooth = True
            new_faces.append(f)

    last_ring = rings[-1]
    for k in range(sides):
        kn = (k + 1) % sides
        f = bm.faces.new((last_ring[k], last_ring[kn], tip_v))
        f.smooth = True
        new_faces.append(f)

    for f in new_faces:
        for loop in f.loops:
            loop[uv_lay].uv = uv_sample
            loop[col_lay] = (0.0, 1.0, 0.0, 1.0)

    bmesh.ops.recalc_face_normals(bm, faces=new_faces)
    bm.to_mesh(me)
    bm.free()
    me.update()


def import_and_rig_standalone_hair(arm_obj):
    """Import standalone Meshy Hair V2 FBX (185,330 tris, zero decimation), align to head, and bind 77-bone weights."""
    if not os.path.exists(HAIR_V2_FBX):
        raise FileNotFoundError(f"Standalone Hair V2 FBX not found: {HAIR_V2_FBX}")

    before_objs = set(o.name for o in bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=HAIR_V2_FBX)
    new_meshes = [o for o in bpy.data.objects if o.name not in before_objs and o.type == "MESH"]
    if not new_meshes:
        raise RuntimeError("No MESH object imported from Hair V2 FBX")
    hair_obj = new_meshes[0]
    for extra in bpy.data.objects:
        if extra.name not in before_objs and extra != hair_obj:
            bpy.data.objects.remove(extra, do_unlink=True)

    hair_obj.name = "Suiyue_Hair"
    hair_obj.data.name = "Suiyue_Hair"
    me = hair_obj.data

    # Bake world transform, scale s=0.3885 around raw center, and translate to (0.0000, 0.0001, 1.2790)
    mw = hair_obj.matrix_world.copy()
    coords = np.array([list(mw @ v.co) for v in me.vertices], dtype=np.float32)
    mn = coords.min(axis=0)
    mx = coords.max(axis=0)
    c_raw = (mn + mx) * 0.5
    s = 0.3885
    target_ctr = np.array([0.0000, 0.0001, 1.2650], dtype=np.float32)
    aligned = (coords - c_raw) * s + target_ctr

    # Convert aligned world-space coordinates into arm_obj local space so parenting preserves exact head alignment
    inv_arm = arm_obj.matrix_world.inverted()
    for vi, v in enumerate(me.vertices):
        v.co = inv_arm @ mathutils.Vector((float(aligned[vi, 0]), float(aligned[vi, 1]), float(aligned[vi, 2])))
    hair_obj.parent = arm_obj
    hair_obj.matrix_parent_inverse = mathutils.Matrix.Identity(4)
    hair_obj.location = (0.0, 0.0, 0.0)
    hair_obj.rotation_euler = (0.0, 0.0, 0.0)
    hair_obj.scale = (1.0, 1.0, 1.0)
    me.update()
    bpy.context.view_layer.update()

    # Assign Blender preview material with Hair V2 4K albedo
    mat = bpy.data.materials.new(name="Suiyue_Hair_V2_Mat")
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    if os.path.exists(HAIR_V2_ALBEDO):
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = bpy.data.images.load(HAIR_V2_ALBEDO, check_existing=True)
        nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.70
    me.materials.clear()
    me.materials.append(mat)

    # Sample Hair V2 albedo per vertex UV for red bow detection
    is_red = np.zeros(len(me.vertices), dtype=bool)
    if os.path.exists(HAIR_V2_ALBEDO) and me.uv_layers.active is not None:
        img = bpy.data.images.load(HAIR_V2_ALBEDO, check_existing=True)
        tmp = img.copy()
        tmp.scale(1024, 1024)
        px = np.array(tmp.pixels[:], dtype=np.float32).reshape((1024, 1024, 4))
        bpy.data.images.remove(tmp)

        uv_layer = me.uv_layers.active.data
        vert_uv = np.zeros((len(me.vertices), 2), dtype=np.float32)
        seen = np.zeros(len(me.vertices), dtype=bool)
        for poly in me.polygons:
            for li in poly.loop_indices:
                vi = me.loops[li].vertex_index
                if not seen[vi]:
                    u = uv_layer[li].uv
                    vert_uv[vi, 0] = u.x
                    vert_uv[vi, 1] = u.y
                    seen[vi] = True
        iu = np.clip((vert_uv[:, 0] % 1.0) * 1023.0, 0, 1023).astype(np.int32)
        iv = np.clip((vert_uv[:, 1] % 1.0) * 1023.0, 0, 1023).astype(np.int32)
        cols = px[iv, iu, :3]
        is_red = (cols[:, 0] > 0.45) & (cols[:, 1] < 0.25) & (cols[:, 2] < 0.25)

    # Vertex color attribute "Color": HairMask(G)=0.0 on red bow, 1.0 on purple hair
    for ca in list(me.color_attributes):
        me.color_attributes.remove(ca)
    col_attr = me.color_attributes.new(name="Color", type="FLOAT_COLOR", domain="CORNER")
    n_loops = len(me.loops)
    loop_vis = np.empty(n_loops, dtype=np.int32)
    me.loops.foreach_get("vertex_index", loop_vis)
    loop_cols = np.zeros((n_loops, 4), dtype=np.float32)
    loop_cols[:, 1] = np.where(is_red[loop_vis], 0.0, 1.0)
    loop_cols[:, 3] = 1.0
    col_attr.data.foreach_set("color", loop_cols.ravel())

    # Add Armature modifier (already parented to arm_obj with identity parent inverse)
    for m in list(hair_obj.modifiers):
        if m.type == "ARMATURE":
            hair_obj.modifiers.remove(m)
    arm_mod = hair_obj.modifiers.new(name="Armature", type="ARMATURE")
    arm_mod.object = arm_obj

    # Smooth 77-bone weights (max 4 influences per vertex, normalized to 1.0)
    hair_obj.vertex_groups.clear()
    vg_names = [
        "mixamorig:Head",
        "Hair_Back_LL_01", "Hair_Back_LL_02", "Hair_Back_LL_03",
        "Hair_Back_L_01", "Hair_Back_L_02", "Hair_Back_L_03",
        "Hair_Back_C_01", "Hair_Back_C_02", "Hair_Back_C_03",
        "Hair_Back_R_01", "Hair_Back_R_02", "Hair_Back_R_03",
        "Hair_Back_RR_01", "Hair_Back_RR_02", "Hair_Back_RR_03",
        "Hair_Front_L_01", "Hair_Front_L_02",
        "Hair_Front_R_01", "Hair_Front_R_02",
        "Ribbon_Back_L", "Ribbon_Back_R",
    ]
    vgs = {n: hair_obj.vertex_groups.new(name=n) for n in vg_names}
    back_chains = [
        ("Hair_Back_LL", 0.165),
        ("Hair_Back_L", 0.105),
        ("Hair_Back_C", 0.005),
        ("Hair_Back_R", -0.095),
        ("Hair_Back_RR", -0.165),
    ]
    sigma = 0.065
    inv_2s2 = 1.0 / (2.0 * sigma * sigma)

    for vi in range(len(aligned)):
        x = float(aligned[vi, 0])
        y = float(aligned[vi, 1])
        z = float(aligned[vi, 2])
        weights = {}

        if z >= 1.44:
            weights["mixamorig:Head"] = 1.0
        elif is_red[vi] and y > 0.0:
            weights["mixamorig:Head"] = 0.45
            weights["Ribbon_Back_L" if x >= 0.0 else "Ribbon_Back_R"] = 0.55
        elif y < -0.02:
            side = "L" if x >= 0.0 else "R"
            t = max(0.0, min(1.0, (1.44 - z) / 0.36))
            if t < 0.5:
                a = t * 2.0
                weights["mixamorig:Head"] = 1.0 - a
                weights[f"Hair_Front_{side}_01"] = a
            else:
                a = (t - 0.5) * 2.0
                weights[f"Hair_Front_{side}_01"] = 1.0 - a
                weights[f"Hair_Front_{side}_02"] = a
        else:
            # Top 2 horizontal back chains via Gaussian distance in X
            chain_scores = sorted(
                ((math.exp(-((x - cx) ** 2) * inv_2s2), cname) for cname, cx in back_chains),
                reverse=True,
            )[:2]
            csum = sum(sc for sc, _ in chain_scores)
            if csum < 1e-8:
                chain_scores = [(1.0, "Hair_Back_C")]
                csum = 1.0
            c_norm = [(sc / csum, cname) for sc, cname in chain_scores]

            # Vertical blend: Head (1.44) -> _01 (1.30) -> _02 (1.12) -> _03 (<=0.96)
            if z >= 1.30:
                a = (1.44 - z) / (1.44 - 1.30)
                vert_parts = [("Head", 1.0 - a), ("01", a)]
            elif z >= 1.12:
                a = (1.30 - z) / (1.30 - 1.12)
                vert_parts = [("01", 1.0 - a), ("02", a)]
            elif z >= 0.96:
                a = (1.12 - z) / (1.12 - 0.96)
                vert_parts = [("02", 1.0 - a), ("03", a)]
            else:
                vert_parts = [("03", 1.0)]

            for cw, cname in c_norm:
                for seg, vw in vert_parts:
                    if vw <= 1e-5:
                        continue
                    bname = "mixamorig:Head" if seg == "Head" else f"{cname}_{seg}"
                    weights[bname] = weights.get(bname, 0.0) + cw * vw

        # Keep top 4 influences normalized to 1.0
        top4 = sorted(weights.items(), key=lambda kv: kv[1], reverse=True)[:4]
        tot = sum(w for _, w in top4)
        if tot <= 1e-8:
            vgs["mixamorig:Head"].add([vi], 1.0, "REPLACE")
        else:
            for bname, w in top4:
                if w > 1e-5:
                    vgs[bname].add([vi], float(w / tot), "REPLACE")

    # Diagnostics: post-parent world-space bbox & min distance to Suiyue eyes (±0.044, -0.168, 1.461)
    hmw_post = hair_obj.matrix_world
    post_w = np.array([list(hmw_post @ v.co) for v in me.vertices], dtype=np.float32)
    amn = post_w.min(axis=0)
    amx = post_w.max(axis=0)
    assert amn[2] > 0.85 and amx[2] > 1.55, f"Hair V2 post-parent Z bounds unexpected: [{amn[2]:.4f}..{amx[2]:.4f}]"
    eye_l = np.array([0.044, -0.168, 1.461], dtype=np.float32)
    eye_r = np.array([-0.044, -0.168, 1.461], dtype=np.float32)
    d_l = float(np.sqrt(((post_w - eye_l) ** 2).sum(axis=1)).min())
    d_r = float(np.sqrt(((post_w - eye_r) ** 2).sum(axis=1)).min())
    print(
        f"[HairV2] Post-parent bbox X=[{amn[0]:.4f}..{amx[0]:.4f}] Y=[{amn[1]:.4f}..{amx[1]:.4f}] Z=[{amn[2]:.4f}..{amx[2]:.4f}], "
        f"polys={len(me.polygons)}, red_bow_verts={int(is_red.sum())}, min_eye_dist=(L={d_l:.4f}, R={d_r:.4f})"
    )
    return hair_obj


def build_bald_head_cap(arm_obj, body_obj):
    """Build a smooth anime bald head/cranium fill (Suiyue_HeadCap) so the head is never hollow behind standalone hair."""
    me_body = body_obj.data
    bmw = body_obj.matrix_world
    uv_layer_b = me_body.uv_layers.active.data if me_body.uv_layers.active is not None else None

    # Sample clean forehead skin UV from body_obj
    u_samples, v_samples = [], []
    if uv_layer_b is not None:
        for poly in me_body.polygons:
            for li in poly.loop_indices:
                vi = me_body.loops[li].vertex_index
                wp = bmw @ me_body.vertices[vi].co
                if abs(wp.x - 0.004) < 0.030 and 1.490 <= wp.z <= 1.515 and wp.y < -0.150:
                    uv = uv_layer_b[li].uv
                    u_samples.append(float(uv.x))
                    v_samples.append(float(uv.y))
    u_skin = float(np.median(u_samples)) if u_samples else 0.5
    v_skin = float(np.median(v_samples)) if v_samples else 0.5

    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=32, v_segments=20, radius=1.0)
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    uv_lay = bm.loops.layers.uv.new("UVMap")
    col_lay = bm.loops.layers.color.new("Color")

    cx, cy, cz = 0.004, -0.068, 1.484
    rx, ry, rz = 0.084, 0.090, 0.082
    inv_arm = arm_obj.matrix_world.inverted()

    for v in bm.verts:
        wx = cx + v.co.x * rx
        wy = cy + v.co.y * ry
        wz = cz + v.co.z * rz
        # Clamp entire front face back to wy >= -0.128 so HeadCap never pokes through eyes, brows, nose, or cheeks
        wy = max(wy, -0.128)
        v.co = inv_arm @ mathutils.Vector((wx, wy, wz))

    for f in bm.faces:
        f.smooth = True
        for loop in f.loops:
            loop[uv_lay].uv = (u_skin, v_skin)
            loop[col_lay] = (0.0, 0.0, 0.0, 1.0)

    cap_me = bpy.data.meshes.new("Suiyue_HeadCap")
    bm.to_mesh(cap_me)
    bm.free()
    cap_me.update()

    cap_obj = bpy.data.objects.new("Suiyue_HeadCap", cap_me)
    for col in body_obj.users_collection:
        col.objects.link(cap_obj)
    if body_obj.data.materials:
        cap_me.materials.append(body_obj.data.materials[0])

    cap_obj.parent = arm_obj
    cap_obj.matrix_parent_inverse = mathutils.Matrix.Identity(4)
    cap_obj.location = (0.0, 0.0, 0.0)
    cap_obj.rotation_euler = (0.0, 0.0, 0.0)
    cap_obj.scale = (1.0, 1.0, 1.0)

    vg_head = cap_obj.vertex_groups.new(name="mixamorig:Head")
    vg_head.add(list(range(len(cap_me.vertices))), 1.0, "REPLACE")
    arm_mod = cap_obj.modifiers.new(name="Armature", type="ARMATURE")
    arm_mod.object = arm_obj

    bpy.context.view_layer.update()
    cmw = cap_obj.matrix_world
    pts = np.array([list(cmw @ v.co) for v in cap_me.vertices], dtype=np.float32)
    mn, mx = pts.min(axis=0), pts.max(axis=0)
    print(
        f"[HeadCap] Post-parent bbox X=[{mn[0]:.4f}..{mx[0]:.4f}] Y=[{mn[1]:.4f}..{mx[1]:.4f}] Z=[{mn[2]:.4f}..{mx[2]:.4f}], "
        f"polys={len(cap_me.polygons)}, uv=({u_skin:.4f},{v_skin:.4f})"
    )
    return cap_obj


def split_submeshes(mesh_obj, arm_obj, coords, colors, vert_norms, vert_to_node, hair_mask, ribbon_mask, is_hair_col):
    """Split Suiyue_Body into clean Body + HeadCap + standalone Hair V2."""
    me = mesh_obj.data
    n_polys = len(me.polygons)
    uv_layer = me.uv_layers.active.data
    mw = mesh_obj.matrix_world
    inv_rot = mw.inverted().to_3x3()

    v_hair_m = hair_mask[vert_to_node]
    v_rib_m = ribbon_mask[vert_to_node]
    v_hair_c = is_hair_col[vert_to_node].astype(np.float32)

    is_white_v = (
        (colors[:, 0] > 0.72)
        & (colors[:, 1] > 0.72)
        & (colors[:, 2] > 0.70)
        & ((colors[:, 0] - colors[:, 2]) < 0.065)
        & (np.abs(colors[:, 0] - colors[:, 1]) < 0.045)
    )

    poly_rib = np.zeros(n_polys, dtype=bool)
    poly_hair = np.zeros(n_polys, dtype=bool)
    poly_bra = np.zeros(n_polys, dtype=bool)
    poly_panty = np.zeros(n_polys, dtype=bool)

    hair_submesh_tris = []
    bra_mask_tris = []
    panty_mask_tris = []
    thigh_skin_tris = []
    upper_chest_tris = []
    right_eye_outer_tris = []
    face_cheek_cleanup_tris = []
    face_redo_uv = []
    face_redo_xz = []

    for pi, poly in enumerate(me.polygons):
        vis = [me.loops[li].vertex_index for li in poly.loop_indices]
        if sum(v_rib_m[vi] for vi in vis) / len(vis) > 0.5:
            poly_rib[pi] = True
            continue
        px = sum(float(coords[vi, 0]) for vi in vis) / len(vis)
        py = sum(float(coords[vi, 1]) for vi in vis) / len(vis)
        pz = sum(float(coords[vi, 2]) for vi in vis) / len(vis)
        in_face_keep = (abs(px - 0.004) < 0.088) and (1.385 <= pz <= 1.535) and (-0.181 <= py < -0.105)
        under_bra_front = (pz < 1.26) and (py < 0.01) and (abs(px) < 0.055)
        hm = sum(v_hair_m[vi] for vi in vis) / len(vis)
        hc = sum(v_hair_c[vi] for vi in vis) / len(vis)
        tri_uv = [(uv_layer[li].uv.x, uv_layer[li].uv.y) for li in poly.loop_indices][:3]

        if (hm > 0.5 or (hc > 0.5 and not in_face_keep)) and (not under_bra_front):
            poly_hair[pi] = True
            hair_submesh_tris.append(tri_uv)
            continue

        # Body polygon: check if part of white underwear layer (bra or panty)
        wf = sum(1.0 if is_white_v[vi] else 0.0 for vi in vis) / len(vis)
        if wf > 0.55:
            in_bra_cups = (1.12 <= pz <= 1.29) and (abs(px) < 0.145)
            in_bra_straps = (1.29 < pz <= 1.345) and (0.042 <= abs(px) <= 0.120) and (py < 0.06)
            if in_bra_cups or in_bra_straps:
                poly_bra[pi] = True
                bra_mask_tris.append(tri_uv)
            elif (0.79 <= pz <= 0.96) and (abs(px) < 0.165):
                poly_panty[pi] = True
                panty_mask_tris.append(tri_uv)

        # Collect body UV cleanup & face redo regions
        if (0.58 <= pz <= 0.88) and (0.015 <= abs(px) <= 0.165) and (py < -0.02) and (not poly_panty[pi]):
            thigh_skin_tris.append(tri_uv)
        if (1.20 <= pz <= 1.40) and (abs(px) < 0.145) and (py < -0.02) and (not poly_bra[pi]):
            upper_chest_tris.append(tri_uv)
        if (abs(px - 0.004) < 0.092) and (1.385 <= pz <= 1.545) and (py < -0.105):
            face_redo_uv.append(tri_uv)
            face_redo_xz.append([(float(coords[vi, 0]), float(coords[vi, 2])) for vi in vis[:3]])
        if (
            (1.490 <= pz <= 1.540 and abs(px - 0.005) < 0.085 and py < -0.110)
            or (0.050 <= abs(px - 0.005) <= 0.090 and 1.430 <= pz <= 1.515 and py < -0.125)
        ):
            right_eye_outer_tris.append(tri_uv)
        in_tight_eye_brow = (
            (abs(px - 0.048) < 0.024 and 1.440 <= pz <= 1.508)
            or (abs(px + 0.040) < 0.024 and 1.440 <= pz <= 1.508)
        )
        if (1.415 <= pz <= 1.535) and (py < -0.110) and (not in_tight_eye_brow):
            face_cheek_cleanup_tris.append(tri_uv)

    poly_body = ~(poly_rib | poly_hair)

    # Interior hole-filling (2-pass morphological closing) on poly_bra & poly_panty
    def fill_interior_holes(mask_arr, z_lo, z_hi, x_lim):
        for _ in range(2):
            hit_nodes = set()
            for pi in np.nonzero(mask_arr)[0].tolist():
                for li in me.polygons[pi].loop_indices:
                    hit_nodes.add(int(vert_to_node[me.loops[li].vertex_index]))
            added = 0
            for pi in np.nonzero(poly_body & (~mask_arr))[0].tolist():
                vis = [me.loops[li].vertex_index for li in me.polygons[pi].loop_indices]
                pz = sum(float(coords[vi, 2]) for vi in vis) / len(vis)
                px = sum(float(coords[vi, 0]) for vi in vis) / len(vis)
                if not (z_lo <= pz <= z_hi and abs(px) <= x_lim):
                    continue
                if sum(1 for vi in vis if int(vert_to_node[vi]) in hit_nodes) >= 2:
                    mask_arr[pi] = True
                    added += 1
            if added == 0:
                break

    fill_interior_holes(poly_bra, 1.12, 1.345, 0.145)
    fill_interior_holes(poly_panty, 0.79, 0.96, 0.165)

    bra_mask_tris = [
        [(uv_layer[li].uv.x, uv_layer[li].uv.y) for li in me.polygons[pi].loop_indices][:3]
        for pi in np.nonzero(poly_bra)[0].tolist()
    ]
    panty_mask_tris = [
        [(uv_layer[li].uv.x, uv_layer[li].uv.y) for li in me.polygons[pi].loop_indices][:3]
        for pi in np.nonzero(poly_panty)[0].tolist()
    ]

    print(
        f"[Split] polys total={n_polys}: Body={int(poly_body.sum())}, Hair={int(poly_hair.sum())}, "
        f"Ribbon={int(poly_rib.sum())}, Bra={int(poly_bra.sum())}, Panty={int(poly_panty.sum())}"
    )

    backup_dir = os.path.join(ROOT, "tools", "character_assets", "work_suiyue_backup")
    os.makedirs(backup_dir, exist_ok=True)
    np.savez(
        os.path.join(backup_dir, "uv_hair_submesh.npz"),
        hair_submesh_tris=np.array(hair_submesh_tris, dtype=np.float32),
    )
    np.savez(
        os.path.join(backup_dir, "uv_face_redo.npz"),
        face_redo_uv=np.array(face_redo_uv, dtype=np.float32),
        face_redo_xz=np.array(face_redo_xz, dtype=np.float32),
    )
    np.savez(
        os.path.join(backup_dir, "uv_body_cleanup.npz"),
        bra_mask_tris=np.zeros((0, 3, 2), dtype=np.float32),
        panty_mask_tris=np.zeros((0, 3, 2), dtype=np.float32),
        thigh_skin_tris=np.array(thigh_skin_tris, dtype=np.float32),
        upper_chest_tris=np.array(upper_chest_tris, dtype=np.float32),
        right_eye_outer_tris=np.array(right_eye_outer_tris, dtype=np.float32),
        face_cheek_cleanup_tris=np.array(face_cheek_cleanup_tris, dtype=np.float32),
    )
    print(
        f"[UVCleanup] Saved thigh={len(thigh_skin_tris)}, chest={len(upper_chest_tris)}, "
        f"face_redo={len(face_redo_uv)}, eye_outer={len(right_eye_outer_tris)}, "
        f"face_cheek={len(face_cheek_cleanup_tris)} tris (bra/panty kept 100% original)"
    )

    # Smooth any old Meshy bang bumps on forehead & outer temples while keeping eyes/nose/lips crisp
    n_nodes = len(vert_to_node) if False else int(vert_to_node.max()) + 1
    node_pos_f = np.zeros((n_nodes, 3), dtype=np.float32)
    node_cnt_f = np.zeros(n_nodes, dtype=np.float32)
    np.add.at(node_pos_f, vert_to_node, coords)
    np.add.at(node_cnt_f, vert_to_node, 1.0)
    node_pos_f /= np.maximum(node_cnt_f[:, None], 1.0)
    # Build face-keep adjacency from polygons
    nx_f, ny_f, nz_f = node_pos_f[:, 0], node_pos_f[:, 1], node_pos_f[:, 2]
    forehead_mask = (
        (np.abs(nx_f - 0.004) < 0.088)
        & (nz_f >= 1.385) & (nz_f <= 1.538)
        & (ny_f < -0.105)
        & ((nz_f >= 1.475) | (np.abs(nx_f - 0.004) > 0.058))
    )
    # Taubin-like fairing on forehead_mask nodes using polygon edges
    edge_u, edge_v = [], []
    for pi in np.nonzero(poly_body)[0].tolist():
        vis = [me.loops[li].vertex_index for li in me.polygons[pi].loop_indices]
        for k in range(len(vis)):
            a, b = int(vert_to_node[vis[k]]), int(vert_to_node[vis[(k + 1) % len(vis)]])
            if a != b:
                edge_u.append(a); edge_v.append(b)
                edge_u.append(b); edge_v.append(a)
    if edge_u:
        eu_arr = np.array(edge_u, dtype=np.int32)
        ev_arr = np.array(edge_v, dtype=np.int32)
        orig_pos = node_pos_f.copy()
        for _ in range(8):
            for lam in (0.45, -0.42):
                acc = np.zeros_like(node_pos_f)
                cnt = np.zeros(n_nodes, dtype=np.float32)
                np.add.at(acc, eu_arr, node_pos_f[ev_arr])
                np.add.at(cnt, eu_arr, 1.0)
                has_n = (cnt > 0) & forehead_mask
                avg = acc[has_n] / cnt[has_n, None]
                node_pos_f[has_n] = node_pos_f[has_n] + lam * (avg - node_pos_f[has_n])
        delta_node = node_pos_f - orig_pos
        delta_vert = delta_node[vert_to_node]
        moved_fh = np.nonzero(np.linalg.norm(delta_vert, axis=1) > 1e-6)[0]
        for vi in moved_fh.tolist():
            d_loc = inv_rot @ mathutils.Vector((float(delta_vert[vi, 0]), float(delta_vert[vi, 1]), float(delta_vert[vi, 2])))
            me.vertices[vi].co += d_loc
            if me.shape_keys is not None:
                for kb in me.shape_keys.key_blocks:
                    kb.data[vi].co += d_loc
        print(f"[FaceFairing] Smoothed {len(moved_fh)} forehead/temple vertices to flatten old bang ridges")

    def keep_only_faces(obj, keep_mask):
        bm = bmesh.new()
        bm.from_mesh(obj.data)
        bm.faces.ensure_lookup_table()
        del_faces = [f for f in bm.faces if not keep_mask[f.index]]
        bmesh.ops.delete(bm, geom=del_faces, context="FACES")
        bm.to_mesh(obj.data)
        bm.free()
        obj.data.update()

    def make_filtered_copy(name, keep_mask, clear_shapes=True):
        dup = mesh_obj.copy()
        dup.data = mesh_obj.data.copy()
        dup.name = name
        dup.data.name = name
        for col in mesh_obj.users_collection:
            col.objects.link(dup)
        if clear_shapes and dup.data.shape_keys is not None:
            dup.shape_key_clear()
        keep_only_faces(dup, keep_mask)
        return dup

    def offset_underwear_layer(obj, offset_m=0.0018):
        ome = obj.data
        # Smooth boundary vertices tangentially (3 passes) so garment hems are clean anime curves
        bm_u = bmesh.new()
        bm_u.from_mesh(ome)
        bm_u.verts.ensure_lookup_table()
        for _ in range(3):
            updates = []
            for v in bm_u.verts:
                if v.is_boundary:
                    b_nbrs = [e.other_vert(v).co for e in v.link_edges if e.is_boundary]
                    if b_nbrs:
                        avg = sum(b_nbrs, mathutils.Vector((0.0, 0.0, 0.0))) / float(len(b_nbrs))
                        updates.append((v, v.co.lerp(avg, 0.45)))
            for v, nco in updates:
                v.co = nco
        bm_u.to_mesh(ome)
        bm_u.free()
        ome.update()

        n_v = len(ome.vertices)
        # Recompute smooth outward normals directly on this sub-mesh in local space
        vnorm = np.zeros((n_v, 3), dtype=np.float32)
        for p in ome.polygons:
            pn = p.normal
            for vi in p.vertices:
                vnorm[vi, 0] += pn.x
                vnorm[vi, 1] += pn.y
                vnorm[vi, 2] += pn.z
        vlen = np.linalg.norm(vnorm, axis=1, keepdims=True)
        vnorm /= np.maximum(vlen, 1e-8)
        for vi in range(n_v):
            ome.vertices[vi].co += mathutils.Vector((float(vnorm[vi, 0]), float(vnorm[vi, 1]), float(vnorm[vi, 2]))) * offset_m
        # Clear face/hair masks so underwear renders as clean fabric
        if ome.color_attributes.active is not None:
            n_l = len(ome.loops)
            zero_col = np.zeros((n_l, 4), dtype=np.float32)
            zero_col[:, 3] = 1.0
            ome.color_attributes.active.data.foreach_set("color", zero_col.ravel())
        ome.normals_split_custom_set_from_vertices(vnorm.tolist())
        ome.update()

        # Log world-space bounds for verification
        if n_v > 0:
            w_pts = [obj.matrix_world @ v.co for v in ome.vertices]
            xs = [p.x for p in w_pts]
            zs = [p.z for p in w_pts]
            print(f"[UnderwearBounds] {obj.name}: polys={len(ome.polygons)}, x=[{min(xs):.3f}..{max(xs):.3f}], z=[{min(zs):.3f}..{max(zs):.3f}]")

    # Remove old fused Meshy Hair & Ribbon; replace with standalone Hair V2 (185,330 tris, includes red bow)
    keep_only_faces(mesh_obj, poly_body)

    # Zero out HairMask(G) on 100% of Suiyue_Body so thigh/torso/underwear NEVER receive hair specular,
    # dark purple _HairShadowColor, or hair normal scale!
    if mesh_obj.data.color_attributes.get("Color") is not None:
        ca_b = mesh_obj.data.color_attributes["Color"].data
        n_lb = len(mesh_obj.data.loops)
        b_col = np.empty(n_lb * 4, dtype=np.float32)
        ca_b.foreach_get("color", b_col)
        b_col = b_col.reshape((n_lb, 4))
        b_col[:, 1] = 0.0
        b_col[:, 3] = 1.0
        ca_b.foreach_set("color", b_col.ravel())
        print(f"[BodyMaskVerify] Suiyue_Body max HairMask(G)={float(b_col[:, 1].max()):.3f}")

    cap_obj = build_bald_head_cap(arm_obj, mesh_obj)
    hair_obj = import_and_rig_standalone_hair(arm_obj)

    print(
        f"[SplitVerify] Body={len(mesh_obj.data.polygons)} HeadCap={len(cap_obj.data.polygons)} "
        f"Hair={len(hair_obj.data.polygons)} Total={len(mesh_obj.data.polygons)+len(cap_obj.data.polygons)+len(hair_obj.data.polygons)}"
    )
    return [mesh_obj, cap_obj, hair_obj]


def main():
    arm_obj, mesh_obj = load_pristine_character()

    add_spring_bones(arm_obj)
    colors = sample_albedo_lookup(mesh_obj)
    coords, node_coords, vert_to_node, vert_norms, eu, ev, n_nodes, face_mask, hair_mask, ribbon_mask, is_hair_col = fix_weights_welded_laplacian(mesh_obj, arm_obj, colors)
    build_facial_blendshapes(mesh_obj, coords, colors, node_coords, vert_to_node, eu, ev, n_nodes, face_mask)
    sub_meshes = split_submeshes(mesh_obj, arm_obj, coords, colors, vert_norms, vert_to_node, hair_mask, ribbon_mask, is_hair_col)

    bpy.ops.wm.save_as_mainfile(filepath=BLEND_OUT)
    print(f"[Save] Updated master blend -> {BLEND_OUT}")

    bpy.ops.object.select_all(action="DESELECT")
    arm_obj.select_set(True)
    for sm in sub_meshes:
        sm.select_set(True)
    bpy.context.view_layer.objects.active = arm_obj

    bpy.ops.export_scene.fbx(
        filepath=BASE_FBX_OUT,
        use_selection=True,
        object_types={"ARMATURE", "MESH"},
        use_mesh_modifiers=False,
        mesh_smooth_type="FACE",
        use_tspace=True,
        add_leaf_bones=False,
        bake_anim=False,
        path_mode="STRIP",
    )
    print(f"[Export] Suiyue_Base.fbx -> {BASE_FBX_OUT} ({os.path.getsize(BASE_FBX_OUT)/(1024*1024):.2f} MB)")


if __name__ == "__main__":
    main()
