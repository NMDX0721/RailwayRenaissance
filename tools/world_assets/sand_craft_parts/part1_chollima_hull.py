import math
import os
import bpy
import bmesh
from mathutils import Vector, Matrix

PREVIEW_DIR = r"C:\Users\Oe_Lee\.gemini\antigravity\brain\7ceaf691-8463-46c6-9bc6-6809dfe206be\sand_craft_part1"
os.makedirs(PREVIEW_DIR, exist_ok=True)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_mat(
    name, base_color, metallic=0.15, roughness=0.45,
    emission=None, emission_strength=0.0, alpha=1.0,
    coat=0.0, coat_rough=0.15, ao_strength=0.30,
    rough_var=0.08, bump_strength=0.018, noise_scale=28.0, brushed=False
):
    mat = bpy.data.materials.get(name)
    if mat is None:
        mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    if not bsdf:
        return mat

    bsdf.inputs["Metallic"].default_value = metallic
    if alpha < 1.0 and "Alpha" in bsdf.inputs:
        bsdf.inputs["Alpha"].default_value = alpha
    if coat > 0.0 and "Coat Weight" in bsdf.inputs:
        bsdf.inputs["Coat Weight"].default_value = coat
        if "Coat Roughness" in bsdf.inputs:
            bsdf.inputs["Coat Roughness"].default_value = coat_rough
    if emission is not None and "Emission Color" in bsdf.inputs:
        bsdf.inputs["Emission Color"].default_value = (*emission, 1.0)
        bsdf.inputs["Emission Strength"].default_value = emission_strength

    # Skip procedural AO/noise on emissive or transparent glass materials
    if emission is not None or alpha < 1.0:
        bsdf.inputs["Base Color"].default_value = (*base_color, 1.0)
        bsdf.inputs["Roughness"].default_value = roughness
        return mat

    # Procedural AO crevice darkening + micro-metal/paint roughness variation + subtle surface bump
    tex_coord = nt.nodes.new("ShaderNodeTexCoord")
    mapping = nt.nodes.new("ShaderNodeMapping")
    if brushed:
        mapping.inputs["Scale"].default_value = (1.0, 12.0, 1.0)
    nt.links.new(tex_coord.outputs["Object"], mapping.inputs["Vector"])

    noise = nt.nodes.new("ShaderNodeTexNoise")
    noise.inputs["Scale"].default_value = noise_scale
    noise.inputs["Detail"].default_value = 8.0
    noise.inputs["Roughness"].default_value = 0.62
    nt.links.new(mapping.outputs["Vector"], noise.inputs["Vector"])

    # Roughness variation
    mr_rough = nt.nodes.new("ShaderNodeMapRange")
    mr_rough.inputs["From Min"].default_value = 0.25
    mr_rough.inputs["From Max"].default_value = 0.75
    mr_rough.inputs["To Min"].default_value = max(0.05, roughness - rough_var)
    mr_rough.inputs["To Max"].default_value = min(0.95, roughness + rough_var)
    nt.links.new(noise.outputs["Fac"], mr_rough.inputs["Value"])
    nt.links.new(mr_rough.outputs["Result"], bsdf.inputs["Roughness"])

    # Micro-surface bump
    if bump_strength > 0.0:
        bump = nt.nodes.new("ShaderNodeBump")
        bump.inputs["Strength"].default_value = bump_strength
        bump.inputs["Distance"].default_value = 0.004
        nt.links.new(noise.outputs["Fac"], bump.inputs["Height"])
        nt.links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])

    # Ambient Occlusion crevice shading mixed into Base Color
    if ao_strength > 0.0:
        ao = nt.nodes.new("ShaderNodeAmbientOcclusion")
        ao.samples = 16
        ao.inputs["Distance"].default_value = 0.32
        ao.inputs["Color"].default_value = (*base_color, 1.0)

        dark_col = (base_color[0] * (1.0 - ao_strength), base_color[1] * (1.0 - ao_strength), base_color[2] * (1.0 - ao_strength), 1.0)
        mix_ao = nt.nodes.new("ShaderNodeMix")
        mix_ao.data_type = 'RGBA'
        mix_ao.inputs["A"].default_value = dark_col
        mix_ao.inputs["B"].default_value = (*base_color, 1.0)
        nt.links.new(ao.outputs["AO"], mix_ao.inputs["Factor"])
        nt.links.new(mix_ao.outputs["Result"], bsdf.inputs["Base Color"])
    else:
        bsdf.inputs["Base Color"].default_value = (*base_color, 1.0)

    return mat


def create_materials():
    return {
        "hull_primary": make_mat(
            "hull_primary", (0.045, 0.155, 0.44),
            metallic=0.45, roughness=0.33, coat=0.45, coat_rough=0.14,
            ao_strength=0.34, rough_var=0.07, bump_strength=0.014, noise_scale=24.0
        ),
        "hull_interior": make_mat(
            "hull_interior", (0.20, 0.22, 0.19),
            metallic=0.12, roughness=0.68, ao_strength=0.28, bump_strength=0.02
        ),
        "trim_gold": make_mat(
            "trim_gold", (0.86, 0.68, 0.22),
            metallic=0.88, roughness=0.24, ao_strength=0.25, rough_var=0.06, bump_strength=0.012, brushed=True
        ),
        "dark_metal": make_mat(
            "dark_metal", (0.09, 0.10, 0.13),
            metallic=0.82, roughness=0.36, ao_strength=0.32, rough_var=0.08, bump_strength=0.024, brushed=True
        ),
        "ext_dark_metal": make_mat(
            "ext_dark_metal", (0.09, 0.10, 0.13),
            metallic=0.82, roughness=0.36, ao_strength=0.32, rough_var=0.08, bump_strength=0.024, brushed=True
        ),
        "glow_cabin_warm": make_mat(
            "glow_cabin_warm", (1.0, 0.88, 0.66), metallic=0.0, roughness=0.18,
            emission=(1.0, 0.86, 0.62), emission_strength=2.8
        ),
        "rubber_seal": make_mat(
            "rubber_seal", (0.045, 0.048, 0.06),
            metallic=0.04, roughness=0.72, ao_strength=0.25, rough_var=0.06, bump_strength=0.015
        ),
        "steel_bright": make_mat(
            "steel_bright", (0.64, 0.68, 0.75),
            metallic=0.92, roughness=0.23, ao_strength=0.28, rough_var=0.07, bump_strength=0.018, brushed=True
        ),
        "wood_warm": make_mat(
            "wood_warm", (0.42, 0.25, 0.12),
            metallic=0.02, roughness=0.52, ao_strength=0.30, bump_strength=0.025, brushed=True
        ),
        "glass_canopy": make_mat("glass_canopy", (0.08, 0.18, 0.30), metallic=0.18, roughness=0.04, alpha=0.26),
        "glow_headlight": make_mat("glow_headlight", (1.0, 0.96, 0.84), metallic=0.0, roughness=0.15,
                                   emission=(1.0, 0.94, 0.78), emission_strength=4.8),
        "glow_amber": make_mat("glow_amber", (1.0, 0.58, 0.12), metallic=0.0, roughness=0.20,
                               emission=(1.0, 0.54, 0.10), emission_strength=3.6),
        "glow_thruster": make_mat("glow_thruster", (0.36, 0.82, 1.0), metallic=0.0, roughness=0.20,
                                  emission=(0.30, 0.82, 1.0), emission_strength=5.2),
    }


def smoothstep(t):
    t = max(0.0, min(1.0, t))
    return t * t * (3.0 - 2.0 * t)


def lerp(a, b, t):
    return a + (b - a) * t


