"""
Part 9 Eagle Heavy Gunboat — Hardcore 3D Interior Generator
Exports clean FBX: Assets/Resources/Models/World/WF_SandGunship_Eagle_Interior.fbx
Coordinate frame matches WF_SandGunship_Eagle.fbx (+Y Forward, +Z Up, +X Right).
Run:
  blender --background --python part9_eagle_interior.py
"""
import math
import os
import bpy
import bmesh
from mathutils import Vector

PROJECT_ROOT = r"D:\Unity Project\RailwayRenaissance"
FBX_OUT = os.path.join(PROJECT_ROOT, "Assets", "Resources", "Models", "World", "WF_SandGunship_Eagle_Interior.fbx")
QA_DIR = r"C:\Users\Oe_Lee\.gemini\antigravity\brain\7ceaf691-8463-46c6-9bc6-6809dfe206be\sand_eagle_interior"

ROOF_OBJS = []


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    return bpy.context.scene


def make_mat(name, base_col, metallic=0.15, roughness=0.60, specular=0.35,
             emission=None, emission_strength=0.0, alpha=1.0, bump_str=0.12):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Base Color"].default_value = (*base_col, 1.0)
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness
    if "Specular IOR Level" in bsdf.inputs:
        bsdf.inputs["Specular IOR Level"].default_value = specular
    if alpha < 1.0:
        bsdf.inputs["Alpha"].default_value = alpha
    if emission is not None and emission_strength > 0.0:
        bsdf.inputs["Emission Color"].default_value = (*emission, 1.0)
        bsdf.inputs["Emission Strength"].default_value = emission_strength
    elif bump_str > 0.0:
        tc = nt.nodes.new("ShaderNodeTexCoord")
        noise = nt.nodes.new("ShaderNodeTexNoise")
        noise.inputs["Scale"].default_value = 38.0
        noise.inputs["Detail"].default_value = 6.0
        noise.inputs["Roughness"].default_value = 0.65
        bump = nt.nodes.new("ShaderNodeBump")
        bump.inputs["Strength"].default_value = bump_str
        bump.inputs["Distance"].default_value = 0.008
        nt.links.new(tc.outputs["Object"], noise.inputs["Vector"])
        nt.links.new(noise.outputs["Fac"], bump.inputs["Height"])
        nt.links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat


def make_mfd_screen_mat(name, primary_col, accent_col, strength=4.5):
    """Procedural tactical MFD screen with horizon/grid/radar scanlines."""
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Base Color"].default_value = (0.01, 0.03, 0.04, 1.0)
    bsdf.inputs["Roughness"].default_value = 0.14

    tc = nt.nodes.new("ShaderNodeTexCoord")
    wave_h = nt.nodes.new("ShaderNodeTexWave")
    wave_h.wave_type = 'BANDS'
    wave_h.bands_direction = 'Z'
    wave_h.inputs["Scale"].default_value = 18.0
    nt.links.new(tc.outputs["Generated"], wave_h.inputs["Vector"])

    vor = nt.nodes.new("ShaderNodeTexVoronoi")
    vor.feature = 'DISTANCE_TO_EDGE'
    vor.inputs["Scale"].default_value = 12.0
    nt.links.new(tc.outputs["Generated"], vor.inputs["Vector"])

    mix = nt.nodes.new("ShaderNodeMix")
    mix.data_type = 'RGBA'
    mix.inputs[0].default_value = 0.35
    mix.inputs[6].default_value = (*primary_col, 1.0)
    mix.inputs[7].default_value = (*accent_col, 1.0)
    nt.links.new(wave_h.outputs["Fac"], mix.inputs[0])

    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position = 0.04
    ramp.color_ramp.elements[0].color = (1.0, 1.0, 1.0, 1.0)
    ramp.color_ramp.elements[1].position = 0.32
    ramp.color_ramp.elements[1].color = (0.18, 0.18, 0.18, 1.0)
    nt.links.new(vor.outputs["Distance"], ramp.inputs["Fac"])

    mul_str = nt.nodes.new("ShaderNodeMath")
    mul_str.operation = 'MULTIPLY'
    mul_str.inputs[1].default_value = strength
    nt.links.new(ramp.outputs["Color"], mul_str.inputs[0])

    nt.links.new(mix.outputs[2], bsdf.inputs["Emission Color"])
    nt.links.new(mul_str.outputs["Value"], bsdf.inputs["Emission Strength"])
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat


def build_interior_materials():
    return {
        "gunmetal": make_mat("int_gunmetal", (0.14, 0.16, 0.17), metallic=0.22, roughness=0.58, bump_str=0.14),
        "wall_pad": make_mat("int_olive_spall_liner", (0.16, 0.19, 0.16), metallic=0.04, roughness=0.80, specular=0.22, bump_str=0.22),
        "floor": make_mat("int_treadplate_deck", (0.11, 0.12, 0.13), metallic=0.36, roughness=0.52, bump_str=0.20),
        "seat_cloth": make_mat("int_seat_canvas", (0.13, 0.15, 0.12), metallic=0.0, roughness=0.84, specular=0.18, bump_str=0.18),
        "harness_red": make_mat("int_harness_crimson", (0.42, 0.06, 0.05), metallic=0.0, roughness=0.72, specular=0.25, bump_str=0.10),
        "steel": make_mat("int_brushed_steel", (0.48, 0.52, 0.56), metallic=0.88, roughness=0.28, bump_str=0.06),
        "copper": make_mat("int_copper_pipe", (0.64, 0.34, 0.16), metallic=0.86, roughness=0.32, bump_str=0.06),
        "hazard_yel": make_mat("int_hazard_yellow", (0.76, 0.56, 0.10), metallic=0.08, roughness=0.54, bump_str=0.08),
        "med_white": make_mat("int_medkit_white", (0.72, 0.74, 0.72), metallic=0.05, roughness=0.45, bump_str=0.06),
        "ext_red": make_mat("int_extinguisher_red", (0.58, 0.08, 0.06), metallic=0.20, roughness=0.38, bump_str=0.05),
        "glass": make_mat("int_ballistic_glass", (0.06, 0.12, 0.14), metallic=0.10, roughness=0.06, alpha=0.36, bump_str=0.0),
        "hud_glass": make_mat("int_hud_combiner", (0.12, 0.78, 0.92), metallic=0.0, roughness=0.08,
                              emission=(0.14, 0.85, 1.0), emission_strength=2.2, alpha=0.34, bump_str=0.0),
        "warm_lamp": make_mat("int_warm_tungsten", (1.0, 0.84, 0.58), metallic=0.0, roughness=0.2,
                              emission=(1.0, 0.80, 0.52), emission_strength=14.0, bump_str=0.0),
        "amber_glow": make_mat("int_silica_amber", (1.0, 0.58, 0.12), metallic=0.0, roughness=0.2,
                               emission=(1.0, 0.50, 0.08), emission_strength=11.0, bump_str=0.0),
        "mfd_cyan": make_mfd_screen_mat("int_mfd_cyan", (0.12, 0.82, 1.0), (0.85, 0.98, 1.0), strength=4.2),
        "mfd_amber": make_mfd_screen_mat("int_mfd_amber", (1.0, 0.56, 0.10), (1.0, 0.90, 0.55), strength=4.0),
        "led_green": make_mat("int_led_green", (0.14, 0.95, 0.36), metallic=0.0, roughness=0.2,
                              emission=(0.12, 0.95, 0.34), emission_strength=6.0, bump_str=0.0),
        "led_red": make_mat("int_led_red", (1.0, 0.16, 0.10), metallic=0.0, roughness=0.2,
                            emission=(1.0, 0.14, 0.08), emission_strength=6.5, bump_str=0.0),
    }


def link_obj(name, mesh, mat, loc=(0, 0, 0), rot=(0, 0, 0), is_roof=False):
    obj = bpy.data.objects.new(name, mesh)
    obj.location = loc
    obj.rotation_euler = rot
    if mat is not None:
        obj.data.materials.append(mat)
    bpy.context.collection.objects.link(obj)
    if is_roof:
        ROOF_OBJS.append(obj)
    return obj


