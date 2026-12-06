"""Build the December 2026 Suiyue replacement from the two extracted Meshy ZIPs.

Run Blender 5.2 in background with --python <this file> -- <source-dir> <output-dir>.
The source directory contains the flattened FBX and PNG files from both ZIPs.
Generate into a staging directory before promoting the results to Unity.
"""

import math
import shutil
import subprocess
import sys
from pathlib import Path

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
from bind_suiyue_fingers import (
    add_middle_web_correctives, bind_fingers, fair_hand_surface, fit_finger_profiles, make_fingernails, round_finger_webs,
    subdivide_finger_surface,
)


BODY = "Meshy_AI_Anime_Female_Rigged_20261203"
ANIM = BODY + "_animated_mixamo_60fps_All_animation"
HAIR = "Meshy_AI_Wavy_Hairstyle_300k_20261204_texture_remesh_tri"


def import_fbx(path, animation=False):
    previous = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=str(path), use_anim=animation)
    return [obj for obj in bpy.data.objects if obj not in previous]


def set_material(obj, name, albedo):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nodes = mat.node_tree.nodes
    tex = nodes.new("ShaderNodeTexImage")
    tex.image = bpy.data.images.load(str(albedo), check_existing=True)
    mat.node_tree.links.new(tex.outputs["Color"], nodes.get("Principled BSDF").inputs["Base Color"])
    nodes.active = tex
    obj.data.materials.clear()
    obj.data.materials.append(mat)
    for polygon in obj.data.polygons:
        polygon.material_index = 0


def vertex_mask(obj, values):
    mesh = obj.data
    for attribute in list(mesh.color_attributes):
        mesh.color_attributes.remove(attribute)
    colors = mesh.color_attributes.new(name="Color", type="FLOAT_COLOR", domain="CORNER")
    rgba = np.zeros((len(mesh.loops), 4), dtype=np.float32)
    rgba[:, 1] = values
    rgba[:, 3] = 1
    colors.data.foreach_set("color", rgba.ravel())


def face_colors(mesh, albedo):
    image = bpy.data.images.load(str(albedo), check_existing=True)
    sample = image.copy()
    sample.scale(1024, 1024)
    pixels = np.empty(1024 * 1024 * 4, dtype=np.float32)
    sample.pixels.foreach_get(pixels)
    bpy.data.images.remove(sample)
    uv = np.empty(len(mesh.loops) * 2, dtype=np.float32)
    mesh.uv_layers.active.uv.foreach_get("vector", uv)
    uv = uv.reshape(-1, 3, 2).mean(axis=1)
    xy = (uv * 1024).astype(int).clip(0, 1023)
    return pixels.reshape(1024, 1024, 4)[xy[:, 1], xy[:, 0], :3]


def remove_display_head(hair, albedo):
    mesh = hair.data
    if len(mesh.polygons) != 300000 or any(len(p.vertices) != 3 for p in mesh.polygons):
        raise ValueError("Unexpected topology in the supplied 300k hairstyle")
    r, g, b = face_colors(mesh, albedo).T
    # The source is a fused remesh. The warm display bust and the cool hair
    # share a material slot, so isolate the bust using the source UV colors.
    display = (r > b + .032) & (g > b + .014) & (g > .09)
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if display[f.index]], context="FACES")
    bm.to_mesh(mesh)
    bm.free()
    print(f"Removed {int(display.sum())} display-bust faces; retained {len(mesh.polygons)} faces")


def smooth_step(low, high, value):
    t = max(0, min(1, (value - low) / (high - low)))
    return t * t * (3 - 2 * t)