def hull_params(y):
    """
    Industrial shuttle-bus / railcar fuselage envelope along Y (-5.05 stern .. +4.95 nose).
    Returns (half_width, z_bottom, z_top, superellipse_p, upper_taper).
    """
    if y < -3.95:
        # Smooth aerodynamic shuttle stern (-5.15 .. -3.95)
        t = (-3.95 - y) / 1.20
        s = smoothstep(t)
        hw = 1.66 * (1.0 - 0.36 * (t ** 1.65))
        zb = 0.42 + 0.24 * (t ** 1.55)
        zt = 3.05 - 0.92 * (t ** 1.55)
        p = lerp(5.2, 3.8, s)
        taper = lerp(0.13, 0.14, s)
    elif y <= 2.45:
        # Main flat-sided railcar body
        hw = 1.66
        zb = 0.42
        zt = 3.05
        p = 5.2
        taper = 0.13
    elif y <= 3.85:
        # Sloped cab windshield zone (2.45 .. 3.85)
        t = (y - 2.45) / 1.40
        s_brow = smoothstep(min(1.0, t / 0.20))
        hw = 1.66 - 0.12 * (t ** 1.25)
        zb = 0.42 + 0.05 * (t ** 1.5)
        # Linear windshield slope with smooth brow transition
        zt_lin = 3.05 - 1.44 * t
        zt = lerp(3.05, zt_lin, s_brow)
        p = lerp(5.2, 4.4, t)
        taper = lerp(0.13, 0.16, t)
    else:
        # Sleek aerodynamic armored nose hood (3.85 .. 4.96)
        t = (y - 3.85) / 1.11
        hw = 1.54 * (1.0 - 0.42 * (t ** 2.10))
        zb = 0.47 + 0.14 * (t ** 2.2)
        zt = 1.61 - 0.50 * (t ** 1.28)
        p = lerp(4.4, 3.6, t)
        taper = lerp(0.16, 0.10, t)
    return hw, zb, zt, p, taper


def eval_hull_xz(y, theta, offset=0.0):
    """
    Smooth rounded-rectangle cross-section at station y and angle theta
    (0=right +X, pi/2=top +Z, pi=left -X, 3pi/2=bottom -Z).
    """
    hw, zb, zt, p, taper_amt = hull_params(y)
    zc = 0.5 * (zb + zt)
    rz = 0.5 * (zt - zb)
    c = math.cos(theta)
    s = math.sin(theta)
    nx = math.copysign(abs(c) ** (2.0 / p), c)
    nz = math.copysign(abs(s) ** (2.0 / p), s)
    taper = 1.0 - taper_amt * max(0.0, nz)
    x = nx * hw * taper
    z = zc + nz * rz
    if offset != 0.0:
        # Approximate outward normal via finite difference in theta
        eps = 1e-3
        c2, s2 = math.cos(theta + eps), math.sin(theta + eps)
        nx2 = math.copysign(abs(c2) ** (2.0 / p), c2)
        nz2 = math.copysign(abs(s2) ** (2.0 / p), s2)
        x2 = nx2 * hw * (1.0 - taper_amt * max(0.0, nz2))
        z2 = zc + nz2 * rz
        tx, tz = x2 - x, z2 - z
        # Outward normal is (tz, -tx)
        mag = math.hypot(tx, tz) + 1e-8
        x += (tz / mag) * offset
        z += (-tx / mag) * offset
    return x, z


def eval_hull_point_y_z(y, z_target, side=1.0):
    """Find (x, z) on the hull outer skin at given y and z_target on side (+1 right, -1 left)."""
    hw, zb, zt, _, _ = hull_params(y)
    z_clamped = max(zb + 0.02, min(zt - 0.02, z_target))
    lo, hi = -0.49 * math.pi, 0.49 * math.pi
    for _ in range(18):
        mid = 0.5 * (lo + hi)
        _, zm = eval_hull_xz(y, mid, offset=0.0)
        if zm < z_clamped:
            lo = mid
        else:
            hi = mid
    th = 0.5 * (lo + hi)
    if side < 0:
        th = math.pi - th
    return th, eval_hull_xz(y, th, offset=0.0)


def apply_clean_normals(obj, angle_deg=38.0):
    """Apply smooth shading + WeightedNormal so flat walls and curved fillets never crease."""
    for p in obj.data.polygons:
        p.use_smooth = True
    bpy.context.view_layer.objects.active = obj
    # Mark sharp edges above threshold angle
    bm = bmesh.new()
    bm.from_mesh(obj.data)
    thresh = math.radians(angle_deg)
    for e in bm.edges:
        if len(e.link_faces) == 2:
            ang = e.link_faces[0].normal.angle(e.link_faces[1].normal, 0.0)
            e.smooth = (ang < thresh)
        else:
            e.smooth = False
    bm.to_mesh(obj.data)
    bm.free()
    wn = obj.modifiers.new(name="WeightedNormal", type='WEIGHTED_NORMAL')
    wn.keep_sharp = True
    bpy.ops.object.modifier_apply(modifier=wn.name)


def boolean_cut(target_obj, cutter_obj):
    bpy.context.view_layer.objects.active = target_obj
    mod = target_obj.modifiers.new(name="Cut", type='BOOLEAN')
    mod.operation = 'DIFFERENCE'
    mod.solver = 'EXACT'
    mod.object = cutter_obj
    bpy.ops.object.modifier_apply(modifier=mod.name)
    bpy.data.objects.remove(cutter_obj, do_unlink=True)


def make_rounded_rect_loop_2d(u_min, u_max, v_min, v_max, radius, corner_segs=6, edge_segs=6):
    """Generate ordered CCW 2D points for a rounded rectangle with subdivided straight edges."""
    r = min(radius, 0.45 * (u_max - u_min), 0.45 * (v_max - v_min))
    corners = [
        (u_max - r, v_min + r, -math.pi * 0.5, 0.0),
        (u_max - r, v_max - r, 0.0, math.pi * 0.5),
        (u_min + r, v_max - r, math.pi * 0.5, math.pi),
        (u_min + r, v_min + r, math.pi, math.pi * 1.5),
    ]
    pts = []
    for idx, (cx, cy, a0, a1) in enumerate(corners):
        for i in range(corner_segs + 1):
            a = a0 + (a1 - a0) * (i / corner_segs)
            pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
        # Subdivide straight edge to next corner so surface projection never dips
        ncx, ncy, na0, _ = corners[(idx + 1) % 4]
        p_end = Vector((cx + r * math.cos(a1), cy + r * math.sin(a1)))
        p_next = Vector((ncx + r * math.cos(na0), ncy + r * math.sin(na0)))
        for s in range(1, edge_segs):
            q = p_end.lerp(p_next, s / edge_segs)
            pts.append((q.x, q.y))
    return pts


def make_rounded_poly_2d(verts_2d, radius=0.06, corner_segs=5):
    """Round corners of an arbitrary convex 2D polygon."""
    n = len(verts_2d)
    pts = []
    for i in range(n):
        p_prev = Vector(verts_2d[(i - 1) % n])
        p_curr = Vector(verts_2d[i])
        p_next = Vector(verts_2d[(i + 1) % n])
        v1 = (p_prev - p_curr)
        v2 = (p_next - p_curr)
        l1, l2 = v1.length, v2.length
        d1 = v1.normalized()
        d2 = v2.normalized()
        ang = d1.angle(d2)
        t_dist = min(radius / max(1e-4, math.tan(ang * 0.5)), l1 * 0.4, l2 * 0.4)
        a_pt = p_curr + d1 * t_dist
        b_pt = p_curr + d2 * t_dist
        # Quadratic bezier arc for smooth corner
        for s in range(corner_segs + 1):
            t = s / corner_segs
            q = (1 - t) ** 2 * a_pt + 2 * (1 - t) * t * p_curr + t ** 2 * b_pt
            pts.append((q.x, q.y))
    return pts


