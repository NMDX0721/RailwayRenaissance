import math
import os
import bpy
import bmesh
from mathutils import Vector

ROOT_DIR = r"D:\Unity Project\RailwayRenaissance"
OUT_DIR = os.path.join(ROOT_DIR, "Assets", "Resources", "Models", "World")
PREVIEW_DIR = r"C:\Users\Oe_Lee\.gemini\antigravity\brain\7ceaf691-8463-46c6-9bc6-6809dfe206be\sand_craft_preview"

os.makedirs(OUT_DIR, exist_ok=True)
os.makedirs(PREVIEW_DIR, exist_ok=True)


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def make_mat(name, base_color, metallic=0.15, roughness=0.45, emission=None, emission_strength=0.0, alpha=1.0):
    mat = bpy.data.materials.get(name)
    if mat is None:
        mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = (*base_color, 1.0)
        bsdf.inputs["Metallic"].default_value = metallic
        bsdf.inputs["Roughness"].default_value = roughness
        if alpha < 1.0 and "Alpha" in bsdf.inputs:
            bsdf.inputs["Alpha"].default_value = alpha
        if emission is not None and "Emission Color" in bsdf.inputs:
            bsdf.inputs["Emission Color"].default_value = (*emission, 1.0)
            bsdf.inputs["Emission Strength"].default_value = emission_strength
    return mat


def create_materials():
    return {
        "hull_primary": make_mat("hull_primary", (0.08, 0.22, 0.56), metallic=0.25, roughness=0.34),
        "hull_cruiser": make_mat("hull_cruiser", (0.30, 0.36, 0.43), metallic=0.38, roughness=0.42),
        "hull_interior": make_mat("hull_interior", (0.24, 0.26, 0.23), metallic=0.08, roughness=0.68),
        "trim_gold": make_mat("trim_gold", (0.90, 0.72, 0.24), metallic=0.74, roughness=0.26),
        "trim_red": make_mat("trim_red", (0.76, 0.14, 0.12), metallic=0.12, roughness=0.48),
        "dark_metal": make_mat("dark_metal", (0.14, 0.15, 0.18), metallic=0.58, roughness=0.44),
        "steel_bright": make_mat("steel_bright", (0.62, 0.66, 0.72), metallic=0.78, roughness=0.28),
        "wood_warm": make_mat("wood_warm", (0.46, 0.28, 0.14), metallic=0.04, roughness=0.52),
        "seat_olive": make_mat("seat_olive", (0.28, 0.36, 0.22), metallic=0.02, roughness=0.72),
        "fabric_warm": make_mat("fabric_warm", (0.78, 0.68, 0.60), metallic=0.0, roughness=0.82),
        "glass_canopy": make_mat("glass_canopy", (0.12, 0.24, 0.38), metallic=0.15, roughness=0.06, alpha=0.28),
        "glow_headlight": make_mat("glow_headlight", (1.0, 0.96, 0.82), metallic=0.0, roughness=0.18,
                                   emission=(1.0, 0.94, 0.76), emission_strength=4.5),
        "glow_amber": make_mat("glow_amber", (1.0, 0.62, 0.15), metallic=0.0, roughness=0.22,
                               emission=(1.0, 0.58, 0.12), emission_strength=3.5),
        "glow_screen_cyan": make_mat("glow_screen_cyan", (0.12, 0.62, 0.88), metallic=0.0, roughness=0.15,
                                     emission=(0.14, 0.68, 0.96), emission_strength=2.8),
        "glow_cabin_warm": make_mat("glow_cabin_warm", (1.0, 0.84, 0.56), metallic=0.0, roughness=0.20,
                                    emission=(1.0, 0.82, 0.52), emission_strength=3.8),
        "glow_thruster": make_mat("glow_thruster", (0.36, 0.82, 1.0), metallic=0.0, roughness=0.20,
                                  emission=(0.30, 0.82, 1.0), emission_strength=5.5),
        "glow_nav_red": make_mat("glow_nav_red", (0.98, 0.18, 0.14), metallic=0.0, roughness=0.22,
                                 emission=(1.0, 0.16, 0.10), emission_strength=4.0),
        "glow_nav_green": make_mat("glow_nav_green", (0.16, 0.94, 0.38), metallic=0.0, roughness=0.22,
                                   emission=(0.15, 1.0, 0.36), emission_strength=4.0),
    }


def add_lofted_mesh(name, stations, collection, mat, cap_ends=True, smooth=True):
    bm = bmesh.new()
    rings = []
    for y, pts in stations:
        rings.append([bm.verts.new((x, y, z)) for (x, z) in pts])
    n = len(rings[0])
    for r_i in range(len(rings) - 1):
        r0, r1 = rings[r_i], rings[r_i + 1]
        for i in range(n):
            j = (i + 1) % n
            bm.faces.new((r0[i], r0[j], r1[j], r1[i]))
    if cap_ends:
        bm.faces.new(rings[0][::-1])
        bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    collection.objects.link(obj)
    obj.data.materials.append(mat)
    if smooth:
        for p in obj.data.polygons:
            p.use_smooth = True
    return obj


def add_beveled_box(name, size, center, collection, mat, bevel_width=0.03, bevel_segs=2, rot=(0, 0, 0)):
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
    collection.objects.link(obj)
    obj.location = center
    obj.rotation_euler = rot
    obj.data.materials.append(mat)
    for p in obj.data.polygons:
        p.use_smooth = True
    return obj


def add_cylinder(name, radius, depth, center, collection, mat, segs=24, rot=(0, 0, 0), radius2=None):
    bm = bmesh.new()
    r2 = radius if radius2 is None else radius2
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segs, radius1=radius, radius2=r2, depth=depth)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    collection.objects.link(obj)
    obj.location = center
    obj.rotation_euler = rot
    obj.data.materials.append(mat)
    for p in obj.data.polygons:
        p.use_smooth = True
    return obj