def bind_hair_springs(hair, rig, points):
    bpy.context.view_layer.objects.active = rig
    rig.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    bones = rig.data.edit_bones
    inv_rig = rig.matrix_world.inverted()
    head = bones["mixamorig:Head"]
    back_lanes = (("RR", -.174), ("R", -.090), ("C", 0), ("L", .090), ("LL", .174))

    def chain(prefix, joints):
        parent = head
        for i, (start, end) in enumerate(zip(joints, joints[1:]), 1):
            bone = bones.new(f"{prefix}_{i:02}")
            bone.head, bone.tail = inv_rig @ Vector(start), inv_rig @ Vector(end)
            bone.parent = parent
            bone.use_connect = i > 1
            parent = bone

    for side, x in back_lanes:
        chain(f"Hair_Back_{side}", [
            (x * .72, .136, 1.455), (x, .186, 1.334),
            (x * 1.08, .227, 1.225), (x * .90, .250, 1.12),
        ])
    for side, x in (("L", .080), ("R", -.080)):
        chain(f"Hair_Front_{side}", [(x, -.062, 1.460), (x * 1.18, -.089, 1.382),
                                  (x * 1.19, -.081, 1.292)])
    for side, sign in (("L", 1.), ("R", -1.)):
        chain(f"Hair_Crown_{side}", [(sign * .023, -.026, 1.678),
                                    (sign * .065, .007, 1.725), (sign * .111, .049, 1.719)])
        chain(f"Hair_Fringe_{side}", [(sign * .024, -.097, 1.675),
                                     (sign * .037, -.106, 1.619), (sign * .047, -.114, 1.563)])
    bpy.ops.object.mode_set(mode="OBJECT")

    groups = {name: hair.vertex_groups.new(name=name) for name in
              ["mixamorig:Head"] + [b.name for b in rig.data.bones if b.name.startswith("Hair_")]}
    for index, (x, y, z) in enumerate(points):
        back = smooth_step(.024, .120, y) * (1 - smooth_step(1.36, 1.49, z))
        front = ((1 - smooth_step(-.035, .035, y)) * (1 - smooth_step(1.37, 1.456, z))
                 * smooth_step(.046, .080, abs(x)))
        crown = .83 * smooth_step(1.673, 1.736, z) * smooth_step(.013, .072, abs(x))
        crown *= smooth_step(-.121, -.062, y)
        fringe = (.92 * (1 - smooth_step(-.091, -.069, y))
                  * smooth_step(1.516, 1.546, z) * (1 - smooth_step(1.587, 1.674, z))
                  * (1 - smooth_step(.069, .093, abs(x))))
        weights = {"mixamorig:Head": max(0., 1 - back - front - crown - fringe)}
        if fringe > .001:
            tip = 1 - smooth_step(1.565, 1.624, z)
            left = smooth_step(-.016, .016, x)
            for side, share in (("L", left), ("R", 1 - left)):
                weights[f"Hair_Fringe_{side}_01"] = fringe * share * (1 - tip)
                weights[f"Hair_Fringe_{side}_02"] = fringe * share * tip
        if crown > .001:
            side = "L" if x >= 0 else "R"
            tip = smooth_step(.049, .110, abs(x))
            weights[f"Hair_Crown_{side}_01"] = crown * (1 - tip)
            weights[f"Hair_Crown_{side}_02"] = crown * tip
        if back > .001:
            lane = float(np.interp(x, [pos for _, pos in back_lanes], range(len(back_lanes))))
            lower = min(int(lane), len(back_lanes) - 2)
            depth = float(np.interp(z, [1.18, 1.29, 1.41], [2., 1., 0.]))
            above = min(int(depth), 1)
            for side_index, lateral in ((lower, 1 - (lane - lower)), (lower + 1, lane - lower)):
                side = back_lanes[side_index][0]
                weights[f"Hair_Back_{side}_{above + 1:02}"] = back * lateral * (1 - (depth - above))
                weights[f"Hair_Back_{side}_{above + 2:02}"] = back * lateral * (depth - above)
        if front > .001:
            tip = 1 - smooth_step(1.324, 1.408, z)
            side = "L" if x >= 0 else "R"
            weights[f"Hair_Front_{side}_01"] = front * (1 - tip)
            weights[f"Hair_Front_{side}_02"] = front * tip
        top = sorted(weights.items(), key=lambda item: item[1], reverse=True)[:4]
        total = sum(w for _, w in top if w > .001)
        for name, weight in top:
            if weight > .001:
                groups[name].add([index], weight / total, "REPLACE")