def create_extruded_cutter(name, pts_2d, axis, span_min, span_max, col, rot_euler=(0, 0, 0)):
    """Create a solid prism cutter along axis ('X', 'Y', or 'Z') from 2D loop."""
    bm = bmesh.new()
    v_back = []
    v_front = []
    for u, v in pts_2d:
        if axis == 'X':
            v_back.append(bm.verts.new((span_min, u, v)))
            v_front.append(bm.verts.new((span_max, u, v)))
        elif axis == 'Y':
            v_back.append(bm.verts.new((u, span_min, v)))
            v_front.append(bm.verts.new((u, span_max, v)))
        else:
            v_back.append(bm.verts.new((u, v, span_min)))
            v_front.append(bm.verts.new((u, v, span_max)))
    n = len(pts_2d)
    for i in range(n):
        ni = (i + 1) % n
        bm.faces.new((v_back[i], v_back[ni], v_front[ni], v_front[i]))
    bm.faces.new(v_back[::-1])
    bm.faces.new(v_front)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    col.objects.link(obj)
    obj.rotation_euler = rot_euler
    return obj


def project_loop_to_hull(pts_2d, axis, side_sign, hull_eval_obj):
    """Project a 2D loop onto the outer skin of hull_eval_obj and return (world_pts, normals)."""
    deps = bpy.context.evaluated_depsgraph_get()
    eval_obj = hull_eval_obj.evaluated_get(deps)
    world_pts = []
    normals = []
    for u, v in pts_2d:
        if axis == 'X':
            origin = Vector((side_sign * 3.0, u, v))
            direction = Vector((-side_sign, 0.0, 0.0))
        elif axis == 'YZ_FRONT':
            # Front windshield projection from above-front
            origin = Vector((u, v + 1.8, 3.8))
            direction = Vector((0.0, -0.78, -0.62)).normalized()
        else:
            origin = Vector((u, v, 4.0))
            direction = Vector((0.0, 0.0, -1.0))

        hit, loc, norm, _ = eval_obj.ray_cast(origin, direction)
        if not hit:
            ok, loc, norm, _ = eval_obj.closest_point_on_mesh(origin)
        world_pts.append(loc.copy())
        normals.append(norm.normalized())
    return world_pts, normals


def build_closed_frame_ring(name, loop_pts, loop_normals, col, mat, width=0.042, depth_in=0.045, depth_out=0.016):
    """
    Build a single continuous closed 3D frame ring around a window/door opening.
    Zero overlapping corner bars, zero stepped notches.
    """
    n = len(loop_pts)
    centroid = sum(loop_pts, Vector((0, 0, 0))) / n
    bm = bmesh.new()
    rings = []
    for i in range(n):
        p_prev = loop_pts[(i - 1) % n]
        p_curr = loop_pts[i]
        p_next = loop_pts[(i + 1) % n]
        nrm = loop_normals[i]
        tan = (p_next - p_prev)
        if tan.length < 1e-6:
            tan = (p_next - p_curr)
        tan.normalize()
        # Inward direction perpendicular to both normal and tangent
        inw = nrm.cross(tan).normalized()
        if inw.dot(centroid - p_curr) < 0:
            inw = -inw

        # Miter scale at sharp turns
        d1 = (p_curr - p_prev).normalized()
        d2 = (p_next - p_curr).normalized()
        cos_half = max(0.55, math.cos(0.5 * d1.angle(d2)))
        w = (width * 0.5) / cos_half

        v0 = bm.verts.new(p_curr + inw * w - nrm * depth_in)
        v1 = bm.verts.new(p_curr + inw * w + nrm * depth_out)
        v2 = bm.verts.new(p_curr - inw * w + nrm * depth_out)
        v3 = bm.verts.new(p_curr - inw * w - nrm * depth_in)
        rings.append((v0, v1, v2, v3))

    for i in range(n):
        r0 = rings[i]
        r1 = rings[(i + 1) % n]
        for k in range(4):
            nk = (k + 1) % 4
            bm.faces.new((r0[k], r0[nk], r1[nk], r1[k]))

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    # Bevel exposed outer-front and inner-front edges for molded rubber gasket feel
    front_edges = []
    for e in bm.edges:
        c_pos = 0.5 * (e.verts[0].co + e.verts[1].co)
        # Keep bevel gentle and uniform on all loop edges
        if len(e.link_faces) == 2:
            ang = e.link_faces[0].normal.angle(e.link_faces[1].normal, 0.0)
            if ang > math.radians(55):
                front_edges.append(e)
    if front_edges:
        bmesh.ops.bevel(bm, geom=front_edges, offset=0.005, segments=2, affect='EDGES', clamp_overlap=True)

    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    col.objects.link(obj)
    obj.data.materials.append(mat)
    for p in obj.data.polygons:
        p.use_smooth = True
    return obj


def build_curved_glass_from_loop(name, loop_pts, loop_normals, col, mat, inset=0.015, depth=-0.022):
    """Create a smooth curved glass pane inside a projected loop, subdivided to conform to hull."""
    n = len(loop_pts)
    centroid = sum(loop_pts, Vector((0, 0, 0))) / n
    c_nrm = (sum(loop_normals, Vector((0, 0, 0))) / n).normalized()

    bm = bmesh.new()
    outer_verts = []
    inner_verts = []
    for i in range(n):
        p = loop_pts[i]
        nrm = loop_normals[i]
        to_c = (centroid - p).normalized()
        outer_verts.append(bm.verts.new(p + to_c * inset + nrm * depth))
        inner_verts.append(bm.verts.new(p.lerp(centroid, 0.45) + nrm * depth))

    c_vert = bm.verts.new(centroid + c_nrm * depth)
    for i in range(n):
        ni = (i + 1) % n
        bm.faces.new((outer_verts[i], outer_verts[ni], inner_verts[ni], inner_verts[i]))
        bm.faces.new((inner_verts[i], inner_verts[ni], c_vert))

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    col.objects.link(obj)
    obj.data.materials.append(mat)
    for p in obj.data.polygons:
        p.use_smooth = True
    return obj