def add_sphere(name, radius, center, collection, mat, segs=16):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=segs // 2, radius=radius)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    collection.objects.link(obj)
    obj.location = center
    obj.data.materials.append(mat)
    for p in obj.data.polygons:
        p.use_smooth = True
    return obj


def add_pipe(name, pts, radius, collection, mat, segs=10):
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
    collection.objects.link(obj)
    obj.data.materials.append(mat)
    return obj


def apply_boolean_cut(target_obj, cutter_obj):
    bpy.context.view_layer.objects.active = target_obj
    mod = target_obj.modifiers.new(name="Cut", type='BOOLEAN')
    mod.operation = 'DIFFERENCE'
    mod.object = cutter_obj
    bpy.ops.object.modifier_apply(modifier=mod.name)
    bpy.data.objects.remove(cutter_obj, do_unlink=True)


def chollima_section(half_w, z_bot, z_waist, z_shoulder, z_top, top_w_ratio=0.72):
    hw = half_w
    tw = half_w * top_w_ratio
    mw = half_w * (0.90 + 0.10 * top_w_ratio)
    return [
        (-hw * 0.62, z_bot),
        (hw * 0.62, z_bot),
        (hw * 0.88, z_bot + (z_waist - z_bot) * 0.25),
        (hw * 0.99, z_bot + (z_waist - z_bot) * 0.62),
        (hw, z_waist),
        (mw, z_shoulder),
        (tw * 1.06, z_top - 0.28),
        (tw * 0.86, z_top - 0.10),
        (tw * 0.42, z_top),
        (-tw * 0.42, z_top),
        (-tw * 0.86, z_top - 0.10),
        (-tw * 1.06, z_top - 0.28),
        (-mw, z_shoulder),
        (-hw, z_waist),
        (-hw * 0.99, z_bot + (z_waist - z_bot) * 0.62),
        (-hw * 0.88, z_bot + (z_waist - z_bot) * 0.25),
    ]