def add_arm_sweep_shapes(hair, rig, points):
    basis = hair.shape_key_add(name="Basis", from_mix=False)
    to_local = rig.matrix_world.inverted().to_3x3()
    for side in ("Left", "Right"):
        arm = rig.data.bones[f"mixamorig:{side}Arm"]
        sign = 1 if (rig.matrix_world @ arm.head_local).x > 0 else -1
        shape = hair.shape_key_add(name=f"Hair_ArmSweep_{side}", from_mix=False)
        for index, (x, y, z) in enumerate(points):
            outer = smooth_step(.020, .121, x * sign)
            rear = smooth_step(.013, .070, y)
            height = smooth_step(1.055, 1.205, z) * (1 - smooth_step(1.384, 1.49, z))
            influence = outer * rear * height
            if influence > .001:
                offset = Vector((-.112 * sign, .207, .008)) * influence
                shape.data[index].co = basis.data[index].co + to_local @ offset


def add_face_shapes(body, basis, points, to_local):
    names = ("Blink", "Blink_L", "Blink_R", "Eye_Smile", "Eye_Wide", "Brow_Up",
             "Brow_Angry", "Brow_Sad", "Mouth_Smile", "Mouth_Sad", "Mouth_Pout",
             "Mouth_A", "Mouth_I", "Mouth_U", "Mouth_E", "Mouth_O")
    shapes = {name: body.shape_key_add(name=name, from_mix=False) for name in names}

    def deform(name, index, y=0., z=0., x=0.):
        if abs(x) + abs(y) + abs(z) > .00003:
            shapes[name].data[index].co = basis.data[index].co + to_local @ Vector((x, y, z))

    for index, (x, y, z) in enumerate(points):
        if not (1.461 < z < 1.605 and y < -.023 and abs(x) < .082):
            continue
        side = "L" if x >= 0 else "R"
        eye_x = abs(x) - .049
        front = 1 - smooth_step(-.039, -.023, y)
        eye_width = 1 - smooth_step(.022, .034, abs(eye_x))
        eye = (eye_width * front * smooth_step(1.518, 1.534, z)
               * (1 - smooth_step(1.562, 1.574, z)))
        if eye > .001:
            # Compress the eyelid surface around a curved closed lash line.
            # The source irises and lashes are baked into that surface's UVs.
            line = 1.542 + .002 * (1 - smooth_step(.002, .023, abs(eye_x)))
            inner_brow = smooth_step(1.559, 1.573, z) * (1 - smooth_step(.025, .047, abs(x)))
            dz = (line - z) * .94 * eye * (1 - inner_brow)
            deform("Blink", index, 0., dz)
            deform("Blink_" + side, index, 0., dz)
            deform("Eye_Smile", index, .0005 * eye, (.0021 + (line - z) * .13) * eye)
            deform("Eye_Wide", index, 0., (z - 1.548) * .16 * eye)

        brow = (eye_width * front * smooth_step(1.568, 1.581, z)
                * (1 - smooth_step(1.595, 1.606, z)))
        if brow > .001:
            inner = 1 - smooth_step(.031, .061, abs(x))
            deform("Brow_Up", index, 0., .006 * brow)
            deform("Brow_Angry", index, 0., -.0055 * brow * inner)
            deform("Brow_Sad", index, 0., .0055 * brow * inner)

        mouth = (front * (1 - smooth_step(.021, .034, abs(x)))
                 * (1 - smooth_step(.010, .025, abs(z - 1.488))))
        if mouth > .001:
            corner = smooth_step(.004, .023, abs(x))
            deform("Mouth_Smile", index, -.0005 * mouth, .0038 * mouth * corner)
            deform("Mouth_Sad", index, 0., -.005 * mouth * corner)
            deform("Mouth_Pout", index, -.004 * mouth * (1 - corner), .0015 * mouth)

            # Vowels shape the sealed lip surface; this mesh has no mouth cavity.
            lower = 1 - smooth_step(1.4855, 1.4905, z)
            upper = 1 - lower
            spread = x * mouth
            middle = mouth * (1 - corner)
            deform("Mouth_A", index, 0., (-.0048 * lower + .0010 * upper) * middle, -.05 * spread)
            deform("Mouth_I", index, .0004 * mouth * corner, (-.0010 * lower + .0006 * upper) * mouth, .16 * spread)
            deform("Mouth_U", index, -.0042 * middle, 0., -.24 * spread)
            deform("Mouth_E", index, 0., (-.0026 * lower + .0005 * upper) * middle, .09 * spread)
            deform("Mouth_O", index, -.0028 * middle, (-.0036 * lower + .0012 * upper) * middle, -.15 * spread)