def build_surface_patch(name, y_vals, t_vals, col, mat, offset=0.0, smooth=True):
    bm = bmesh.new()
    grid = []
    for y in y_vals:
        row = []
        for th in t_vals:
            x, z = eval_hull_xz(y, th, offset=offset)
            row.append(bm.verts.new((x, y, z)))
        grid.append(row)
    for yi in range(len(y_vals) - 1):
        for ti in range(len(t_vals) - 1):
            bm.faces.new((grid[yi][ti], grid[yi][ti + 1], grid[yi + 1][ti + 1], grid[yi + 1][ti]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    col.objects.link(obj)
    obj.data.materials.append(mat)
    if smooth:
        for p in obj.data.polygons:
            p.use_smooth = True
    return obj


def build_horizontal_stripe_segment(name, y_list, z_bot, z_top, side, col, mat, offset=0.009, nose_dip=True):
    """Build a level gold waist stripe hugging the exact hull contour at constant Z."""
    bm = bmesh.new()
    rows = []
    for y in y_list:
        dip = 0.0
        if nose_dip and y > 3.65:
            dip = 0.08 * smoothstep((y - 3.65) / 1.25)
        _, (xb, zb) = eval_hull_point_y_z(y, z_bot - dip, side=side)
        _, (xt, zt) = eval_hull_point_y_z(y, z_top - dip, side=side)
        # Push slightly outward along horizontal radial
        mag_b = math.hypot(xb, max(0.0, y - 4.0) * 0.4) + 1e-6
        nx_b = side * max(0.25, abs(xb) / mag_b)
        ny_b = 0.65 if y > 4.45 else (-0.45 if y < -4.45 else 0.0)
        nrm = Vector((nx_b, ny_b, 0.0)).normalized()
        v0 = bm.verts.new(Vector((xb, y, zb)) + nrm * offset)
        v1 = bm.verts.new(Vector((xt, y, zt)) + nrm * offset)
        rows.append((v0, v1))
    for i in range(len(rows) - 1):
        bm.faces.new((rows[i][0], rows[i + 1][0], rows[i + 1][1], rows[i][1]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    col.objects.link(obj)
    obj.data.materials.append(mat)
    for p in obj.data.polygons:
        p.use_smooth = True
    return obj


def add_beveled_box(name, size, center, col, mat, bevel_width=0.025, bevel_segs=2, rot=(0, 0, 0)):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=size, verts=bm.verts)
    if bevel_width > 0:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel_width, segments=bevel_segs, affect='EDGES', clamp_overlap=True)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    col.objects.link(obj)
    obj.location = center
    obj.rotation_euler = rot
    obj.data.materials.append(mat)
    for p in obj.data.polygons:
        p.use_smooth = True
    return obj


def add_cylinder(name, radius, depth, center, col, mat, segs=24, rot=(0, 0, 0), radius2=None):
    bm = bmesh.new()
    r2 = radius if radius2 is None else radius2
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segs, radius1=radius, radius2=r2, depth=depth)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    col.objects.link(obj)
    obj.location = center
    obj.rotation_euler = rot
    obj.data.materials.append(mat)
    for p in obj.data.polygons:
        p.use_smooth = True
    return obj


def add_pipe(name, pts, radius, col, mat, segs=10):
    curve = bpy.data.curves.new(name, type='CURVE')
    curve.dimensions = '3D'
    curve.bevel_depth = radius
    curve.bevel_resolution = max(2, segs // 3)
    curve.use_fill_caps = True
    spline = curve.splines.new('POLY')
    spline.points.add(len(pts) - 1)
    for i, p in enumerate(pts):
        spline.points[i].co = (p[0], p[1], p[2], 1.0)
    obj = bpy.data.objects.new(name, curve)
    col.objects.link(obj)
    obj.data.materials.append(mat)
    return obj


def build_part1_hull(mats):
    col = bpy.data.collections.new("WF_Chollima_Part1_Hull")
    bpy.context.scene.collection.children.link(col)

    # 1. High-Density Smooth Fuselage Shell (industrial railcar/shuttle silhouette)
    y_stations = (
        [-5.15, -5.06, -4.95, -4.80, -4.62, -4.40, -4.18, -3.95]
        + [-3.65, -3.30, -2.85, -2.40, -1.95, -1.50, -1.05, -0.60, -0.15, 0.30, 0.72, 1.22, 1.72, 2.10, 2.45]
        + [2.62, 2.82, 3.04, 3.26, 3.48, 3.68, 3.85]
        + [4.02, 4.20, 4.38, 4.54, 4.68, 4.80, 4.89, 4.95]
    )
    nt = 64
    thetas = [2.0 * math.pi * i / nt for i in range(nt)]

    bm = bmesh.new()
    rings = []
    for y in y_stations:
        ring = []
        for th in thetas:
            x, z = eval_hull_xz(y, th, offset=0.0)
            ring.append(bm.verts.new((x, y, z)))
        rings.append(ring)

    for yi in range(len(y_stations) - 1):
        r0, r1 = rings[yi], rings[yi + 1]
        for ti in range(nt):
            ni = (ti + 1) % nt
            bm.faces.new((r0[ti], r0[ni], r1[ni], r1[ti]))

    # Gently crowned rear & front end caps
    rear_c = bm.verts.new((0.0, -5.22, 1.40))
    front_c = bm.verts.new((0.0, 4.98, 0.80))
    for ti in range(nt):
        ni = (ti + 1) % nt
        bm.faces.new((rings[0][ni], rings[0][ti], rear_c))
        bm.faces.new((rings[-1][ti], rings[-1][ni], front_c))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)

    mesh = bpy.data.meshes.new("Chollima_Fuselage")
    bm.to_mesh(mesh)
    bm.free()
    hull = bpy.data.objects.new("Chollima_Fuselage", mesh)
    col.objects.link(hull)
    hull.data.materials.append(mats["hull_primary"])
    hull.data.materials.append(mats["hull_interior"])
    for p in hull.data.polygons:
        p.use_smooth = True

    # Keep an uncut outer skin reference for clean ray-casting of window frames & glass
    hull_ref_mesh = hull.data.copy()
    hull_ref = bpy.data.objects.new("_HullRef_Temp", hull_ref_mesh)
    col.objects.link(hull_ref)
    hull_ref.hide_render = True

    # Solidify wall thickness (8 cm)
    bpy.context.view_layer.objects.active = hull
    sol = hull.modifiers.new(name="WallThickness", type='SOLIDIFY')
    sol.thickness = 0.08
    sol.offset = -1.0
    sol.material_offset = 1
    sol.material_offset_rim = 1
    bpy.ops.object.modifier_apply(modifier=sol.name)

    # 2. Exact Boolean Cutouts (Windshield, Trapezoidal Side Cab Windows, Large Panoramic Window, Boarding Door)
    # 2a. Front Panoramic Windshield (angled along cab slope)
    ws_pts_2d = make_rounded_rect_loop_2d(-1.02, 1.02, -0.56, 0.56, radius=0.10, corner_segs=6)
    ws_cutter = create_extruded_cutter("Cut_WS", ws_pts_2d, 'Z', -0.9, 0.9, col, rot_euler=(math.radians(-47.0), 0.0, 0.0))
    ws_cutter.location = (0.0, 3.24, 2.26)
    boolean_cut(hull, ws_cutter)

    # 2b. Side Cab Windows (Trapezoidal, front edge parallel to A-pillar!)
    sc_poly = [(2.16, 1.48), (3.40, 1.48), (2.78, 2.48), (2.16, 2.48)]
    sc_pts_2d = make_rounded_poly_2d(sc_poly, radius=0.06, corner_segs=5)
    boolean_cut(hull, create_extruded_cutter("Cut_SideCabR", sc_pts_2d, 'X', 0.85, 2.10, col))
    boolean_cut(hull, create_extruded_cutter("Cut_SideCabL", sc_pts_2d, 'X', -2.10, -0.85, col))

    # 2c. Large Right-Side Panoramic Living Cabin Window (matching cabin_interior.png)
    pan_pts_2d = make_rounded_rect_loop_2d(-2.22, 0.36, 1.48, 2.48, radius=0.12, corner_segs=6)
    boolean_cut(hull, create_extruded_cutter("Cut_PanR", pan_pts_2d, 'X', 0.85, 2.10, col))

    # 2d. Right-Side Boarding Door Opening (y=0.72..1.72, z=0.48..2.54)
    door_pts_2d = make_rounded_rect_loop_2d(0.72, 1.72, 0.50, 2.54, radius=0.04, corner_segs=4)
    boolean_cut(hull, create_extruded_cutter("Cut_DoorR", door_pts_2d, 'X', 1.15, 2.10, col))

    # 2e. Rear Upper Observation Window Cutout (sloped flush with mid-upper stern)
    rear_win_2d = make_rounded_rect_loop_2d(-0.56, 0.56, -0.20, 0.20, radius=0.07, corner_segs=5, edge_segs=5)
    rw_cutter = create_extruded_cutter("Cut_RearWin", rear_win_2d, 'Y', -0.9, 0.9, col, rot_euler=(math.radians(-16.0), 0.0, 0.0))
    rw_cutter.location = (0.0, -4.92, 1.68)
    boolean_cut(hull, rw_cutter)

    # Apply crisp WeightedNormal to fuselage after all cutouts
    apply_clean_normals(hull, angle_deg=38.0)

    # 3. Seamless Single-Loop Rubber Window Frames & Flush Curved Glass
    # 3a. Front Windshield Frame + Glass + Center Mullion + Wipers
    # Project windshield loop onto hull_ref
    rot_ws = Matrix.Rotation(math.radians(-47.0), 4, 'X')
    ws_3d_raw = [Vector((0.0, 3.24, 2.26)) + (rot_ws @ Vector((u, v, 0.0))) for u, v in ws_pts_2d]
    deps = bpy.context.evaluated_depsgraph_get()
    eval_ref = hull_ref.evaluated_get(deps)
    ws_pts, ws_nrms = [], []
    for p in ws_3d_raw:
        ok, loc, nrm, _ = eval_ref.closest_point_on_mesh(p)
        ws_pts.append(loc.copy())
        ws_nrms.append(nrm.normalized())
    build_closed_frame_ring("Chollima_WindshieldGasket", ws_pts, ws_nrms, col, mats["rubber_seal"], width=0.052, depth_in=0.06, depth_out=0.016)
    build_curved_glass_from_loop("Chollima_FrontWindshieldGlass", ws_pts, ws_nrms, col, mats["glass_canopy"], inset=0.018, depth=-0.025)

    # Center mullion & dual wipers
    mull_pts = []
    for i in range(11):
        t = i / 10.0
        p = Vector((0.0, lerp(2.74, 3.74, t), lerp(2.86, 1.76, t)))
        _, loc, nrm, _ = eval_ref.closest_point_on_mesh(p)
        mull_pts.append(loc + nrm * 0.005)
    add_pipe("Chollima_WindshieldMullion", mull_pts, 0.024, col, mats["ext_dark_metal"], segs=8)
    for sx in (-0.42, 0.42):
        add_beveled_box(f"Chollima_WiperArm_{sx:.2f}", (0.024, 0.42, 0.020), (sx, 3.55, 1.95), col, mats["ext_dark_metal"],
                        bevel_width=0.005, rot=(math.radians(-46.5), 0.0, math.radians(sx * 10.0)))

    # 3b. Side Cab Windows (R & L)
    for tag, sx in [("R", 1.0), ("L", -1.0)]:
        pts, nrms = project_loop_to_hull(sc_pts_2d, 'X', sx, hull_ref)
        build_closed_frame_ring(f"Chollima_SideCabFrame_{tag}", pts, nrms, col, mats["rubber_seal"], width=0.044, depth_in=0.06, depth_out=0.015)
        build_curved_glass_from_loop(f"Chollima_SideCabGlass_{tag}", pts, nrms, col, mats["glass_canopy"], inset=0.015, depth=-0.024)

    # 3c. Large Right Panoramic Living Cabin Window
    pan_pts, pan_nrms = project_loop_to_hull(pan_pts_2d, 'X', 1.0, hull_ref)
    build_closed_frame_ring("Chollima_CabinPanFrame", pan_pts, pan_nrms, col, mats["rubber_seal"], width=0.048, depth_in=0.06, depth_out=0.016)
    build_curved_glass_from_loop("Chollima_CabinPanGlass", pan_pts, pan_nrms, col, mats["glass_canopy"], inset=0.016, depth=-0.024)

    # 3d. Rear Upper Observation Window Frame + Glass (projected along -16 deg stern normal)
    rot_rw = Matrix.Rotation(math.radians(-16.0), 4, 'X')
    rw_3d_raw = [Vector((0.0, -4.92, 1.68)) + (rot_rw @ Vector((u, 0.0, v))) for u, v in rear_win_2d]
    rw_pts, rw_nrms = [], []
    for p in rw_3d_raw:
        ok, loc, nrm, _ = eval_ref.closest_point_on_mesh(p)
        rw_pts.append(loc.copy())
        rw_nrms.append(nrm.normalized())
    build_closed_frame_ring("Chollima_RearWinFrame", rw_pts, rw_nrms, col, mats["rubber_seal"], width=0.044, depth_in=0.06, depth_out=0.015)
    build_curved_glass_from_loop("Chollima_RearWinGlass", rw_pts, rw_nrms, col, mats["glass_canopy"], inset=0.014, depth=-0.022)

    # 4. 3D Sculpted Recessed Boarding Door (Right Side)
    d_pts, d_nrms = project_loop_to_hull(door_pts_2d, 'X', 1.0, hull_ref)
    build_closed_frame_ring("Chollima_DoorRubberSeal", d_pts, d_nrms, col, mats["rubber_seal"], width=0.056, depth_in=0.08, depth_out=0.022)

    # Recessed cobalt-blue door leaf conforming to upper-cabin hull taper (recessed -4.0cm inside outer skin for crisp 3D shadow)
    bm_leaf = bmesh.new()
    dz_vals = [0.52 + i * (2.51 - 0.52) / 14.0 for i in range(15)]
    dy_vals = [0.74, 1.70]
    leaf_grid_out = []
    leaf_grid_in = []
    for dz in dz_vals:
        _, (hx, _) = eval_hull_point_y_z(1.22, dz, side=1.0)
        row_o = [bm_leaf.verts.new((hx - 0.040, dy, dz)) for dy in dy_vals]
        row_i = [bm_leaf.verts.new((hx - 0.080, dy, dz)) for dy in dy_vals]
        leaf_grid_out.append(row_o)
        leaf_grid_in.append(row_i)
    for zi in range(len(dz_vals) - 1):
        bm_leaf.faces.new((leaf_grid_out[zi][0], leaf_grid_out[zi][1], leaf_grid_out[zi + 1][1], leaf_grid_out[zi + 1][0]))
        bm_leaf.faces.new((leaf_grid_in[zi][1], leaf_grid_in[zi][0], leaf_grid_in[zi + 1][0], leaf_grid_in[zi + 1][1]))
        bm_leaf.faces.new((leaf_grid_in[zi][0], leaf_grid_out[zi][0], leaf_grid_out[zi + 1][0], leaf_grid_in[zi + 1][0]))
        bm_leaf.faces.new((leaf_grid_out[zi][1], leaf_grid_in[zi][1], leaf_grid_in[zi + 1][1], leaf_grid_out[zi + 1][1]))
    bm_leaf.faces.new((leaf_grid_in[0][0], leaf_grid_in[0][1], leaf_grid_out[0][1], leaf_grid_out[0][0]))
    bm_leaf.faces.new((leaf_grid_out[-1][0], leaf_grid_out[-1][1], leaf_grid_in[-1][1], leaf_grid_in[-1][0]))
    bmesh.ops.recalc_face_normals(bm_leaf, faces=bm_leaf.faces)
    leaf_mesh = bpy.data.meshes.new("Chollima_DoorLeaf_R")
    bm_leaf.to_mesh(leaf_mesh)
    bm_leaf.free()
    door_leaf = bpy.data.objects.new("Chollima_DoorLeaf_R", leaf_mesh)
    col.objects.link(door_leaf)
    door_leaf.data.materials.append(mats["hull_primary"])

    dw_pts_2d = make_rounded_rect_loop_2d(0.92, 1.52, 1.64, 2.34, radius=0.06, corner_segs=5)
    boolean_cut(door_leaf, create_extruded_cutter("Cut_DoorWin", dw_pts_2d, 'X', 1.25, 1.85, col))
    apply_clean_normals(door_leaf, angle_deg=38.0)

    dw_pts = []
    dw_nrms = []
    for u, v in dw_pts_2d:
        _, (hx, _) = eval_hull_point_y_z(1.22, v, side=1.0)
        dw_pts.append(Vector((hx - 0.025, u, v)))
        dw_nrms.append(Vector((1.0, 0.0, 0.0)))
    build_closed_frame_ring("Chollima_DoorWinFrame_R", dw_pts, dw_nrms, col, mats["rubber_seal"], width=0.032, depth_in=0.045, depth_out=0.012)
    build_curved_glass_from_loop("Chollima_DoorWinGlass_R", dw_pts, dw_nrms, col, mats["glass_canopy"], inset=0.010, depth=-0.015)

    # Door handle pocket, brushed-steel latch, lower step kick-plate, and exterior grab rail
    _, (hx_latch, _) = eval_hull_point_y_z(1.22, 1.32, side=1.0)
    _, (hx_kick, _) = eval_hull_point_y_z(1.22, 0.58, side=1.0)
    add_beveled_box("Chollima_DoorHandlePocket", (0.020, 0.14, 0.18), (hx_latch - 0.018, 1.54, 1.32), col, mats["dark_metal"], bevel_width=0.005)
    add_beveled_box("Chollima_DoorLatch", (0.022, 0.09, 0.032), (hx_latch - 0.008, 1.54, 1.32), col, mats["steel_bright"], bevel_width=0.004)
    add_beveled_box("Chollima_DoorKickPlate", (0.018, 0.90, 0.16), (hx_kick - 0.018, 1.22, 0.58), col, mats["dark_metal"], bevel_width=0.004)
    add_pipe("Chollima_DoorGrabRail_R", [(1.66, 0.78, 0.86), (1.73, 0.78, 0.86), (1.73, 0.78, 1.66), (1.64, 0.78, 1.66)], 0.018, col, mats["steel_bright"])

    # Remove temporary hull_ref now that all projections are done
    bpy.data.objects.remove(hull_ref, do_unlink=True)

    # 5. Continuous Level Gold Waist Stripes (wrapping nose cleanly all the way across front chin!)
    y_back_to_door = [-4.86, -4.64, -4.42, -4.15, -3.75, -3.30, -2.85, -2.40, -1.95, -1.50, -1.05, -0.60, -0.15, 0.30, 0.71]
    y_door_to_nose = [1.73, 2.10, 2.45, 2.82, 3.26, 3.65, 3.85, 4.02, 4.18, 4.32, 4.46, 4.58, 4.70, 4.80, 4.89, 4.94]
    y_full_left = y_back_to_door + [1.22] + y_door_to_nose

    for z_name, zb_s, zt_s in [("Lower", 0.80, 0.845), ("Upper", 0.895, 0.94)]:
        # Right side (split around door opening, plus matching recessed gold bar on the blue door leaf)
        build_horizontal_stripe_segment(f"Chollima_GoldR_Rear_{z_name}", y_back_to_door, zb_s, zt_s, 1.0, col, mats["trim_gold"], offset=0.013)
        build_horizontal_stripe_segment(f"Chollima_GoldR_Front_{z_name}", y_door_to_nose, zb_s, zt_s, 1.0, col, mats["trim_gold"], offset=0.013)
        _, (hx_st, _) = eval_hull_point_y_z(1.22, 0.5 * (zb_s + zt_s), side=1.0)
        add_beveled_box(f"Chollima_GoldDoor_{z_name}", (0.012, 0.94, zt_s - zb_s), (hx_st - 0.036, 1.22, 0.5 * (zb_s + zt_s)),
                        col, mats["trim_gold"], bevel_width=0.002)
        # Left side (continuous)
        build_horizontal_stripe_segment(f"Chollima_GoldL_{z_name}", y_full_left, zb_s, zt_s, -1.0, col, mats["trim_gold"], offset=0.013)
        # Seamless curved front nose bridge connecting left & right stripes at the EXACT same Z (zero step/notch)
        bm_nb = bmesh.new()
        xs_nb = [-1.0 + 2.0 * i / 18.0 for i in range(19)]
        _, (x_end_r, _) = eval_hull_point_y_z(4.94, 0.5 * (zb_s + zt_s), side=1.0)
        x_span = max(0.75, x_end_r + 0.014)
        nb_rings = []
        for t_s in xs_nb:
            px = t_s * x_span
            t_x = min(1.0, abs(px) / 1.15)
            fy = lerp(4.962, 4.940, t_x ** 1.65)
            # Normal pointing forward-outward on nose curve
            nx = px * 0.35
            ny = 1.0
            nmag = math.hypot(nx, ny)
            nx, ny = nx / nmag, ny / nmag
            v0 = bm_nb.verts.new((px - nx * 0.020, fy - ny * 0.020, zb_s))
            v1 = bm_nb.verts.new((px - nx * 0.020, fy - ny * 0.020, zt_s))
            v2 = bm_nb.verts.new((px + nx * 0.014, fy + ny * 0.014, zt_s))
            v3 = bm_nb.verts.new((px + nx * 0.014, fy + ny * 0.014, zb_s))
            nb_rings.append((v0, v1, v2, v3))
        for i in range(len(nb_rings) - 1):
            r0, r1 = nb_rings[i], nb_rings[i + 1]
            for k in range(4):
                nk = (k + 1) % 4
                bm_nb.faces.new((r0[k], r0[nk], r1[nk], r1[k]))
        bm_nb.faces.new(nb_rings[0][::-1])
        bm_nb.faces.new(nb_rings[-1])
        bmesh.ops.recalc_face_normals(bm_nb, faces=bm_nb.faces)
        nb_mesh = bpy.data.meshes.new(f"Chollima_GoldNoseBridge_{z_name}")
        bm_nb.to_mesh(nb_mesh)
        bm_nb.free()
        nb_obj = bpy.data.objects.new(f"Chollima_GoldNoseBridge_{z_name}", nb_mesh)
        col.objects.link(nb_obj)
        nb_obj.data.materials.append(mats["trim_gold"])
        apply_clean_normals(nb_obj, angle_deg=35.0)

    # Subtle hull-hugging body panel seam lines (fine 1.4 cm width)
    seam_ts = [2.0 * math.pi * i / 64.0 for i in range(65)]
    for sy in (-3.25, 0.56, 2.02):
        build_surface_patch(f"Chollima_SeamRib_{sy:.2f}", [sy - 0.009, sy + 0.009], seam_ts, col, mats["ext_dark_metal"], offset=0.005)

    # Left Mid-Hull Industrial Service Access Hatches & Cooling Louvers (x = -1.66, y = -2.2 .. +0.2)
    for hy, hz, hw, hh in [(-1.65, 1.56, 0.88, 0.72), (-0.45, 1.56, 0.88, 0.72)]:
        _, (hx_w, _) = eval_hull_point_y_z(hy, hz, side=-1.0)
        add_beveled_box(f"Chollima_LeftHatchFrame_{hy:.2f}", (0.024, hw, hh), (hx_w - 0.004, hy, hz), col, mats["ext_dark_metal"], bevel_width=0.006)
        add_beveled_box(f"Chollima_LeftHatchDoor_{hy:.2f}", (0.022, hw - 0.06, hh - 0.06), (hx_w - 0.006, hy, hz), col, mats["hull_primary"], bevel_width=0.005)
        add_beveled_box(f"Chollima_LeftHatchLatch_{hy:.2f}", (0.018, 0.08, 0.04), (hx_w - 0.012, hy + hw * 0.34, hz), col, mats["steel_bright"], bevel_width=0.004)
        for li in range(3):
            add_beveled_box(f"Chollima_LeftHatchLouver_{hy:.2f}_{li}", (0.016, 0.36, 0.024), (hx_w - 0.012, hy - 0.12, hz - 0.18 + li * 0.07), col, mats["ext_dark_metal"], bevel_width=0.003)

    # 6. Integrated Wide Nose Fascia: Dense 11-Station Flush Wrap-Around Band + Twin Projectors + Chin Bumper
    bm_fascia = bmesh.new()
    fascia_xs = [-1.05, -0.88, -0.70, -0.50, -0.25, 0.0, 0.25, 0.50, 0.70, 0.88, 1.05]
    band_verts = []
    for fx in fascia_xs:
        # Evaluate exact hull front Y at this X around z=1.00
        t_x = min(1.0, abs(fx) / 1.15)
        fy = lerp(4.95, 4.56, t_x ** 1.85)
        mag = math.hypot(fx, max(0.05, fy - 4.30)) + 1e-6
        nx, ny = fx / mag, (fy - 4.30) / mag
        v_bl = bm_fascia.verts.new((fx - nx * 0.06, fy - ny * 0.06, 0.91))
        v_tl = bm_fascia.verts.new((fx - nx * 0.06, fy - ny * 0.06, 1.10))
        v_to = bm_fascia.verts.new((fx + nx * 0.022, fy + ny * 0.022, 1.10))
        v_bo = bm_fascia.verts.new((fx + nx * 0.022, fy + ny * 0.022, 0.91))
        band_verts.append((v_bl, v_tl, v_to, v_bo))
    for i in range(len(band_verts) - 1):
        r0, r1 = band_verts[i], band_verts[i + 1]
        for k in range(4):
            nk = (k + 1) % 4
            bm_fascia.faces.new((r0[k], r0[nk], r1[nk], r1[k]))
    bm_fascia.faces.new(band_verts[0][::-1])
    bm_fascia.faces.new(band_verts[-1])
    bmesh.ops.recalc_face_normals(bm_fascia, faces=bm_fascia.faces)
    bmesh.ops.bevel(bm_fascia, geom=list(bm_fascia.edges), offset=0.010, segments=3, affect='EDGES', clamp_overlap=True)
    fm = bpy.data.meshes.new("Chollima_NoseFasciaBand")
    bm_fascia.to_mesh(fm)
    bm_fascia.free()
    f_obj = bpy.data.objects.new("Chollima_NoseFasciaBand", fm)
    col.objects.link(f_obj)
    f_obj.data.materials.append(mats["ext_dark_metal"])
    apply_clean_normals(f_obj, angle_deg=35.0)

    # Flush center intake grille integrated into fascia (x=-0.50..0.50)
    add_beveled_box("Chollima_GrilleBacking", (0.98, 0.14, 0.17), (0.0, 4.91, 1.005), col, mats["rubber_seal"], bevel_width=0.012)
    for gs in (-0.048, 0.0, 0.048):
        add_beveled_box(f"Chollima_GrilleSlat_{gs:.3f}", (0.92, 0.14, 0.014), (0.0, 4.94, 1.005 + gs), col, mats["ext_dark_metal"], bevel_width=0.004)

    # Flush integrated twin-projector headlights + amber marker strips placed cleanly proud of nose outer skin
    for sx in (-1.0, 1.0):
        _, (hx_a, _) = eval_hull_point_y_z(4.84, 1.015, side=sx)
        _, (hx_b, _) = eval_hull_point_y_z(4.74, 1.015, side=sx)
        _, (hx_m, _) = eval_hull_point_y_z(4.60, 0.965, side=sx)
        rot_z = math.radians(-sx * 28.0)
        add_beveled_box(f"Chollima_HeadlightPocket_{sx:.0f}", (0.28, 0.08, 0.13), (0.5 * (hx_a + hx_b) + sx * 0.022, 4.815, 1.015),
                        col, mats["ext_dark_metal"], bevel_width=0.020, bevel_segs=3, rot=(0, 0, rot_z))
        add_cylinder(f"Chollima_HeadlightRingA_{sx:.0f}", 0.043, 0.048, (hx_a + sx * 0.042, 4.910, 1.015),
                     col, mats["steel_bright"], segs=20, rot=(math.radians(90), 0, rot_z))
        add_cylinder(f"Chollima_HeadlightLensA_{sx:.0f}", 0.036, 0.058, (hx_a + sx * 0.048, 4.920, 1.015),
                     col, mats["glow_headlight"], segs=20, rot=(math.radians(90), 0, rot_z))
        add_cylinder(f"Chollima_HeadlightRingB_{sx:.0f}", 0.044, 0.045, (hx_b + sx * 0.036, 4.785, 1.015),
                     col, mats["steel_bright"], segs=20, rot=(math.radians(90), 0, rot_z))
        add_cylinder(f"Chollima_HeadlightLensB_{sx:.0f}", 0.036, 0.056, (hx_b + sx * 0.042, 4.795, 1.015),
                     col, mats["glow_headlight"], segs=20, rot=(math.radians(90), 0, rot_z))
        add_beveled_box(f"Chollima_AmberMarker_{sx:.0f}", (0.125, 0.05, 0.030), (hx_m + sx * 0.042, 4.625, 0.965),
                        col, mats["glow_amber"], bevel_width=0.009, bevel_segs=2, rot=(0, 0, math.radians(-sx * 46.0)))

    # Recessed tow shackles on the sculpted front chin
    for sx in (-0.42, 0.42):
        add_beveled_box(f"Chollima_TowShackle_{sx:.2f}", (0.08, 0.14, 0.065), (sx, 4.91, 0.54), col, mats["steel_bright"], bevel_width=0.015)

    # 7. Detailed Sculpted Rear Stern: Service Hatch Seal + Tail-Light Clusters + Lower Diffuser Bumper
    if "glow_red" not in mats:
        mats["glow_red"] = make_mat("glow_red", (1.0, 0.16, 0.14), metallic=0.0, roughness=0.18, emission=(1.0, 0.14, 0.12), emission_strength=4.2)
    # Recessed service hatch outline on mid-rear
    add_beveled_box("Chollima_RearHatchTrim", (1.06, 0.08, 0.44), (0.0, -5.14, 1.38), col, mats["ext_dark_metal"], bevel_width=0.018)
    add_beveled_box("Chollima_RearHatchLatch", (0.16, 0.06, 0.045), (0.0, -5.19, 1.24), col, mats["steel_bright"], bevel_width=0.008)
    # Lower contoured rear diffuser bumper
    add_beveled_box("Chollima_RearBumper", (1.76, 0.24, 0.18), (0.0, -5.08, 0.72), col, mats["ext_dark_metal"], bevel_width=0.045, bevel_segs=3)
    # Left & right sculpted tail-light clusters (crimson brake + amber turn)
    for sx in (-0.68, 0.68):
        rot_z = math.radians(sx * 16.0)
        add_beveled_box(f"Chollima_RearTailBezel_{sx:.2f}", (0.30, 0.10, 0.10), (sx, -5.13, 1.02), col, mats["ext_dark_metal"], bevel_width=0.018, rot=(0, 0, rot_z))
        add_beveled_box(f"Chollima_RearBrake_{sx:.2f}", (0.15, 0.08, 0.055), (sx * 0.90, -5.16, 1.02), col, mats["glow_red"], bevel_width=0.010, rot=(0, 0, rot_z))
        add_beveled_box(f"Chollima_RearAmber_{sx:.2f}", (0.09, 0.08, 0.055), (sx * 1.12, -5.13, 1.02), col, mats["glow_amber"], bevel_width=0.010, rot=(0, 0, rot_z))

    # 8. Smooth Contoured Undercarriage Chassis Fairing Transitioning Seamlessly to Nose Chin
    chassis_stations = [
        (-4.65, [(-0.92, 0.26), (0.92, 0.26), (1.06, 0.46), (-1.06, 0.46)]),
        (-3.95, [(-1.14, 0.22), (1.14, 0.22), (1.28, 0.46), (-1.28, 0.46)]),
        (2.45,  [(-1.14, 0.22), (1.14, 0.22), (1.28, 0.46), (-1.28, 0.46)]),
        (3.45,  [(-1.00, 0.27), (1.00, 0.27), (1.18, 0.49), (-1.18, 0.49)]),
        (4.15,  [(-0.84, 0.34), (0.84, 0.34), (1.06, 0.53), (-1.06, 0.53)]),
        (4.60,  [(-0.68, 0.42), (0.68, 0.42), (0.92, 0.57), (-0.92, 0.57)]),
        (4.90,  [(-0.52, 0.48), (0.52, 0.48), (0.76, 0.60), (-0.76, 0.60)]),
    ]
    bm_ch = bmesh.new()
    ch_rings = [[bm_ch.verts.new((pt[0], cy, pt[1])) for pt in pts] for cy, pts in chassis_stations]
    for ri in range(len(ch_rings) - 1):
        for k in range(4):
            nk = (k + 1) % 4
            bm_ch.faces.new((ch_rings[ri][k], ch_rings[ri][nk], ch_rings[ri + 1][nk], ch_rings[ri + 1][k]))
    bm_ch.faces.new(ch_rings[0][::-1])
    bm_ch.faces.new(ch_rings[-1])
    bmesh.ops.recalc_face_normals(bm_ch, faces=bm_ch.faces)
    bmesh.ops.bevel(bm_ch, geom=list(bm_ch.edges), offset=0.035, segments=3, affect='EDGES', clamp_overlap=True)
    ch_mesh = bpy.data.meshes.new("Chollima_ChassisFairing")
    bm_ch.to_mesh(ch_mesh)
    bm_ch.free()
    ch_obj = bpy.data.objects.new("Chollima_ChassisFairing", ch_mesh)
    col.objects.link(ch_obj)
    ch_obj.data.materials.append(mats["ext_dark_metal"])
    apply_clean_normals(ch_obj, angle_deg=35.0)

    # Chassis side ribs & warm-amber clearance marker lights
    for sx in (-1.0, 1.0):
        for my in (-3.15, -0.75, 1.85):
            add_beveled_box(f"Chollima_ChassisMarker_{sx:.0f}_{my:.2f}", (0.04, 0.14, 0.045), (sx * 1.20, my, 0.32),
                            col, mats["glow_amber"], bevel_width=0.008)
        for ry in (-2.05, 0.45):
            add_beveled_box(f"Chollima_ChassisHatch_{sx:.0f}_{ry:.2f}", (0.04, 0.72, 0.12), (sx * 1.21, ry, 0.34),
                            col, mats["rubber_seal"], bevel_width=0.01)

    # 4 Chamfered Hover-Pad Pods tucked cleanly into chassis bays
    for sx in (-0.82, 0.82):
        for sy in (-2.70, 2.05):
            add_beveled_box(f"Chollima_HoverPod_{sx:.2f}_{sy:.2f}", (0.52, 1.18, 0.13), (sx, sy, 0.17), col, mats["ext_dark_metal"], bevel_width=0.03)
            add_beveled_box(f"Chollima_HoverCollar_{sx:.2f}_{sy:.2f}", (0.44, 1.04, 0.04), (sx, sy, 0.11), col, mats["steel_bright"], bevel_width=0.01)
            add_beveled_box(f"Chollima_HoverGlow_{sx:.2f}_{sy:.2f}", (0.34, 0.90, 0.03), (sx, sy, 0.095), col, mats["glow_thruster"], bevel_width=0.008)

    # Cab Overhead Warm Dome Light Fixtures (physical recessed housings + warm diffuser lenses)
    for sx in (-0.42, 0.42):
        tag = "L" if sx < 0 else "R"
        add_cylinder(f"Cab_DomeLightHousing_{tag}", 0.095, 0.030, (sx, 2.28, 2.79), col, mats["dark_metal"], segs=20)
        add_cylinder(f"Cab_DomeLightLens_{tag}", 0.075, 0.018, (sx, 2.28, 2.772), col, mats["glow_cabin_warm"], segs=20)

    # 9. Safe Tapered Interior Floor Deck (strictly inside hull envelope)
    floor_stations = [
        (-3.80, [(-1.30, 0.58), (1.30, 0.58), (1.30, 0.66), (-1.30, 0.66)]),
        (2.40,  [(-1.36, 0.58), (1.36, 0.58), (1.36, 0.66), (-1.36, 0.66)]),
        (3.60,  [(-1.05, 0.58), (1.05, 0.58), (1.05, 0.66), (-1.05, 0.66)]),
    ]
    bm_fl = bmesh.new()
    fl_rings = [[bm_fl.verts.new((pt[0], fy, pt[1])) for pt in pts] for fy, pts in floor_stations]
    for ri in range(len(fl_rings) - 1):
        for k in range(4):
            nk = (k + 1) % 4
            bm_fl.faces.new((fl_rings[ri][k], fl_rings[ri][nk], fl_rings[ri + 1][nk], fl_rings[ri + 1][k]))
    bm_fl.faces.new(fl_rings[0][::-1])
    bm_fl.faces.new(fl_rings[-1])
    bmesh.ops.recalc_face_normals(bm_fl, faces=bm_fl.faces)
    fl_mesh = bpy.data.meshes.new("Int_FloorDeck")
    bm_fl.to_mesh(fl_mesh)
    bm_fl.free()
    fl_obj = bpy.data.objects.new("Int_FloorDeck", fl_mesh)
    col.objects.link(fl_obj)
    fl_obj.data.materials.append(mats["wood_warm"])


def setup_render():
    scene = bpy.context.scene
    for eng in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE", "CYCLES"):
        try:
            scene.render.engine = eng
            break
        except Exception:
            continue
    scene.render.resolution_x = 1440
    scene.render.resolution_y = 810
    scene.render.image_settings.file_format = 'PNG'
    try:
        scene.view_settings.view_transform = 'AgX'
        scene.view_settings.look = 'AgX - Medium High Contrast'
    except Exception:
        pass

    world = bpy.data.worlds.new("ShinkaiSky")
    scene.world = world
    world.use_nodes = True
    w_nt = world.node_tree
    bg = w_nt.nodes.get("Background")
    if bg:
        tc = w_nt.nodes.new("ShaderNodeTexCoord")
        sep = w_nt.nodes.new("ShaderNodeSeparateXYZ")
        ramp = w_nt.nodes.new("ShaderNodeValToRGB")
        ramp.color_ramp.elements[0].position = 0.0
        ramp.color_ramp.elements[0].color = (0.72, 0.80, 0.88, 1.0)
        e_mid = ramp.color_ramp.elements.new(0.28)
        e_mid.color = (0.42, 0.64, 0.92, 1.0)
        ramp.color_ramp.elements[-1].position = 0.85
        ramp.color_ramp.elements[-1].color = (0.16, 0.36, 0.74, 1.0)
        w_nt.links.new(tc.outputs["Generated"], sep.inputs["Vector"])
        w_nt.links.new(sep.outputs["Z"], ramp.inputs["Fac"])
        w_nt.links.new(ramp.outputs["Color"], bg.inputs["Color"])
        bg.inputs["Strength"].default_value = 1.20

    sun = bpy.data.lights.new("ShinkaiSun", type='SUN')
    sun.energy = 4.2
    sun.color = (1.0, 0.92, 0.78)
    so = bpy.data.objects.new("ShinkaiSun", sun)
    scene.collection.objects.link(so)
    so.rotation_euler = (math.radians(42), math.radians(18), math.radians(-38))

    fill = bpy.data.lights.new("SkyFill", type='AREA')
    fill.energy = 900.0
    fill.color = (0.62, 0.82, 1.0)
    fill.size = 16.0
    fo = bpy.data.objects.new("SkyFill", fill)
    scene.collection.objects.link(fo)
    fo.location = (-12.0, -9.0, -3.5)
    fo.rotation_euler = (Vector((0, 0, 1.5)) - fo.location).to_track_quat('-Z', 'Y').to_euler()

    rim = bpy.data.lights.new("MetalRim", type='AREA')
    rim.energy = 1400.0
    rim.color = (0.86, 0.94, 1.0)
    rim.size = 10.0
    ro = bpy.data.objects.new("MetalRim", rim)
    scene.collection.objects.link(ro)
    ro.location = (0.0, -10.5, 6.5)
    ro.rotation_euler = (Vector((0, 0, 1.5)) - ro.location).to_track_quat('-Z', 'Y').to_euler()

    cam_d = bpy.data.cameras.new("PreviewCam")
    cam_o = bpy.data.objects.new("PreviewCam", cam_d)
    scene.collection.objects.link(cam_o)
    scene.camera = cam_o
    return scene, cam_o


def render_view(scene, cam_o, loc, target, out_name, lens=42):
    cam_o.data.lens = lens
    cam_o.location = Vector(loc)
    cam_o.rotation_euler = (Vector(target) - cam_o.location).to_track_quat('-Z', 'Y').to_euler()
    scene.render.filepath = os.path.join(PREVIEW_DIR, out_name)
    bpy.ops.render.render(write_still=True)


def main():
    clear_scene()
    mats = create_materials()
    build_part1_hull(mats)
    scene, cam = setup_render()

    render_view(scene, cam, (8.6, 7.6, 3.1), (0.0, 0.2, 1.45), "p1_01_front34.png", lens=40)
    render_view(scene, cam, (3.1, 7.2, 1.85), (0.0, 4.1, 1.15), "p1_02_nose_closeup.png", lens=45)
    render_view(scene, cam, (5.2, 1.4, 1.85), (1.1, 0.9, 1.55), "p1_03_sidewin_door_closeup.png", lens=40)
    render_view(scene, cam, (-7.2, -7.4, 0.95), (0.0, -0.8, 1.15), "p1_04_belly_rear34.png", lens=38)
    print("PART1_BUILD_OK")


if __name__ == "__main__":
    main()