def build_chollima(mats):
    col = bpy.data.collections.new("WF_SandCraft_Chollima")
    bpy.context.scene.collection.children.link(col)

    # 1. Hollow Fuselage Shell (outer hull_primary + inner hull_interior via Solidify + clean Boolean window cutouts)
    stations = [
        (-5.20, chollima_section(0.72, 0.72, 1.35, 2.02, 2.36, 0.54)),
        (-4.72, chollima_section(1.40, 0.48, 1.30, 2.45, 2.86, 0.68)),
        (-3.60, chollima_section(1.65, 0.35, 1.25, 2.62, 3.04, 0.74)),
        (-1.80, chollima_section(1.68, 0.32, 1.25, 2.66, 3.07, 0.75)),
        (0.40,  chollima_section(1.68, 0.32, 1.25, 2.66, 3.06, 0.75)),
        (1.85,  chollima_section(1.66, 0.32, 1.24, 2.60, 2.98, 0.74)),
        (2.55,  chollima_section(1.61, 0.34, 1.23, 2.48, 2.80, 0.72)),
        (3.85,  chollima_section(1.45, 0.36, 1.16, 2.02, 2.22, 0.66)),
        (4.68,  chollima_section(1.22, 0.40, 1.05, 1.54, 1.70, 0.62)),
        (5.16,  chollima_section(0.84, 0.48, 0.88, 1.18, 1.28, 0.54)),
        (5.34,  chollima_section(0.40, 0.58, 0.76, 0.92, 0.98, 0.50)),
    ]
    hull = add_lofted_mesh("Chollima_Fuselage", stations, col, mats["hull_primary"], smooth=True)
    hull.data.materials.append(mats["hull_interior"])  # slot 1 for inner shell

    bpy.context.view_layer.objects.active = hull
    sol = hull.modifiers.new(name="WallThickness", type='SOLIDIFY')
    sol.thickness = 0.08
    sol.offset = -1.0
    sol.material_offset = 1
    sol.material_offset_rim = 1
    bpy.ops.object.modifier_apply(modifier=sol.name)

    # Boolean cutouts: Front panoramic windshield, side cab windows, right living cabin panoramic window
    ws_cut = add_beveled_box("Cut_Windshield", (2.10, 1.55, 0.55), (0.0, 3.24, 2.25), col, mats["dark_metal"], bevel_width=0.0, rot=(math.radians(-30.5), 0.0, 0.0))
    apply_boolean_cut(hull, ws_cut)

    for sx in (-1.0, 1.0):
        sc_cut = add_beveled_box(f"Cut_SideCab_{sx:.0f}", (0.60, 1.12, 0.46), (sx * 1.44, 2.85, 1.98), col, mats["dark_metal"], bevel_width=0.0, rot=(0.0, math.radians(sx * 14.0), math.radians(-sx * 9.0)))
        apply_boolean_cut(hull, sc_cut)

    # Right-side panoramic living cabin window (matching cabin_interior.png)
    pan_cut = add_beveled_box("Cut_CabinPanWin", (0.60, 2.05, 0.86), (1.60, -0.75, 1.92), col, mats["dark_metal"], bevel_width=0.0)
    apply_boolean_cut(hull, pan_cut)

    # 2. Flush Glass Panes & Mullion / Wipers (zero overhang)
    ws_bot = [(-1.02, 1.88), (1.02, 1.88), (1.00, 1.94), (-1.00, 1.94)]
    ws_top = [(-0.88, 2.58), (0.88, 2.58), (0.86, 2.64), (-0.86, 2.64)]
    add_lofted_mesh("Chollima_FrontWindshield", [(3.88, ws_bot), (2.68, ws_top)], col, mats["glass_canopy"])
    add_beveled_box("Chollima_WindshieldMullion", (0.08, 1.42, 0.09), (0.0, 3.28, 2.26), col, mats["dark_metal"], bevel_width=0.015, rot=(math.radians(-30.5), 0.0, 0.0))
    for sx in (-0.42, 0.42):
        add_beveled_box(f"Chollima_Wiper_{sx:.1f}", (0.03, 0.58, 0.03), (sx, 3.55, 2.13), col, mats["dark_metal"], bevel_width=0.005, rot=(math.radians(-30.5), 0.0, math.radians(sx * 15.0)))

    for sx in (-1.0, 1.0):
        add_beveled_box(f"Chollima_SideCabGlass_{sx:.0f}", (0.04, 1.08, 0.44), (sx * 1.42, 2.85, 1.98), col, mats["glass_canopy"], bevel_width=0.01, rot=(0.0, math.radians(sx * 14.0), math.radians(-sx * 9.0)))

    # Right-side panoramic cabin window: 4-bar open frame + clear glass
    add_beveled_box("Chollima_CabinPanFrameT", (0.10, 2.16, 0.06), (1.58, -0.75, 2.36), col, mats["dark_metal"], bevel_width=0.015)
    add_beveled_box("Chollima_CabinPanFrameB", (0.10, 2.16, 0.06), (1.58, -0.75, 1.48), col, mats["dark_metal"], bevel_width=0.015)
    add_beveled_box("Chollima_CabinPanFrameF", (0.10, 0.06, 0.92), (1.58, 0.30, 1.92), col, mats["dark_metal"], bevel_width=0.015)
    add_beveled_box("Chollima_CabinPanFrameR", (0.10, 0.06, 0.92), (1.58, -1.80, 1.92), col, mats["dark_metal"], bevel_width=0.015)
    add_beveled_box("Chollima_CabinPanGlass", (0.03, 2.02, 0.82), (1.60, -0.75, 1.92), col, mats["glass_canopy"], bevel_width=0.01)

    # Contoured structural seam ribs & gold waist stripes (cap_ends=False so interior stays 100% open!)
    for ry, hw, zb, zw, zs, zt, twr in [
        (-3.25, 1.66, 0.35, 1.25, 2.63, 3.05, 0.74),
        (0.55,  1.68, 0.32, 1.25, 2.66, 3.06, 0.75),
        (1.90,  1.66, 0.32, 1.24, 2.59, 2.97, 0.74),
    ]:
        rib_sec = chollima_section(hw * 1.012, zb - 0.015, zw, zs + 0.015, zt + 0.02, twr)
        add_lofted_mesh(f"Chollima_SeamRib_{ry:.1f}", [(ry - 0.025, rib_sec), (ry + 0.025, rib_sec)], col, mats["dark_metal"], cap_ends=False)

    stripe_stations = [(-4.50, 1.42), (-3.60, 1.63), (-1.80, 1.66), (0.40, 1.66), (1.85, 1.64), (2.55, 1.59), (3.85, 1.43), (4.55, 1.22)]
    for sz in (0.76, 0.94):
        s_ring = [(sy, [(-hw * 0.98, sz - 0.024), (hw * 0.98, sz - 0.024), (hw * 0.98, sz + 0.024), (-hw * 0.98, sz + 0.024)]) for sy, hw in stripe_stations]
        add_lofted_mesh(f"Chollima_GoldStripe_{sz:.2f}", s_ring, col, mats["trim_gold"], cap_ends=False, smooth=False)

    # 3. Exterior Nose, Doors, Thruster Pods, Hover Pads, Roof Radiator & Antenna
    add_beveled_box("Chollima_FrontBumper", (2.16, 0.54, 0.22), (0.0, 4.98, 0.54), col, mats["dark_metal"], bevel_width=0.05)
    add_beveled_box("Chollima_FrontGrilleFrame", (1.30, 0.22, 0.28), (0.0, 5.14, 0.86), col, mats["dark_metal"], bevel_width=0.03)
    for gs in (-0.08, 0.0, 0.08):
        add_beveled_box(f"Chollima_GrilleSlat_{gs:.2f}", (1.16, 0.26, 0.03), (0.0, 5.16, 0.86 + gs), col, mats["steel_bright"], bevel_width=0.006)
    for sx in (-1.0, 1.0):
        add_beveled_box(f"Chollima_HeadlightHousing_{sx:.0f}", (0.46, 0.22, 0.20), (sx * 0.78, 4.95, 0.90), col, mats["dark_metal"], bevel_width=0.02)
        add_beveled_box(f"Chollima_Headlight_{sx:.0f}", (0.36, 0.24, 0.13), (sx * 0.78, 4.97, 0.90), col, mats["glow_headlight"], bevel_width=0.015)
        add_beveled_box(f"Chollima_AmberMarker_{sx:.0f}", (0.18, 0.14, 0.07), (sx * 0.96, 4.94, 0.68), col, mats["glow_amber"], bevel_width=0.01)
        add_beveled_box(f"Chollima_TowHook_{sx:.0f}", (0.07, 0.20, 0.09), (sx * 0.52, 5.22, 0.50), col, mats["steel_bright"], bevel_width=0.015)

        add_cylinder(f"Chollima_EmblemRim_{sx:.0f}", 0.42, 0.06, (sx * 1.65, -2.25, 1.56), col, mats["dark_metal"], segs=24, rot=(0, math.radians(90), 0))
        add_cylinder(f"Chollima_Emblem_{sx:.0f}", 0.36, 0.08, (sx * 1.66, -2.25, 1.56), col, mats["trim_gold"], segs=24, rot=(0, math.radians(90), 0))
        add_beveled_box(f"Chollima_DoorFrame_{sx:.0f}", (0.08, 1.02, 1.74), (sx * 1.64, 1.25, 1.38), col, mats["dark_metal"], bevel_width=0.02)
        add_beveled_box(f"Chollima_DoorPort_{sx:.0f}", (0.10, 0.38, 0.48), (sx * 1.65, 1.25, 1.84), col, mats["glass_canopy"], bevel_width=0.015)
        add_pipe(f"Chollima_DoorRail_{sx:.0f}", [(sx * 1.70, 0.78, 0.85), (sx * 1.75, 0.78, 0.85), (sx * 1.75, 0.78, 1.65), (sx * 1.70, 0.78, 1.65)], 0.022, col, mats["steel_bright"])

    for sx in (-1.0, 1.0):
        px = sx * 1.82
        add_beveled_box(f"Chollima_PodCowl_{sx:.0f}", (0.98, 2.75, 1.38), (px, -3.15, 1.24), col, mats["hull_primary"], bevel_width=0.14)
        add_beveled_box(f"Chollima_PodFlangeF_{sx:.0f}", (1.02, 0.13, 1.42), (px, -1.90, 1.24), col, mats["dark_metal"], bevel_width=0.04)
        add_beveled_box(f"Chollima_PodFlangeR_{sx:.0f}", (1.02, 0.13, 1.42), (px, -4.35, 1.24), col, mats["dark_metal"], bevel_width=0.04)
        add_beveled_box(f"Chollima_PodIntake_{sx:.0f}", (0.84, 0.34, 1.16), (px, -1.76, 1.24), col, mats["dark_metal"], bevel_width=0.05)
        for slat in (-0.36, -0.18, 0.0, 0.18, 0.36):
            add_beveled_box(f"Chollima_PodSlat_{sx:.0f}_{slat:.2f}", (0.80, 0.16, 0.04), (px, -1.68, 1.24 + slat), col, mats["steel_bright"], bevel_width=0.01)
        add_cylinder(f"Chollima_PodSpinner_{sx:.0f}", 0.20, 0.28, (px, -1.70, 1.24), col, mats["steel_bright"], segs=16, rot=(math.radians(90), 0, 0), radius2=0.06)
        add_pipe(f"Chollima_PodCoolant_{sx:.0f}", [(px + sx * 0.49, -2.15, 1.65), (px + sx * 0.55, -2.30, 1.65), (px + sx * 0.55, -4.15, 1.65), (px + sx * 0.49, -4.28, 1.55)], 0.04, col, mats["steel_bright"])
        add_beveled_box(f"Chollima_PodNozzle_{sx:.0f}", (0.84, 0.42, 1.14), (px, -4.48, 1.24), col, mats["dark_metal"], bevel_width=0.06)
        add_beveled_box(f"Chollima_PodGlow_{sx:.0f}", (0.62, 0.14, 0.88), (px, -4.66, 1.24), col, mats["glow_thruster"], bevel_width=0.03)

    add_beveled_box("Chollima_RearVent", (1.28, 0.44, 0.64), (0.0, -4.96, 1.62), col, mats["dark_metal"], bevel_width=0.05)
    add_beveled_box("Chollima_RearGlow", (1.00, 0.12, 0.42), (0.0, -5.15, 1.62), col, mats["glow_thruster"], bevel_width=0.02)
    add_beveled_box("Chollima_BellySkirt", (2.54, 7.60, 0.30), (0.0, -0.15, 0.22), col, mats["dark_metal"], bevel_width=0.05)
    for sx in (-0.98, 0.98):
        for sy in (-2.70, 2.35):
            add_cylinder(f"Chollima_HoverStrut_{sx:.1f}_{sy:.1f}", 0.11, 0.26, (sx, sy, 0.20), col, mats["steel_bright"], segs=12)
            add_beveled_box(f"Chollima_HoverPad_{sx:.1f}_{sy:.1f}", (0.62, 1.44, 0.13), (sx, sy, 0.10), col, mats["dark_metal"], bevel_width=0.03)
            add_beveled_box(f"Chollima_HoverGlow_{sx:.1f}_{sy:.1f}", (0.44, 1.08, 0.05), (sx, sy, 0.04), col, mats["glow_thruster"], bevel_width=0.01)

    add_beveled_box("Chollima_RoofRadiator", (1.46, 2.65, 0.16), (0.0, -1.15, 3.08), col, mats["dark_metal"], bevel_width=0.03)
    for fy in (-0.45, -1.65):
        add_cylinder(f"Chollima_RoofFanRing_{fy:.2f}", 0.40, 0.09, (0.0, fy, 3.16), col, mats["steel_bright"], segs=20)
        add_cylinder(f"Chollima_RoofFanHub_{fy:.2f}", 0.13, 0.11, (0.0, fy, 3.17), col, mats["dark_metal"], segs=12)
    add_cylinder("Chollima_AntennaBase", 0.35, 0.20, (0.0, -2.65, 3.12), col, mats["dark_metal"], segs=24)
    add_cylinder("Chollima_AntennaRing", 0.23, 0.13, (0.0, -2.65, 3.23), col, mats["trim_gold"], segs=24)
    add_cylinder("Chollima_AntennaMast", 0.05, 1.12, (0.0, -2.31, 3.66), col, mats["dark_metal"], segs=12, rot=(math.radians(-34.0), 0.0, 0.0))
    add_sphere("Chollima_AntennaTip", 0.095, (0.0, -1.98, 4.13), col, mats["trim_gold"], segs=16)
    add_sphere("Chollima_TailStrobe", 0.10, (0.0, -4.55, 2.94), col, mats["glow_nav_red"], segs=12)

    # =========================================================================
    # 4. FULL 0721 INTERIOR: COCKPIT (car_interior.png) + LIVING CABIN (cabin_interior.png)
    # =========================================================================
    # Interior Floor Deck
    add_beveled_box("Int_FloorDeck", (2.75, 7.60, 0.12), (0.0, -0.35, 0.56), col, mats["wood_warm"], bevel_width=0.02)

    # --- A. 0721 COCKPIT (y = +1.70 to +3.90) ---
    # Curved retro dashboard console
    add_beveled_box("Int_DashMain", (2.38, 0.72, 0.68), (0.0, 3.45, 1.24), col, mats["dark_metal"], bevel_width=0.05)
    add_beveled_box("Int_DashVisor", (2.42, 0.58, 0.08), (0.0, 3.40, 1.62), col, mats["hull_interior"], bevel_width=0.02)

    # Left analog dials (Speed & Altitude) + green sub-gauges
    for gx, gr in ((-0.78, 0.15), (-0.44, 0.15)):
        add_cylinder(f"Int_GaugeBezel_{gx:.2f}", gr, 0.06, (gx, 3.10, 1.42), col, mats["trim_gold"], segs=20, rot=(math.radians(78), 0, 0))
        add_cylinder(f"Int_GaugeFace_{gx:.2f}", gr * 0.84, 0.07, (gx, 3.09, 1.42), col, mats["dark_metal"], segs=20, rot=(math.radians(78), 0, 0))

    # Center Navigation Map Screen (glow_screen_cyan) + 5 toggle switches + Emergency Stop
    add_beveled_box("Int_CenterMapFrame", (0.58, 0.06, 0.42), (0.0, 3.11, 1.38), col, mats["dark_metal"], bevel_width=0.015, rot=(math.radians(-12), 0, 0))
    add_beveled_box("Int_CenterMapScreen", (0.50, 0.07, 0.34), (0.0, 3.10, 1.38), col, mats["glow_screen_cyan"], bevel_width=0.01, rot=(math.radians(-12), 0, 0))
    for sw_i in range(5):
        sx = -0.18 + sw_i * 0.09
        add_cylinder(f"Int_Toggle_{sw_i}", 0.014, 0.06, (sx, 3.06, 1.04), col, mats["steel_bright"], segs=8, rot=(math.radians(55), 0, 0))
    add_beveled_box("Int_EStopBox", (0.14, 0.08, 0.16), (0.34, 3.07, 1.06), col, mats["trim_red"], bevel_width=0.015)
    add_sphere("Int_EStopCap", 0.042, (0.34, 3.02, 1.06), col, mats["glow_nav_red"], segs=12)

    # Right secondary radar CRT + golden Chollima horse figurine on plinth
    add_beveled_box("Int_RightCRTFrame", (0.46, 0.06, 0.30), (0.72, 3.12, 1.12), col, mats["dark_metal"], bevel_width=0.015, rot=(math.radians(-12), 0, 0))
    add_beveled_box("Int_RightCRTScreen", (0.38, 0.07, 0.22), (0.72, 3.11, 1.12), col, mats["glow_screen_cyan"], bevel_width=0.01, rot=(math.radians(-12), 0, 0))
    add_beveled_box("Int_ChollimaPlinth", (0.24, 0.14, 0.08), (0.82, 3.22, 1.68), col, mats["wood_warm"], bevel_width=0.015)
    add_beveled_box("Int_ChollimaHorseBody", (0.07, 0.16, 0.08), (0.82, 3.22, 1.79), col, mats["trim_gold"], bevel_width=0.02, rot=(math.radians(-20), 0, 0))
    add_beveled_box("Int_ChollimaHorseHead", (0.04, 0.08, 0.09), (0.82, 3.28, 1.87), col, mats["trim_gold"], bevel_width=0.015, rot=(math.radians(25), 0, 0))

    # Center console pedestal with silver thermos flask & matchbox
    add_beveled_box("Int_CenterPedestal", (0.46, 0.92, 0.44), (0.0, 2.75, 0.80), col, mats["dark_metal"], bevel_width=0.03)
    add_cylinder("Int_Thermos", 0.065, 0.28, (-0.12, 2.65, 1.16), col, mats["steel_bright"], segs=16)
    add_cylinder("Int_ThermosCap", 0.067, 0.07, (-0.12, 2.65, 1.32), col, mats["dark_metal"], segs=16)

    # Overhead Rearview Mirror + Hanging Red/Gold Chollima Knot
    add_beveled_box("Int_Mirror", (0.54, 0.05, 0.14), (0.0, 3.05, 2.48), col, mats["dark_metal"], bevel_width=0.015)
    add_cylinder("Int_HangingMedallion", 0.06, 0.02, (0.0, 3.04, 2.28), col, mats["trim_gold"], segs=16, rot=(math.radians(90), 0, 0))
    add_cylinder("Int_HangingTassel", 0.025, 0.14, (0.0, 3.04, 2.15), col, mats["trim_red"], segs=10)

    # Twin Olive-Green High-Back Crew Seats with Gold Crests & Red Trim
    for sx in (-0.66, 0.66):
        add_beveled_box(f"Int_SeatBase_{sx:.2f}", (0.62, 0.60, 0.16), (sx, 2.38, 0.84), col, mats["seat_olive"], bevel_width=0.04)
        add_beveled_box(f"Int_SeatBack_{sx:.2f}", (0.58, 0.18, 0.88), (sx, 2.12, 1.32), col, mats["seat_olive"], bevel_width=0.04, rot=(math.radians(-10), 0, 0))
        add_beveled_box(f"Int_SeatCrest_{sx:.2f}", (0.28, 0.04, 0.14), (sx, 2.04, 1.62), col, mats["trim_gold"], bevel_width=0.01, rot=(math.radians(-10), 0, 0))
        add_beveled_box(f"Int_SeatBand_{sx:.2f}", (0.48, 0.04, 0.09), (sx, 2.02, 1.44), col, mats["trim_red"], bevel_width=0.01, rot=(math.radians(-10), 0, 0))

    # --- B. 0721 REAR LIVING CABIN (y = -3.40 to +1.60, referencing cabin_interior.png) ---
    # Partition Bulkhead + Sliding Door + Cabin TV + Golden Chollima Plaque
    add_beveled_box("Int_BulkheadL", (0.95, 0.12, 2.20), (-0.98, 1.62, 1.68), col, mats["hull_interior"], bevel_width=0.02)
    add_beveled_box("Int_BulkheadR", (0.95, 0.12, 2.20), (0.98, 1.62, 1.68), col, mats["hull_interior"], bevel_width=0.02)
    add_beveled_box("Int_BulkheadTop", (1.02, 0.12, 0.62), (0.0, 1.62, 2.48), col, mats["hull_interior"], bevel_width=0.02)
    add_beveled_box("Int_SlidingDoor", (0.92, 0.09, 1.92), (0.0, 1.60, 1.56), col, mats["dark_metal"], bevel_width=0.02)
    add_beveled_box("Int_DoorWindow", (0.46, 0.11, 0.56), (0.0, 1.60, 2.04), col, mats["glass_canopy"], bevel_width=0.01)
    add_beveled_box("Int_CabinTV", (0.58, 0.06, 0.36), (0.0, 1.54, 1.48), col, mats["glow_screen_cyan"], bevel_width=0.015)
    add_beveled_box("Int_ChollimaPlaque", (0.44, 0.06, 0.14), (0.0, 1.54, 2.54), col, mats["trim_gold"], bevel_width=0.015)

    # Warm Ceiling Cove Lighting & Central Dome Light
    for cx in (-1.05, 1.05):
        add_beveled_box(f"Int_CoveLight_{cx:.2f}", (0.08, 4.60, 0.06), (cx, -0.80, 2.66), col, mats["glow_cabin_warm"], bevel_width=0.01)
    add_cylinder("Int_CeilingDome", 0.28, 0.06, (0.0, -0.70, 2.86), col, mats["glow_cabin_warm"], segs=20)

    # Left Cozy Sofa/Bunk + Pillows + Overhead Luggage Shelf + Retro Suitcases + Reading Lamp
    add_beveled_box("Int_SofaBaseL", (0.86, 3.60, 0.34), (-1.12, -0.75, 0.78), col, mats["fabric_warm"], bevel_width=0.04)
    add_beveled_box("Int_SofaBackL", (0.16, 3.60, 0.52), (-1.48, -0.75, 1.15), col, mats["fabric_warm"], bevel_width=0.04)
    for py in (-1.85, 0.25):
        add_beveled_box(f"Int_PillowL_{py:.2f}", (0.34, 0.52, 0.16), (-1.24, py, 1.04), col, mats["trim_red"], bevel_width=0.04, rot=(0, math.radians(15), 0))
    add_beveled_box("Int_LuggageShelf", (0.58, 3.20, 0.06), (-1.18, -0.75, 2.18), col, mats["wood_warm"], bevel_width=0.015)
    for sy, sc in ((-1.95, "trim_red"), (-1.15, "dark_metal"), (-0.35, "steel_bright"), (0.40, "trim_gold")):
        add_beveled_box(f"Int_Suitcase_{sy:.2f}", (0.38, 0.58, 0.34), (-1.18, sy, 2.38), col, mats[sc], bevel_width=0.03)
    add_beveled_box("Int_WallLampArm", (0.20, 0.04, 0.04), (-1.48, 0.35, 1.68), col, mats["trim_gold"], bevel_width=0.01)
    add_cylinder("Int_WallLamp", 0.09, 0.14, (-1.40, 0.35, 1.62), col, mats["glow_cabin_warm"], segs=12, rot=(0, math.radians(35), 0))

    # Center Warm Wooden Coffee Table + Green Soju/Tea Bottle & Cup
    add_beveled_box("Int_TableTop", (0.88, 1.52, 0.07), (0.0, -0.75, 1.02), col, mats["wood_warm"], bevel_width=0.02)
    add_beveled_box("Int_TableLegF", (0.68, 0.10, 0.42), (0.0, -0.15, 0.78), col, mats["wood_warm"], bevel_width=0.015)
    add_beveled_box("Int_TableLegR", (0.68, 0.10, 0.42), (0.0, -1.35, 0.78), col, mats["wood_warm"], bevel_width=0.015)
    add_cylinder("Int_TableBottle", 0.045, 0.24, (0.12, -0.55, 1.18), col, mats["seat_olive"], segs=12)
    add_cylinder("Int_TableCup", 0.032, 0.08, (0.24, -0.68, 1.10), col, mats["steel_bright"], segs=12)

    # Right Bunk under Panoramic Window + Rear Supply Crates
    add_beveled_box("Int_BunkBaseR", (0.82, 3.20, 0.34), (1.14, -0.85, 0.78), col, mats["fabric_warm"], bevel_width=0.04)
    add_beveled_box("Int_PillowR", (0.34, 0.52, 0.16), (1.26, -1.75, 1.04), col, mats["fabric_warm"], bevel_width=0.04)
    for cx in (-0.65, 0.65):
        add_beveled_box(f"Int_SupplyCrate_{cx:.2f}", (0.72, 0.68, 0.38), (cx, -2.75, 0.80), col, mats["wood_warm"], bevel_width=0.02)

    return col