def refine_body(body, rig, hand_normal_weight):
    matrix = body.matrix_world
    inverse = matrix.inverted()
    points = []
    face_masks = []
    for vertex in body.data.vertices:
        x, y, z = matrix @ vertex.co
        outer_ear = (smooth_step(.073, .096, abs(x)) * smooth_step(-.002, .016, y)
                     * (1 - smooth_step(.043, .059, y)) * smooth_step(1.503, 1.522, z)
                     * (1 - smooth_step(1.566, 1.588, z)))
        if outer_ear > .001:
            # Taper the exposed rim and keep the actual ear attachment soft.
            y += (.023 - y) * .25 * outer_ear
            z += (1.542 - z) * .26 * outer_ear
            x += (-.005 if x > 0 else .005) * outer_ear
        helix = (smooth_step(.077, .102, abs(x)) * smooth_step(.004, .018, y)
                 * (1 - smooth_step(.039, .053, y)) * smooth_step(1.515, 1.544, z)
                 * (1 - smooth_step(1.562, 1.584, z)))
        if helix > .001:
            x -= (.008 if x > 0 else -.008) * helix
            y += .007 * helix
            z -= .004 * helix
        outer_surface = smooth_step(.073, .091, abs(x))
        rim_radius = math.hypot((y - .025) / .017, (z - 1.541) / .022)
        rim = math.exp(-((rim_radius - .78) / .19) ** 2) * outer_surface
        antihelix = (math.exp(-((rim_radius - .50) / .135) ** 2)
                     * smooth_step(.021, .030, y) * smooth_step(1.526, 1.538, z) * outer_surface)
        bowl = math.exp(-((y - .022) / .0075) ** 2 - ((z - 1.539) / .010) ** 2) * outer_surface
        tragus = math.exp(-((y - .009) / .0045) ** 2 - ((z - 1.534) / .006) ** 2) * outer_surface
        relief = .0072 * rim + .0042 * antihelix - .0175 * bowl + .0045 * tragus
        x += relief if x > 0 else -relief
        front = 1 - smooth_step(-.036, -.023, y)
        nose = front * math.exp(-(x / .010) ** 2 - ((z - 1.515) / .014) ** 2)
        lips = front * math.exp(-(x / .020) ** 2 - ((z - 1.488) / .0045) ** 2)
        y -= .0034 * nose + .0013 * lips
        if outer_ear > .001 or helix > .001 or abs(relief) > .0001 or nose + lips > .002:
            vertex.co = inverse @ Vector((x, y, z))
        points.append((x, y, z))
        upper_eyelid = ((1 - smooth_step(.021, .033, abs(abs(x) - .049)))
                        * front * smooth_step(1.560, 1.566, z)
                        * (1 - smooth_step(1.573, 1.579, z)))
        face_masks.append((min(1., 1.26 * bowl), rim * .65 + tragus * .27 + antihelix * .24, upper_eyelid))

    basis = body.shape_key_add(name="Basis", from_mix=False)
    to_local = inverse.to_3x3()
    for side in ("Left", "Right"):
        knee_bone = rig.data.bones[f"mixamorig:{side}Leg"]
        knee = rig.matrix_world @ knee_bone.head_local
        shape = body.shape_key_add(name=f"Knee_Flex_{side}", from_mix=False)
        for index, (x, y, z) in enumerate(points):
            if x * knee.x <= 0:
                continue
            from_joint = z - knee.z
            height = 1 - smooth_step(.012, .068, abs(from_joint))
            front = 1 - smooth_step(.001, .056, y)
            influence = height * front
            if influence > .001:
                offset = Vector(((knee.x - x) * .12, .013, -.002)) * influence
                shape.data[index].co = basis.data[index].co + to_local @ offset
    add_face_shapes(body, basis, points, to_local)
    ear_normal_weight = np.array([
        .91 * smooth_step(.068, .090, abs(x)) * smooth_step(-.009, .009, y)
        * (1 - smooth_step(.049, .069, y)) * smooth_step(1.501, 1.525, z)
        * (1 - smooth_step(1.564, 1.585, z)) for x, y, z in points
    ], dtype=np.float32)
    smooth_surface_normals(body.data, points, np.maximum(ear_normal_weight, hand_normal_weight))
    return np.asarray(face_masks, dtype=np.float32)