def add_box(name, size, loc, mat, bevel=0.0, seg=1, rot=(0, 0, 0), is_roof=False):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=size, verts=bm.verts)
    if bevel > 0.0:
        bmesh.ops.bevel(bm, geom=bm.edges[:], offset=bevel, segments=seg, affect='EDGES', clamp_overlap=True)
    for f in bm.faces:
        f.smooth = False
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    return link_obj(name, mesh, mat, loc, rot, is_roof=is_roof)


def add_cyl(name, r1, r2, depth, seg, loc, mat, rot=(0, 0, 0), smooth=True, is_roof=False):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=seg, radius1=r1, radius2=r2, depth=depth)
    for f in bm.faces:
        f.smooth = smooth
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    return link_obj(name, mesh, mat, loc, rot, is_roof=is_roof)


def add_pipe(name, points, radius, segs, mat, is_roof=False):
    bm = bmesh.new()
    pts = [Vector(p) for p in points]
    rings = []
    for i, p in enumerate(pts):
        if i == 0:
            t = (pts[1] - pts[0]).normalized()
        elif i == len(pts) - 1:
            t = (pts[-1] - pts[-2]).normalized()
        else:
            t = (pts[i + 1] - pts[i - 1]).normalized()
        up = Vector((0, 0, 1)) if abs(t.z) < 0.9 else Vector((1, 0, 0))
        bn = t.cross(up).normalized()
        nm = bn.cross(t).normalized()
        rings.append([bm.verts.new(p + (bn * math.cos(2 * math.pi * s / segs) + nm * math.sin(2 * math.pi * s / segs)) * radius) for s in range(segs)])
    for i in range(len(rings) - 1):
        for s in range(segs):
            sn = (s + 1) % segs
            bm.faces.new((rings[i][s], rings[i][sn], rings[i + 1][sn], rings[i + 1][s]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    for f in bm.faces:
        f.smooth = True
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    return link_obj(name, mesh, mat, is_roof=is_roof)


def build_cabin_shell(mats):
    """Assembly 1: Ribbed treadplate deck, sloped spall-liner walls, structural ribs, ceiling & bridge glass."""
    # Treadplate deck floor (z = -0.46)
    add_box("Int_DeckFloor", (2.36, 4.95, 0.08), (0.0, -0.52, -0.50), mats["floor"], bevel=0.01)
    for ri in range(18):
        ry = -2.85 + ri * 0.27
        add_box(f"Int_FloorRib_{ri}", (1.96, 0.04, 0.012), (0.0, ry, -0.455), mats["gunmetal"])
    for side in (-1, 1):
        add_box(f"Int_AisleStrip_{side}", (0.025, 3.80, 0.008), (side * 0.34, -0.40, -0.456), mats["amber_glow"])

    # Sloped padded side walls + 6 heavy curved structural rib frames
    for side in (-1, 1):
        add_box(f"Int_SideWall_{side}", (0.10, 4.95, 1.48), (side * 1.16, -0.52, 0.24),
                mats["wall_pad"], bevel=0.015, rot=(0.0, side * -0.09, 0.0))
        add_box(f"Int_LowerKick_{side}", (0.12, 4.95, 0.24), (side * 1.18, -0.52, -0.34),
                mats["gunmetal"], bevel=0.01)
        for fi, fy in enumerate((-2.80, -1.80, -0.80, 0.15, 0.95, 1.65)):
            add_box(f"Int_WallRib_{side}_{fi}", (0.11, 0.12, 1.44), (side * 1.10, fy, 0.24),
                    mats["gunmetal"], bevel=0.015, rot=(0.0, side * -0.09, 0.0))

    # Armored ceiling (tagged is_roof=True for cutaway render)
    add_box("Int_CeilingAft", (2.14, 3.35, 0.08), (0.0, -1.32, 0.98), mats["gunmetal"], bevel=0.02, is_roof=True)
    add_box("Int_CeilingBridge", (1.68, 1.60, 0.08), (0.0, 1.15, 1.12), mats["gunmetal"], bevel=0.02, rot=(-0.06, 0, 0), is_roof=True)
    for ci, cy in enumerate((-1.20, 0.05, 1.05)):
        cz = 0.93 if cy < 0.5 else 1.07
        add_box(f"Int_LampHousing_{ci}", (0.34, 0.16, 0.05), (0.0, cy, cz), mats["gunmetal"], bevel=0.008, is_roof=True)
        add_box(f"Int_LampLens_{ci}", (0.28, 0.10, 0.025), (0.0, cy, cz - 0.02), mats["warm_lamp"], is_roof=True)
        add_box(f"Int_LampCage_{ci}", (0.30, 0.02, 0.02), (0.0, cy, cz - 0.032), mats["steel"], is_roof=True)
    for side in (-1, 1):
        add_cyl(f"Int_OverheadRail_{side}", 0.016, 0.016, 2.85, 10, (side * 0.42, -0.65, 0.88),
                mats["steel"], rot=(math.pi * 0.5, 0, 0), is_roof=True)

    # Forward armored bridge viewport & mullions (y = +1.88..1.98)
    add_box("Int_BridgeGlareShield", (1.64, 0.42, 0.14), (0.0, 1.72, 0.62), mats["gunmetal"], bevel=0.02)
    add_box("Int_BridgeBrow", (1.58, 0.16, 0.10), (0.0, 1.88, 1.08), mats["gunmetal"], bevel=0.02, is_roof=True)
    add_box("Int_BridgeGlass", (1.44, 0.04, 0.34), (0.0, 1.92, 0.88), mats["glass"], rot=(0.24, 0, 0))
    for mx in (-0.70, -0.36, 0.36, 0.70):
        add_box(f"Int_BridgeMullion_{mx}", (0.06, 0.10, 0.40), (mx, 1.90, 0.88), mats["gunmetal"], bevel=0.01, rot=(0.24, 0, 0))


def build_cockpit(mats):
    """Assembly 2: Dual-crew armored cockpit (Pilot + WSO/Gunner), MFDs, HUD, HOTAS, VTOL pedestal & seats."""
    # Main wrap-around instrument console desk (y = +1.48..1.85)
    add_box("Int_DashBase", (1.76, 0.44, 0.54), (0.0, 1.68, 0.28), mats["gunmetal"], bevel=0.025)
    add_box("Int_DashSlopedTop", (1.72, 0.36, 0.24), (0.0, 1.62, 0.56), mats["gunmetal"], bevel=0.02, rot=(-0.42, 0, 0))

    # Left Pilot MFDs (x = -0.46) + Right WSO/Gunner MFDs (x = +0.46)
    for side in (-1, 1):
        cx = side * 0.46
        for mi, mx_off in enumerate((-0.20, 0.0, 0.20)):
            m_mat = mats["mfd_cyan"] if (side < 0 or mi != 1) else mats["mfd_amber"]
            add_box(f"Int_MFDBezel_{side}_{mi}", (0.17, 0.04, 0.15), (cx + mx_off, 1.50, 0.50),
                    mats["gunmetal"], bevel=0.008, rot=(-0.42, 0, 0))
            add_box(f"Int_MFDScreen_{side}_{mi}", (0.14, 0.02, 0.12), (cx + mx_off, 1.485, 0.50),
                    m_mat, rot=(-0.42, 0, 0))
        # Tactile backlit switches & caution annunciator strip
        for si in range(5):
            add_cyl(f"Int_DashSwitch_{side}_{si}", 0.008, 0.008, 0.025, 8,
                    (cx - 0.16 + si * 0.08, 1.44, 0.38), mats["steel"], rot=(0.6, 0, 0))
        add_box(f"Int_CautionLed_{side}", (0.045, 0.02, 0.018), (cx - 0.18, 1.52, 0.62),
                mats["led_green"] if side < 0 else mats["led_red"], rot=(-0.42, 0, 0))

    # Pilot HUD Combiner Glass on left glare shield
    add_box("Int_HUDFrame", (0.24, 0.08, 0.04), (-0.46, 1.64, 0.70), mats["gunmetal"], bevel=0.008)
    add_box("Int_HUDGlass", (0.20, 0.012, 0.18), (-0.46, 1.62, 0.80), mats["hud_glass"], rot=(-0.55, 0, 0))

    # WSO/Gunner Dual-Grip EO/FLIR Targeting Yoke & 6-cell VLS status matrix
    add_box("Int_WSOYokeBase", (0.18, 0.10, 0.08), (0.46, 1.38, 0.36), mats["gunmetal"], bevel=0.01)
    for gx in (-0.08, 0.08):
        add_cyl(f"Int_WSOGrip_{gx}", 0.016, 0.014, 0.12, 8, (0.46 + gx, 1.35, 0.43), mats["steel"], rot=(0.25, 0, 0))
    for vi in range(6):
        vx = 0.24 + (vi % 3) * 0.045
        vz = 0.61 + (vi // 3) * 0.032
        add_box(f"Int_VLSLed_{vi}", (0.026, 0.016, 0.018), (vx, 1.54, vz),
                mats["led_green"] if vi != 2 else mats["led_red"], rot=(-0.42, 0, 0))

    # Center Pedestal: Dual Throttles + Dedicated VTOL Nacelle Tilt Lever
    add_box("Int_CenterPedestal", (0.28, 0.56, 0.58), (0.0, 1.38, -0.14), mats["gunmetal"], bevel=0.02)
    add_box("Int_PedestalTop", (0.26, 0.48, 0.06), (0.0, 1.38, 0.16), mats["floor"], bevel=0.01)
    for tx in (-0.065, 0.015):
        add_cyl(f"Int_ThrottleStem_{tx}", 0.010, 0.010, 0.14, 8, (tx, 1.44, 0.23), mats["steel"], rot=(-0.25, 0, 0))
        add_box(f"Int_ThrottleGrip_{tx}", (0.045, 0.055, 0.032), (tx, 1.46, 0.29), mats["gunmetal"], bevel=0.008)
    # VTOL Nacelle Tilt Lever (hazard yellow handle)
    add_cyl("Int_VtolLeverStem", 0.010, 0.010, 0.15, 8, (0.085, 1.40, 0.24), mats["steel"], rot=(0.30, 0, 0))
    add_box("Int_VtolLeverHandle", (0.048, 0.048, 0.034), (0.085, 1.37, 0.30), mats["hazard_yel"], bevel=0.008)

    # Pilot HOTAS Stick & Rudder Pedals
    add_box("Int_HotasBoot", (0.12, 0.12, 0.08), (-0.46, 1.24, -0.38), mats["gunmetal"], bevel=0.015)
    add_cyl("Int_HotasShaft", 0.016, 0.014, 0.34, 10, (-0.46, 1.24, -0.18), mats["steel"], rot=(-0.14, 0, 0))
    add_box("Int_HotasGrip", (0.048, 0.062, 0.12), (-0.46, 1.26, 0.01), mats["gunmetal"], bevel=0.012, rot=(-0.18, 0, 0))
    for side in (-1, 1):
        for px_off in (-0.11, 0.11):
            add_box(f"Int_RudderPedal_{side}_{px_off}", (0.08, 0.03, 0.13),
                    (side * 0.46 + px_off, 1.62, -0.34), mats["steel"], bevel=0.005, rot=(-0.38, 0, 0))

    # Overhead Switch Panel
    add_box("Int_OverheadConsole", (0.58, 0.48, 0.07), (0.0, 1.42, 1.03), mats["gunmetal"], bevel=0.015, rot=(-0.22, 0, 0), is_roof=True)
    for oi in range(4):
        add_box(f"Int_OverheadStrip_{oi}", (0.10, 0.06, 0.015), (-0.18 + oi * 0.12, 1.42, 0.99),
                mats["led_green"] if oi < 3 else mats["amber_glow"], rot=(-0.22, 0, 0), is_roof=True)

    # Dual Heavy Armored Crew Seats (x = ±0.46, y = +0.96)
    for side in (-1, 1):
        sx = side * 0.46
        sy = 0.96
        add_cyl(f"Int_SeatPedestal_{side}", 0.11, 0.13, 0.24, 12, (sx, sy, -0.34), mats["gunmetal"], smooth=False)
        add_box(f"Int_SeatPan_{side}", (0.46, 0.46, 0.08), (sx, sy + 0.04, -0.18), mats["gunmetal"], bevel=0.02)
        add_box(f"Int_SeatCushion_{side}", (0.40, 0.42, 0.06), (sx, sy + 0.05, -0.12), mats["seat_cloth"], bevel=0.015)
        add_box(f"Int_SeatBackArmor_{side}", (0.46, 0.09, 0.72), (sx, sy - 0.18, 0.18), mats["gunmetal"], bevel=0.02, rot=(-0.12, 0, 0))
        add_box(f"Int_SeatBackPad_{side}", (0.38, 0.07, 0.62), (sx, sy - 0.13, 0.18), mats["seat_cloth"], bevel=0.015, rot=(-0.12, 0, 0))
        add_box(f"Int_SeatHeadrest_{side}", (0.24, 0.08, 0.18), (sx, sy - 0.20, 0.62), mats["seat_cloth"], bevel=0.02, rot=(-0.08, 0, 0))
        for arm in (-1, 1):
            add_box(f"Int_SeatBolster_{side}_{arm}", (0.06, 0.34, 0.12), (sx + arm * 0.24, sy + 0.02, -0.02), mats["gunmetal"], bevel=0.012)
            # 4-point crimson harness straps
            add_box(f"Int_Harness_{side}_{arm}", (0.045, 0.025, 0.56), (sx + arm * 0.11, sy - 0.08, 0.18),
                    mats["harness_red"], rot=(-0.14, 0, 0))


def build_mid_bay(mats):
    """Assembly 3: Turret barbette ring, boarding airlock wheel doors, 4 troop jump seats & gear/medkit."""
    # Overhead Turret Barbette Ring (y = -0.55)
    add_cyl("Int_TurretRing", 0.92, 0.92, 0.12, 24, (0.0, -0.55, 0.90), mats["gunmetal"], smooth=False, is_roof=True)
    add_cyl("Int_TurretGear", 0.84, 0.84, 0.08, 24, (0.0, -0.55, 0.82), mats["steel"], smooth=False, is_roof=True)
    for gi in range(4):
        ang = gi * math.pi * 0.5 + math.pi * 0.25
        add_box(f"Int_TurretGusset_{gi}", (0.28, 0.08, 0.16),
                (math.cos(ang) * 0.82, -0.55 + math.sin(ang) * 0.82, 0.86),
                mats["gunmetal"], bevel=0.01, rot=(0, 0, ang), is_roof=True)
    for side in (-1, 1):
        add_pipe(f"Int_TurretBusbar_{side}",
                 [(side * 0.32, -0.55, 0.88), (side * 0.88, -0.75, 0.82), (side * 0.96, -1.65, 0.55)],
                 0.024, 8, mats["copper"])

    # Port & Starboard Boarding Airlock Doors (y = +0.48)
    for side in (-1, 1):
        dx = side * 1.12
        add_box(f"Int_AirlockFrame_{side}", (0.06, 0.58, 1.02), (dx, 0.48, 0.08), mats["gunmetal"], bevel=0.015, rot=(0, side * -0.09, 0))
        add_box(f"Int_AirlockDoor_{side}", (0.04, 0.46, 0.90), (dx - side * 0.015, 0.48, 0.08), mats["floor"], bevel=0.01, rot=(0, side * -0.09, 0))
        add_box(f"Int_AirlockSill_{side}", (0.14, 0.56, 0.025), (side * 1.08, 0.48, -0.445), mats["hazard_yel"])
        # Central locking handwheel
        add_cyl(f"Int_AirlockWheel_{side}", 0.11, 0.11, 0.025, 14, (dx - side * 0.06, 0.48, 0.08),
                mats["steel"], rot=(0, math.pi * 0.5, 0))

    # 4 Folding Trooper Jump Seats (y = -1.25 and -0.50)
    for side in (-1, 1):
        for jy in (-1.22, -0.52):
            jx = side * 0.94
            add_box(f"Int_JumpSeatPan_{side}_{jy}", (0.34, 0.44, 0.06), (jx, jy, -0.14), mats["seat_cloth"], bevel=0.015)
            add_box(f"Int_JumpSeatBack_{side}_{jy}", (0.06, 0.42, 0.46), (side * 1.09, jy, 0.12), mats["seat_cloth"], bevel=0.015)
            add_cyl(f"Int_JumpSeatLeg_{side}_{jy}", 0.016, 0.016, 0.30, 8, (jx - side * 0.12, jy, -0.30), mats["steel"])

    # Port Gear & Emergency Station (y = -0.05) + Starboard Ammo Crate
    add_box("Int_RifleRack", (0.10, 0.48, 0.72), (-1.06, -0.05, 0.12), mats["gunmetal"], bevel=0.012)
    for ri in (-0.12, 0.12):
        add_box(f"Int_Carbine_{ri}", (0.04, 0.08, 0.62), (-1.00, -0.05 + ri, 0.14), mats["floor"], bevel=0.008)
    add_box("Int_Medkit", (0.10, 0.28, 0.22), (-1.04, -1.62, 0.26), mats["med_white"], bevel=0.012)
    add_box("Int_MedkitCrossH", (0.02, 0.10, 0.03), (-0.985, -1.62, 0.26), mats["ext_red"])
    add_box("Int_MedkitCrossV", (0.02, 0.03, 0.10), (-0.985, -1.62, 0.26), mats["ext_red"])
    add_cyl("Int_Extinguisher", 0.058, 0.058, 0.36, 12, (-1.00, -1.58, -0.18), mats["ext_red"])
    add_cyl("Int_ExtNozzle", 0.018, 0.028, 0.08, 8, (-1.00, -1.58, 0.03), mats["copper"])
    add_box("Int_AmmoCrate", (0.36, 0.62, 0.26), (0.88, -0.88, -0.32), mats["wall_pad"], bevel=0.015)


def build_aft_reactor(mats):
    """Assembly 4: Aft fluidized silica-sand reactor blast bulkhead, glowing sight port & copper manifolds."""
    by = -1.78
    add_box("Int_AftBulkhead", (2.28, 0.16, 1.48), (0.0, by, 0.24), mats["gunmetal"], bevel=0.02)
    for rx in (-0.68, 0.68):
        add_box(f"Int_BulkheadRib_{rx}", (0.10, 0.10, 1.42), (rx, by + 0.09, 0.24), mats["gunmetal"], bevel=0.012)

    # Central glowing fluidized silica-sand observation port (r = 0.28m)
    add_cyl("Int_ReactorBezel", 0.34, 0.36, 0.10, 24, (0.0, by + 0.10, 0.22), mats["gunmetal"], rot=(math.pi * 0.5, 0, 0), smooth=False)
    add_cyl("Int_ReactorCoreGlow", 0.26, 0.26, 0.04, 24, (0.0, by + 0.13, 0.22), mats["amber_glow"], rot=(math.pi * 0.5, 0, 0))
    for gi in range(3):
        add_box(f"Int_ReactorGrille_{gi}", (0.52, 0.025, 0.025), (0.0, by + 0.16, 0.10 + gi * 0.12), mats["steel"])

    # Twin flanged copper silica-feed manifolds + handwheel valves + pressure gauges
    for side in (-1, 1):
        px = side * 0.50
        add_pipe(f"Int_SilicaFeedPipe_{side}",
                 [(px, by + 0.14, 0.88), (px, by + 0.14, 0.35), (px * 0.72, by + 0.14, 0.22)],
                 0.045, 12, mats["copper"])
        add_cyl(f"Int_ValveWheel_{side}", 0.09, 0.09, 0.02, 12, (px, by + 0.22, 0.52),
                mats["ext_red"], rot=(math.pi * 0.5, 0, 0))
        add_cyl(f"Int_PressureGauge_{side}", 0.055, 0.055, 0.04, 14, (side * 0.46, by + 0.10, 0.68),
                mats["steel"], rot=(math.pi * 0.5, 0, 0))

    # Starboard Border-Guard Diagnostic Terminal + Scram Button
    add_box("Int_DiagBox", (0.36, 0.08, 0.42), (0.86, by + 0.10, 0.26), mats["gunmetal"], bevel=0.012)
    add_box("Int_DiagScreen", (0.28, 0.02, 0.24), (0.86, by + 0.14, 0.30), mats["mfd_cyan"])
    add_cyl("Int_ScramBtn", 0.028, 0.028, 0.03, 12, (0.86, by + 0.14, 0.12), mats["led_red"], rot=(math.pi * 0.5, 0, 0))


def export_fbx():
    os.makedirs(os.path.dirname(FBX_OUT), exist_ok=True)
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.export_scene.fbx(
        filepath=FBX_OUT,
        use_selection=False,
        axis_forward='Y',
        axis_up='Z',
        global_scale=1.0,
        apply_scale_options='FBX_SCALE_UNITS',
        bake_space_transform=False,
        mesh_smooth_type='FACE',
        add_leaf_bones=False,
    )
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    tris = sum(sum(max(1, len(p.vertices) - 2) for p in o.data.polygons) for o in meshes)
    print(f"EAGLE_INTERIOR_FBX_EXPORT_OK meshes={len(meshes)} tris={tris} path={FBX_OUT}", flush=True)


def render_interior_qa(scene):
    os.makedirs(QA_DIR, exist_ok=True)
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    scene.cycles.samples = 48
    scene.cycles.use_denoising = True
    scene.cycles.max_bounces = 4
    try:
        scene.view_settings.view_transform = 'AgX'
        scene.view_settings.look = 'AgX - Medium High Contrast'
    except Exception:
        scene.view_settings.view_transform = 'Filmic'
    scene.render.resolution_x = 1280
    scene.render.resolution_y = 720
    scene.render.image_settings.file_format = 'PNG'

    world = bpy.data.worlds.new("IntWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    bg.inputs["Color"].default_value = (0.14, 0.18, 0.24, 1.0)
    bg.inputs["Strength"].default_value = 0.35

    # Warm realistic industrial interior lights + reactor amber glow + MFD cyan bounce
    light_specs = [
        ("IntL_Cockpit", (0.0, 1.05, 0.86), (1.0, 0.82, 0.56), 42.0),
        ("IntL_MidBay", (0.0, -0.05, 0.78), (1.0, 0.80, 0.54), 38.0),
        ("IntL_AftBay", (0.0, -1.15, 0.76), (1.0, 0.78, 0.50), 34.0),
        ("IntL_ReactorAmber", (0.0, -1.45, 0.24), (1.0, 0.52, 0.10), 65.0),
        ("IntL_DashCyanL", (-0.46, 1.38, 0.52), (0.20, 0.85, 1.0), 10.0),
        ("IntL_DashCyanR", (0.46, 1.38, 0.52), (0.20, 0.85, 1.0), 10.0),
    ]
    for (lname, lloc, lcol, lenergy) in light_specs:
        ld = bpy.data.lights.new(lname, type='POINT')
        ld.color = lcol
        ld.energy = lenergy
        ld.shadow_soft_size = 0.22
        lo = bpy.data.objects.new(lname, ld)
        lo.location = lloc
        bpy.context.collection.objects.link(lo)

    cam_data = bpy.data.cameras.new("IntCam")
    cam_data.lens = 24.0
    cam = bpy.data.objects.new("IntCam", cam_data)
    bpy.context.collection.objects.link(cam)
    scene.camera = cam

    def look_at(pos, target, lens=24.0):
        cam_data.lens = lens
        cam.location = Vector(pos)
        cam.rotation_euler = (Vector(target) - cam.location).to_track_quat('-Z', 'Y').to_euler()

    shots = [
        ("i01_cockpit_pilot_pov.png", (-0.46, 0.92, 0.54), (-0.34, 1.95, 0.50), 22.0, False),
        ("i02_cockpit_wide.png", (0.0, -0.55, 0.42), (0.0, 1.60, 0.36), 21.0, False),
        ("i03_cabin_aft_reactor.png", (0.0, 0.75, 0.38), (0.0, -1.78, 0.18), 21.0, False),
        ("i04_cutaway_isometric.png", (3.65, 2.35, 2.95), (0.0, -0.15, 0.10), 34.0, True),
    ]
    for (fname, pos, tgt, lens, hide_roof) in shots:
        for ro in ROOF_OBJS:
            ro.hide_render = hide_roof
        look_at(pos, tgt, lens)
        scene.render.filepath = os.path.join(QA_DIR, fname)
        bpy.ops.render.render(write_still=True)


def main():
    scene = reset_scene()
    mats = build_interior_materials()
    build_cabin_shell(mats)
    build_cockpit(mats)
    build_mid_bay(mats)
    build_aft_reactor(mats)
    export_fbx()
    render_interior_qa(scene)


if __name__ == "__main__":
    main()