def build_cruiser(mats):
    col = bpy.data.collections.new("WF_SandAirship_Cruiser")
    bpy.context.scene.collection.children.link(col)

    def cruiser_sec(hw, z_bot, z_mid, z_top, top_ratio=0.72):
        tw = hw * top_ratio
        return [
            (-hw * 0.45, z_bot),
            (hw * 0.45, z_bot),
            (hw * 0.92, z_bot + (z_mid - z_bot) * 0.55),
            (hw, z_mid),
            (tw, z_top - 0.65),
            (tw * 0.45, z_top),
            (-tw * 0.45, z_top),
            (-tw, z_top - 0.65),
            (-hw, z_mid),
            (-hw * 0.92, z_bot + (z_mid - z_bot) * 0.55),
        ]

    stations = [
        (-19.5, cruiser_sec(2.4, -1.2, 0.4, 2.2, 0.62)),
        (-14.5, cruiser_sec(5.6, -2.6, 0.2, 3.6, 0.68)),
        (-6.0,  cruiser_sec(7.5, -3.2, 0.0, 4.2, 0.72)),
        (5.0,   cruiser_sec(7.4, -3.1, 0.0, 4.1, 0.72)),
        (13.5,  cruiser_sec(5.2, -2.4, 0.2, 3.3, 0.66)),
        (18.8,  cruiser_sec(2.0, -0.9, 0.4, 1.8, 0.58)),
    ]
    add_lofted_mesh("Cruiser_MainHull", stations, col, mats["hull_cruiser"], smooth=False)

    # Contoured hull armor ribs (exact profile, zero clipping)
    for ry, hw, zb, zm, zt, tr in [
        (-11.0, 6.25, -2.75, 0.15, 3.75, 0.69),
        (-5.5,  7.52, -3.20, 0.00, 4.20, 0.72),
        (0.0,   7.46, -3.15, 0.00, 4.15, 0.72),
        (5.5,   7.32, -3.05, 0.02, 4.05, 0.72),
        (11.0,  5.85, -2.55, 0.15, 3.50, 0.68),
    ]:
        c_rib = cruiser_sec(hw * 1.02, zb - 0.05, zm, zt + 0.05, tr)
        add_lofted_mesh(f"Cruiser_HullRib_{ry:.0f}", [(ry - 0.20, c_rib), (ry + 0.20, c_rib)], col, mats["dark_metal"], smooth=False)

    add_beveled_box("Cruiser_DorsalDeck", (7.8, 22.0, 1.4), (0.0, -0.5, 4.35), col, mats["dark_metal"], bevel_width=0.22)
    add_beveled_box("Cruiser_VentralKeel", (5.4, 20.0, 1.6), (0.0, -1.0, -3.25), col, mats["dark_metal"], bevel_width=0.20)

    belt_stations = [(-12.5, 5.95), (-6.0, 7.52), (5.0, 7.42), (11.5, 5.75)]
    belt_rings = [(by, [(-bhw, -0.02), (bhw, -0.02), (bhw, 0.22), (-bhw, 0.22)]) for by, bhw in belt_stations]
    add_lofted_mesh("Cruiser_GoldBelt", belt_rings, col, mats["trim_gold"], smooth=False)

    for sx in (-1.2, 1.2):
        add_cylinder(f"Cruiser_BowLight_{sx:.1f}", 0.44, 0.55, (sx, 18.6, 0.45), col, mats["glow_headlight"], segs=16, rot=(math.radians(90), 0, 0))

    add_beveled_box("Cruiser_BridgeLower", (5.8, 8.4, 1.8), (0.0, 3.2, 5.55), col, mats["hull_cruiser"], bevel_width=0.16)
    add_beveled_box("Cruiser_BridgeUpper", (4.3, 5.6, 1.3), (0.0, 3.6, 6.85), col, mats["dark_metal"], bevel_width=0.12)
    add_beveled_box("Cruiser_BridgeGlass", (4.42, 4.2, 0.58), (0.0, 4.1, 6.85), col, mats["glass_canopy"], bevel_width=0.04)
    add_cylinder("Cruiser_RadarPedestal", 0.52, 0.72, (0.0, 2.0, 7.75), col, mats["dark_metal"], segs=16)
    add_beveled_box("Cruiser_RadarBar", (2.8, 0.26, 0.40), (0.0, 2.0, 8.28), col, mats["steel_bright"], bevel_width=0.04)
    for sx in (-1.4, 1.4):
        add_cylinder(f"Cruiser_Mast_{sx:.1f}", 0.13, 3.5, (sx, 2.2, 8.8), col, mats["dark_metal"], segs=12)
        add_sphere(f"Cruiser_MastTip_{sx:.1f}", 0.22, (sx, 2.2, 10.6), col, mats["glow_nav_red"], segs=12)

    for sx in (-1.0, 1.0):
        add_beveled_box(f"Cruiser_LiftWing_{sx:.0f}", (6.8, 10.4, 0.68), (sx * 9.8, -2.5, 0.45),
                        col, mats["hull_cruiser"], bevel_width=0.12, rot=(0.0, math.radians(-sx * 4.0), 0.0))
        add_beveled_box(f"Cruiser_WingRib_{sx:.0f}", (6.4, 1.0, 0.86), (sx * 9.6, -2.5, 0.45), col, mats["dark_metal"], bevel_width=0.08)
        add_beveled_box(f"Cruiser_WingPod_{sx:.0f}", (1.30, 4.4, 1.12), (sx * 13.0, -2.6, 0.35), col, mats["dark_metal"], bevel_width=0.14)
        add_cylinder(f"Cruiser_WingPodGlow_{sx:.0f}", 0.46, 0.22, (sx * 13.0, -4.85, 0.35), col, mats["glow_thruster"], segs=16, rot=(math.radians(90), 0, 0))
        nav_mat = mats["glow_nav_red"] if sx < 0 else mats["glow_nav_green"]
        add_sphere(f"Cruiser_NavLight_{sx:.0f}", 0.34, (sx * 13.6, -0.55, 0.35), col, nav_mat, segs=12)

        for py in (-7.5, -3.5, 0.5, 4.5, 8.5):
            add_beveled_box(f"Cruiser_PortholeFrame_{sx:.0f}_{py:.0f}", (0.28, 2.00, 0.54), (sx * 7.22, py, 1.35), col, mats["dark_metal"], bevel_width=0.03)
            add_beveled_box(f"Cruiser_Porthole_{sx:.0f}_{py:.0f}", (0.32, 1.80, 0.38), (sx * 7.24, py, 1.35), col, mats["glow_headlight"], bevel_width=0.02)

    for sx in (-1.8, 1.8):
        for sy in (-7.0, -1.0, 5.0):
            add_cylinder(f"Cruiser_AgRing_{sx:.1f}_{sy:.0f}", 1.12, 0.22, (sx, sy, -4.08), col, mats["dark_metal"], segs=20)
            add_cylinder(f"Cruiser_AgGlow_{sx:.1f}_{sy:.0f}", 0.84, 0.14, (sx, sy, -4.16), col, mats["glow_thruster"], segs=20)

    for idx, (sx, sz, rad) in enumerate([(-4.6, 0.25, 1.22), (-2.3, 0.45, 1.32), (0.0, 0.65, 1.50), (2.3, 0.45, 1.32), (4.6, 0.25, 1.22)]):
        add_cylinder(f"Cruiser_Nozzle_{idx}", rad, 2.4, (sx, -19.2, sz), col, mats["dark_metal"], segs=20, rot=(math.radians(90), 0, 0))
        add_cylinder(f"Cruiser_NozzleGlow_{idx}", rad * 0.76, 0.32, (sx, -20.45, sz), col, mats["glow_thruster"], segs=20, rot=(math.radians(90), 0, 0))

    return col