def bind_body_springs(body, rig):
    regions = {}
    for suffix, side in (("L", 1.), ("R", -1.)):
        regions[f"Chest_{suffix}"] = ("Spine2", (side * .062, -.094, 1.243), (.060, .056, .085), .38, -1.)
        regions[f"Glute_{suffix}"] = ("Hips", (side * .084, .109, .900), (.057, .065, .083), .32, 1.)

    bpy.context.view_layer.objects.active = rig
    rig.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    bones = rig.data.edit_bones
    to_local = rig.matrix_world.inverted()
    for name, (parent, center, _, _, aim) in regions.items():
        bone = bones.new(name)
        bone.head = to_local @ Vector(center)
        bone.tail = to_local @ Vector((center[0], center[1] + aim * .045, center[2]))
        bone.parent = bones[f"mixamorig:{parent}"]
    bpy.ops.object.mode_set(mode="OBJECT")

    groups = {name: body.vertex_groups.new(name=name) for name in regions}
    for vertex in body.data.vertices:
        x, y, z = body.matrix_world @ vertex.co
        if not (.815 <= z <= 1.328) or abs(x) < .015:
            continue
        side = "L" if x > 0 else "R"
        name = f"Chest_{side}" if z > 1.075 else f"Glute_{side}"
        _, center, radii, peak, _ = regions[name]
        distance_sq = sum(((p - c) / radius) ** 2 for p, c, radius in zip((x, y, z), center, radii))
        influence = peak * (1 - smooth_step(.07, 1., distance_sq))
        if influence < .001:
            continue

        original = sorted(((g.group, g.weight) for g in vertex.groups), key=lambda item: item[1], reverse=True)
        original_total = sum(weight for _, weight in original)
        if original_total <= 0:
            continue
        weights = [(index, weight / original_total * (1 - influence)) for index, weight in original]
        weights.append((groups[name].index, influence))
        retained = sorted(weights, key=lambda item: item[1], reverse=True)[:4]
        total = sum(weight for _, weight in retained)
        retained_ids = {index for index, _ in retained}
        for index, _ in original:
            if index not in retained_ids:
                body.vertex_groups[index].remove([vertex.index])
        for index, weight in retained:
            body.vertex_groups[index].add([vertex.index], weight / total, "REPLACE")


def smooth_surface_normals(mesh, world_points, weight=None):
    if weight is None:
        mesh.polygons.foreach_set("use_smooth", np.ones(len(mesh.polygons), dtype=bool))
    coordinates = np.empty(len(mesh.vertices) * 3, dtype=np.float32)
    mesh.vertices.foreach_get("co", coordinates)
    coordinates = coordinates.reshape(-1, 3)
    triangles = np.empty(len(mesh.loops), dtype=np.int32)
    mesh.loops.foreach_get("vertex_index", triangles)
    triangles = triangles.reshape(-1, 3)
    _, weld = np.unique(np.rint(np.asarray(world_points) / .00012).astype(np.int32),
                        axis=0, return_inverse=True)
    nodes = weld[triangles]
    vectors = np.cross(coordinates[triangles[:, 1]] - coordinates[triangles[:, 0]],
                       coordinates[triangles[:, 2]] - coordinates[triangles[:, 0]])
    normals = np.zeros((int(weld.max()) + 1, 3), dtype=np.float32)
    for corner in range(3):
        np.add.at(normals, nodes[:, corner], vectors)
    norms = np.linalg.norm(normals, axis=1)
    normals /= np.maximum(norms[:, None], 1e-8)
    pairs = np.concatenate([nodes[:, [0, 1]], nodes[:, [1, 2]], nodes[:, [2, 0]]])
    pairs = np.unique(np.sort(pairs, axis=1), axis=0)
    first, second = pairs.T
    compatible = (first != second) & (np.einsum("ij,ij->i", normals[first], normals[second]) > .60)
    first, second = first[compatible], second[compatible]
    neighbors = np.zeros_like(normals)
    degrees = np.zeros(len(normals), dtype=np.float32)
    np.add.at(neighbors, first, normals[second])
    np.add.at(neighbors, second, normals[first])
    np.add.at(degrees, first, 1)
    np.add.at(degrees, second, 1)
    normals += .38 * neighbors / np.maximum(degrees[:, None], 1)
    normals /= np.maximum(np.linalg.norm(normals, axis=1)[:, None], 1e-8)
    if weight is None:
        mesh.normals_split_custom_set_from_vertices(normals[weld].tolist())
    else:
        loops = triangles.ravel()
        original = np.empty(len(loops) * 3, dtype=np.float32)
        mesh.corner_normals.foreach_get("vector", original)
        original = original.reshape(-1, 3)
        amount = weight[loops, None]
        mixed = original * (1 - amount) + normals[weld[loops]] * amount
        mixed /= np.maximum(np.linalg.norm(mixed, axis=1)[:, None], 1e-8)
        mesh.normals_split_custom_set(mixed.tolist())
    mesh.update()