def export_collection_fbx(col, filepath):
    bpy.ops.object.select_all(action='DESELECT')
    for obj in col.objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = col.objects[0]
    bpy.ops.export_scene.fbx(
        filepath=filepath,
        use_selection=True,
        apply_scale_options='FBX_SCALE_UNITS',
        axis_forward='-Z',
        axis_up='Y',
        use_mesh_modifiers=True,
        bake_space_transform=True,
    )
    print(f"EXPORTED_FBX: {filepath} (objs={len(col.objects)})")


def setup_shinkai_studio_render():
    scene = bpy.context.scene
    for eng in ("BLENDER_EEVEE_NEXT", "BLENDER_EEVEE", "CYCLES"):
        try:
            scene.render.engine = eng
            break
        except Exception:
            continue
    scene.render.resolution_x = 1280
    scene.render.resolution_y = 720
    scene.render.image_settings.file_format = 'PNG'

    world = bpy.data.worlds.new("ShinkaiSky")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs["Color"].default_value = (0.42, 0.66, 0.94, 1.0)
        bg.inputs["Strength"].default_value = 1.15

    sun_data = bpy.data.lights.new("ShinkaiSun", type='SUN')
    sun_data.energy = 3.8
    sun_data.color = (1.0, 0.90, 0.74)
    sun_obj = bpy.data.objects.new("ShinkaiSun", sun_data)
    scene.collection.objects.link(sun_obj)
    sun_obj.rotation_euler = (math.radians(44), math.radians(18), math.radians(-38))

    fill_data = bpy.data.lights.new("SkyFill", type='AREA')
    fill_data.energy = 1400.0
    fill_data.color = (0.62, 0.80, 1.0)
    fill_data.size = 20.0
    fill_obj = bpy.data.objects.new("SkyFill", fill_data)
    scene.collection.objects.link(fill_obj)
    fill_obj.location = (-14.0, -10.0, -5.0)
    fill_obj.rotation_euler = (Vector((0, 0, 1.5)) - fill_obj.location).to_track_quat('-Z', 'Y').to_euler()

    # Warm interior fill lights for 0721 cockpit & cabin inspection renders
    for lpos, energy in [((0.0, 2.7, 2.3), 120.0), ((0.0, -0.7, 2.5), 180.0)]:
        pt_data = bpy.data.lights.new("CabinWarm", type='POINT')
        pt_data.energy = energy
        pt_data.color = (1.0, 0.82, 0.56)
        pt_obj = bpy.data.objects.new("CabinWarm", pt_data)
        scene.collection.objects.link(pt_obj)
        pt_obj.location = lpos

    cam_data = bpy.data.cameras.new("PreviewCam")
    cam_data.lens = 36
    cam_obj = bpy.data.objects.new("PreviewCam", cam_data)
    scene.collection.objects.link(cam_obj)
    scene.camera = cam_obj
    return scene, cam_obj


def render_view(scene, cam_obj, loc, target, out_name, lens=36):
    cam_obj.data.lens = lens
    cam_obj.location = Vector(loc)
    cam_obj.rotation_euler = (Vector(target) - cam_obj.location).to_track_quat('-Z', 'Y').to_euler()
    scene.render.filepath = os.path.join(PREVIEW_DIR, out_name)
    bpy.ops.render.render(write_still=True)


def set_collection_visible(col, visible, offset=(0.0, 0.0, 0.0)):
    for obj in col.objects:
        obj.hide_render = not visible
        obj.hide_viewport = not visible
        if visible and offset != (0.0, 0.0, 0.0):
            obj.location += Vector(offset)


def main():
    clear_scene()
    mats = create_materials()
    chollima = build_chollima(mats)
    cruiser = build_cruiser(mats)

    export_collection_fbx(chollima, os.path.join(OUT_DIR, "WF_SandCraft_Chollima.fbx"))
    export_collection_fbx(cruiser, os.path.join(OUT_DIR, "WF_SandAirship_Cruiser.fbx"))

    scene, cam = setup_shinkai_studio_render()

    set_collection_visible(cruiser, False)
    set_collection_visible(chollima, True)
    render_view(scene, cam, (9.4, 8.2, 3.3), (0.0, 0.2, 1.5), "01_chollima_front34.png", lens=40)
    render_view(scene, cam, (-9.2, -8.6, 3.6), (0.0, -0.4, 1.5), "02_chollima_rear34.png", lens=40)
    render_view(scene, cam, (0.0, 1.98, 1.72), (0.0, 3.45, 1.46), "03_0721_cockpit_interior.png", lens=22)
    render_view(scene, cam, (0.15, -2.55, 1.62), (-0.05, 0.40, 1.38), "04_0721_cabin_interior.png", lens=22)

    set_collection_visible(chollima, False)
    set_collection_visible(cruiser, True)
    render_view(scene, cam, (30.0, 26.0, 12.0), (0.0, 0.0, 1.5), "05_cruiser_front34.png", lens=40)

    set_collection_visible(chollima, True, offset=(18.5, 4.0, -1.5))
    render_view(scene, cam, (32.0, 28.0, 11.5), (6.0, 1.0, 1.2), "06_fleet_comparison.png", lens=40)
    print("SAND_CRAFT_BUILD_OK")


if __name__ == "__main__":
    main()