def rig_hair(hair, rig, albedo):
    remove_display_head(hair, albedo)
    hair.name = hair.data.name = "Suiyue_Hair"
    source = hair.matrix_world.copy()
    inv_rig = rig.matrix_world.inverted()
    # Authored against the supplied 1.70 m body in Blender's Z-up rest pose.
    points = []
    for v in hair.data.vertices:
        point = source @ v.co
        x, y, z = point.x * .34, point.y * .34 + .044, point.z * .34 + 1.438
        temple_lock = smooth_step(.045, .095, abs(x)) * (1 - smooth_step(-.045, .027, y))
        cheek_height = smooth_step(1.35, 1.43, z) * (1 - smooth_step(1.52, 1.63, z))
        x += (.027 if x >= 0 else -.027) * temple_lock * cheek_height
        y -= .018 * temple_lock * cheek_height
        cheek_strands = smooth_step(.034, .056, abs(x)) * (1 - smooth_step(-.043, .018, y))
        y -= .022 * cheek_strands * smooth_step(1.402, 1.449, z) * (1 - smooth_step(1.48, 1.52, z))
        ear_gap = (smooth_step(.054, .085, abs(x)) * smooth_step(-.016, .009, y)
                   * (1 - smooth_step(.047, .093, y)) * smooth_step(1.493, 1.535, z)
                   * (1 - smooth_step(1.57, 1.608, z)))
        x += (.009 if x >= 0 else -.009) * ear_gap
        y += .039 * ear_gap
        fringe = (1 - smooth_step(-.071, -.025, y)) * smooth_step(1.51, 1.59, z)
        z -= .022 * fringe * (1 - smooth_step(1.635, 1.71, z))
        rear_crown = smooth_step(.065, .120, y) * smooth_step(1.49, 1.58, z)
        y += .028 * rear_crown
        rear_lock = smooth_step(.018, .105, y) * (1 - smooth_step(1.16, 1.44, z))
        shoulder_lane = smooth_step(.075, .182, abs(x))
        y += (.074 + .061 * shoulder_lane) * rear_lock
        x *= 1 - .20 * shoulder_lane * rear_lock
        points.append((x, y, z))
        v.co = inv_rig @ Vector((x, y, z))
    hair.parent = rig
    hair.matrix_parent_inverse = Matrix.Identity(4)
    hair.matrix_basis = Matrix.Identity(4)
    smooth_surface_normals(hair.data, points)
    bind_hair_springs(hair, rig, points)
    add_arm_sweep_shapes(hair, rig, points)
    hair.modifiers.new("Armature", "ARMATURE").object = rig
    set_material(hair, "Suiyue_Hair_Mat", albedo)
    r, g, b = face_colors(hair.data, albedo).T
    bow = (r > g + .12) & (r > b + .12)
    vertex_mask(hair, np.repeat(~bow, 3))


def export(path, objects):
    for obj in objects:
        if obj.type == "MESH" and obj.data.shape_keys:
            for key in obj.data.shape_keys.key_blocks[1:]:
                key.value = 0.
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        obj.select_set(True)
    bpy.ops.export_scene.fbx(
        filepath=str(path), use_selection=True, object_types={"ARMATURE", "MESH"},
        use_mesh_modifiers=False, mesh_smooth_type="FACE", use_tspace=True,
        add_leaf_bones=False, bake_anim=False,
        path_mode="STRIP",
    )


def clean_body_albedo(body, source, output, face_masks):
    mesh = body.data
    mesh.calc_loop_triangles()
    # Limit the retouch to UV triangles around the straps, chest and hips.
    # A second texture-space mask selects pale fabric and adjacent dark seams.
    loops = []
    face_loops, face_strength, face_xyz, hand_loops = [], [], [], []
    world = np.array([body.matrix_world @ vertex.co for vertex in mesh.vertices], dtype=np.float32)
    for tri in mesh.loop_triangles:
        center = body.matrix_world @ mesh.polygons[tri.polygon_index].center
        if (1.05 <= center.z <= 1.38 and abs(center.x) < .205
                or 1.38 < center.z <= 1.421 and .082 <= abs(center.x) < .197
                or .68 <= center.z <= 1.00 and abs(center.x) < .158):
            loops.append(tri.loops[:])
        indices = list(tri.vertices)
        if abs(center.x) > .247 and .780 < center.z < .929:
            hand_loops.append(tri.loops[:])
        shade = face_masks[indices].mean(axis=0)
        front_region = 1.467 <= center.z <= 1.599 and abs(center.x) < .087 and center.y < -.019
        if shade.max() > .008 or front_region:
            face_loops.append(tri.loops[:])
            face_strength.append(shade)
            face_xyz.append(world[indices])
    uv = np.empty(len(mesh.loops) * 2, dtype=np.float32)
    mesh.uv_layers.active.uv.foreach_get("vector", uv)
    uv_path = output / "body_retouch_uv.npz"
    uv = uv.reshape(-1, 2)
    np.savez(uv_path, garment=uv[loops], face=uv[face_loops], face_strength=face_strength, face_xyz=face_xyz,
             hands=uv[hand_loops])
    subprocess.run(["python", str(Path(__file__).with_name("retouch_suiyue_garment.py")),
                    str(source), str(uv_path), str(output / "Suiyue_Meshy_Body_Albedo.png")],
                   check=True)
    uv_path.unlink()


def main(source, output):
    output.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    objects = import_fbx(source / f"{BODY}_character_mixamo.fbx")
    rig = next(obj for obj in objects if obj.type == "ARMATURE")
    body = next(obj for obj in objects if obj.type == "MESH")
    body.name = body.data.name = "Suiyue_Body"
    if len(body.data.polygons) != 298363 or len(rig.data.bones) != 24:
        raise ValueError("Unexpected topology or skeleton in the supplied body")
    fair_hand_surface(body, 26)
    subdivide_finger_surface(body)
    round_finger_webs(body)
    fit_finger_profiles(body)
    hand_normal_weight = fair_hand_surface(body, 18)
    face_masks = refine_body(body, rig, hand_normal_weight)
    bind_body_springs(body, rig)
    bind_fingers(body, rig)
    add_middle_web_correctives(body)
    clean_body_albedo(body, source / f"{ANIM}.png", output, face_masks)
    set_material(body, "Suiyue_Body_Mat", output / "Suiyue_Meshy_Body_Albedo.png")
    vertex_mask(body, 0)
    (hair,) = (obj for obj in import_fbx(source / f"{HAIR}.fbx") if obj.type == "MESH")
    rig_hair(hair, rig, source / f"{HAIR}.png")
    nails = make_fingernails(body, rig)
    export(output / "Suiyue_Base.fbx", [rig, body, hair, nails])
    for stem, name in ((ANIM, "Body"), (HAIR, "Hair")):
        shutil.copyfile(source / f"{stem}_normal.png", output / f"Suiyue_Meshy_{name}_Normal.png")
    subprocess.run(["python", str(Path(__file__).with_name("retouch_suiyue_hair.py")),
                    str(source / f"{HAIR}.png"), str(output / "Suiyue_Meshy_Hair_Albedo.png")],
                   check=True)

    # Keep the authored rest pose and timing of the two takes. Re-exporting
    # the isolated skeleton from Blender changed the sampled leg poses.
    shutil.copyfile(source / f"{ANIM}.fbx", output / "Suiyue_Meshy_Locomotion.fbx")


if __name__ == "__main__":
    source_dir, output_dir = sys.argv[sys.argv.index("--") + 1:]
    main(Path(source_dir).resolve(), Path(output_dir).resolve())
