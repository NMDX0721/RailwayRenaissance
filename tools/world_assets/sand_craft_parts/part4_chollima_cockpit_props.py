import math
import os
import sys
import bpy
import bmesh
from mathutils import Vector

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

from part1_chollima_hull import (
    clear_scene,
    create_materials,
    make_mat,
    build_part1_hull,
    apply_clean_normals,
    add_beveled_box,
    add_cylinder,
    add_pipe,
    setup_render,
)
from part2_chollima_propulsion_roof import build_part2_propulsion_roof, add_uv_sphere, add_torus_ring
from part3_chollima_cockpit_dash import build_part3_cockpit_dash

PREVIEW_DIR = r"C:\Users\Oe_Lee\.gemini\antigravity\brain\7ceaf691-8463-46c6-9bc6-6809dfe206be\sand_craft_part4"
os.makedirs(PREVIEW_DIR, exist_ok=True)


def add_tapered_loft(name, stations, col, mat, segs=12, subsurf=1, cap_ends=True):
    """Build an organic tapered loft mesh from [(Vector(pos), rx, ry_or_rz)] stations."""
    bm = bmesh.new()
    rings = []
    pts = [Vector(s[0]) for s in stations]
    for i, s in enumerate(stations):
        pos = pts[i]
        rx = s[1]
        rz = s[2] if len(s) > 2 else rx
        if i == 0:
            tang = (pts[1] - pts[0]).normalized()
        elif i == len(pts) - 1:
            tang = (pts[-1] - pts[-2]).normalized()
        else:
            tang = (pts[i + 1] - pts[i - 1]).normalized()
        if tang.length < 1e-6:
            tang = Vector((0, 0, 1))
        up_ref = Vector((0, 1, 0)) if abs(tang.y) < 0.85 else Vector((1, 0, 0))
        u_ax = tang.cross(up_ref).normalized()
        v_ax = tang.cross(u_ax).normalized()
        ring = []
        for k in range(segs):
            a = 2.0 * math.pi * k / segs
            p = pos + u_ax * (rx * math.cos(a)) + v_ax * (rz * math.sin(a))
            ring.append(bm.verts.new(p))
        rings.append(ring)

    for i in range(len(rings) - 1):
        r0, r1 = rings[i], rings[i + 1]
        for k in range(segs):
            nk = (k + 1) % segs
            bm.faces.new((r0[k], r0[nk], r1[nk], r1[k]))
    if cap_ends:
        bm.faces.new(rings[0][::-1])
        bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    col.objects.link(obj)
    obj.data.materials.append(mat)
    for p in obj.data.polygons:
        p.use_smooth = True
    if subsurf > 0:
        mod = obj.modifiers.new("Subsurf", 'SUBSURF')
        mod.levels = subsurf
        mod.render_levels = subsurf
    return obj


def add_lathed_vessel(name, profile_rz, center, col, mat, segs=24):
    """Build a lathed vessel around local Z from [(r, z_offset), ...] profile."""
    bm = bmesh.new()
    cx, cy, cz = center
    rings = []
    for r, dz in profile_rz:
        ring = []
        for k in range(segs):
            a = 2.0 * math.pi * k / segs
            ring.append(bm.verts.new((cx + r * math.cos(a), cy + r * math.sin(a), cz + dz)))
        rings.append(ring)
    for i in range(len(rings) - 1):
        r0, r1 = rings[i], rings[i + 1]
        for k in range(segs):
            nk = (k + 1) % segs
            bm.faces.new((r0[k], r0[nk], r1[nk], r1[k]))
    bm.faces.new(rings[0][::-1])
    bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    col.objects.link(obj)
    obj.data.materials.append(mat)
    apply_clean_normals(obj, angle_deg=48.0)
    return obj


def add_sculpted_horse_statue(base_pos, col, mats):
    """
    Build a finely sculpted rearing golden winged Chollima horse statue on a stepped mahogany plinth.
    Uses tapered multi-station organic lofts + airfoil feather-blade wings (no crude pipe sticks!).
    """
    bx, by, bz = base_pos
    # Stepped polished mahogany plinth + brass nameplate
    add_beveled_box("Statue_PlinthBase", (0.28, 0.16, 0.034), (bx, by, bz + 0.017), col, mats["wood_warm"], bevel_width=0.005, bevel_segs=3)
    add_beveled_box("Statue_PlinthUpper", (0.23, 0.13, 0.024), (bx, by, bz + 0.044), col, mats["wood_warm"], bevel_width=0.004, bevel_segs=3)
    add_beveled_box("Statue_BrassPlate", (0.14, 0.01, 0.018), (bx, by - 0.081, bz + 0.017), col, mats["trim_gold"], bevel_width=0.002)

    gz = bz + 0.056  # top of plinth
    if "statue_bronze" not in mats:
        mats["statue_bronze"] = make_mat(
            "statue_bronze", (0.56, 0.41, 0.17),
            metallic=0.88, roughness=0.34, ao_strength=0.35, rough_var=0.06, bump_strength=0.015
        )
    gold = mats["statue_bronze"]

    # 1. Sculpted Muscular Rearing Torso (haunches -> narrow waist -> broad barrel chest)
    add_tapered_loft("Horse_Torso", [
        ((bx + 0.068, by, gz + 0.068), 0.020, 0.024),
        ((bx + 0.048, by, gz + 0.090), 0.032, 0.036),
        ((bx + 0.018, by, gz + 0.120), 0.026, 0.030),
        ((bx - 0.015, by, gz + 0.155), 0.029, 0.035),
        ((bx - 0.045, by, gz + 0.192), 0.034, 0.040),
        ((bx - 0.062, by, gz + 0.215), 0.022, 0.025),
    ], col, gold, segs=14, subsurf=1)

    # 2. Arched Neck + Flowing Mane Crest
    add_tapered_loft("Horse_Neck", [
        ((bx - 0.046, by, gz + 0.195), 0.026, 0.030),
        ((bx - 0.064, by, gz + 0.238), 0.020, 0.025),
        ((bx - 0.078, by, gz + 0.275), 0.016, 0.021),
        ((bx - 0.084, by, gz + 0.300), 0.014, 0.017),
    ], col, gold, segs=12, subsurf=1)
    add_tapered_loft("Horse_Mane", [
        ((bx - 0.032, by, gz + 0.205), 0.005, 0.012),
        ((bx - 0.046, by, gz + 0.250), 0.006, 0.014),
        ((bx - 0.062, by, gz + 0.292), 0.005, 0.012),
        ((bx - 0.076, by, gz + 0.312), 0.003, 0.007),
    ], col, gold, segs=8, subsurf=1)

    # 3. Sculpted Equine Head & Muzzle + Pointed Ears
    add_tapered_loft("Horse_Head", [
        ((bx - 0.074, by, gz + 0.304), 0.015, 0.018),
        ((bx - 0.092, by, gz + 0.298), 0.015, 0.018),
        ((bx - 0.114, by, gz + 0.285), 0.011, 0.013),
        ((bx - 0.136, by, gz + 0.272), 0.008, 0.009),
    ], col, gold, segs=12, subsurf=1)
    for ey in (-0.009, 0.009):
        add_cylinder(f"Horse_Ear_{ey:.3f}", 0.0055, 0.022, (bx - 0.076, by + ey, gz + 0.320), col, gold, segs=8, radius2=0.001, rot=(0, math.radians(-10), 0))

    # 4. Articulated Hindlegs (thigh -> hock -> fetlock -> hoof planted on plinth)
    for hy in (-0.018, 0.018):
        add_tapered_loft(f"Horse_HindLeg_{hy:.3f}", [
            ((bx + 0.052, by + hy, gz + 0.088), 0.016, 0.018),
            ((bx + 0.068, by + hy, gz + 0.055), 0.010, 0.012),
            ((bx + 0.074, by + hy, gz + 0.032), 0.008, 0.009),
            ((bx + 0.062, by + hy, gz + 0.010), 0.007, 0.007),
            ((bx + 0.058, by + hy, gz + 0.001), 0.010, 0.010),
        ], col, gold, segs=10, subsurf=1)

    # 5. Dynamic Raised Forelegs (shoulder -> knee -> cannon -> hoof)
    for side_tag, dy, k_z, h_z in [("L", -0.020, 0.212, 0.175), ("R", 0.020, 0.228, 0.205)]:
        add_tapered_loft(f"Horse_ForeLeg_{side_tag}", [
            ((bx - 0.042, by + dy, gz + 0.190), 0.013, 0.015),
            ((bx - 0.072, by + dy, gz + 0.205), 0.009, 0.010),
            ((bx - 0.098, by + dy, gz + k_z), 0.007, 0.008),
            ((bx - 0.114, by + dy, gz + h_z), 0.008, 0.009),
        ], col, gold, segs=10, subsurf=1)

    # 6. Layered Sculpted Airfoil Wing Blades (3 primary + 2 covert feathers per wing)
    for wy in (-1.0, 1.0):
        for wi, (dz, dy_off, reach) in enumerate([(0.0, 0.0, 0.155), (0.024, 0.012, 0.138), (0.044, 0.022, 0.116), (0.012, 0.008, 0.088), (0.032, 0.016, 0.078)]):
            bm_w = bmesh.new()
            wing_pts = [
                (bx - 0.024, by + wy * 0.022, gz + 0.188 + dz * 0.25, 0.004, 0.014),
                (bx + 0.018, by + wy * (0.044 + dy_off), gz + 0.228 + dz * 0.65, 0.004, 0.016),
                (bx + 0.068, by + wy * (0.058 + dy_off), gz + 0.258 + dz, 0.003, 0.013),
                (bx + reach - 0.03, by + wy * (0.064 + dy_off), gz + 0.270 + dz * 0.85, 0.002, 0.005),
            ]
            w_rings = []
            for px, py, pz, t_y, h_z in wing_pts:
                w_rings.append([
                    bm_w.verts.new((px, py - t_y, pz - h_z)),
                    bm_w.verts.new((px, py + t_y, pz - h_z)),
                    bm_w.verts.new((px, py + t_y, pz + h_z)),
                    bm_w.verts.new((px, py - t_y, pz + h_z)),
                ])
            for i in range(len(w_rings) - 1):
                r0, r1 = w_rings[i], w_rings[i + 1]
                for k in range(4):
                    nk = (k + 1) % 4
                    bm_w.faces.new((r0[k], r0[nk], r1[nk], r1[k]))
            bm_w.faces.new(w_rings[0][::-1])
            bm_w.faces.new(w_rings[-1])
            bmesh.ops.recalc_face_normals(bm_w, faces=bm_w.faces)
            wm = bpy.data.meshes.new(f"Horse_WingFeather_{wy:.0f}_{wi}")
            bm_w.to_mesh(wm)
            bm_w.free()
            w_obj = bpy.data.objects.new(f"Horse_WingFeather_{wy:.0f}_{wi}", wm)
            col.objects.link(w_obj)
            w_obj.data.materials.append(gold)
            for p in w_obj.data.polygons:
                p.use_smooth = True
            mod = w_obj.modifiers.new("Subsurf", 'SUBSURF')
            mod.levels = 1
            mod.render_levels = 1

    # 7. Flowing S-Curved Tail
    add_tapered_loft("Horse_Tail", [
        ((bx + 0.068, by, gz + 0.090), 0.009, 0.011),
        ((bx + 0.100, by, gz + 0.088), 0.012, 0.014),
        ((bx + 0.122, by, gz + 0.060), 0.010, 0.012),
        ((bx + 0.130, by, gz + 0.024), 0.005, 0.006),
    ], col, gold, segs=10, subsurf=1)


def build_highback_seat(name, cx, cy, col, mats):
    """Build a cushioned olive-green high-back crew seat with crimson piping & golden Chollima crest."""
    # Floor mounting pedestal & swivel base (floor top is z=0.66)
    add_beveled_box(f"{name}_BasePlate", (0.34, 0.36, 0.03), (cx, cy, 0.675), col, mats["dark_metal"], bevel_width=0.008)
    add_cylinder(f"{name}_Pedestal", 0.085, 0.24, (cx, cy, 0.80), col, mats["dark_metal"], segs=18)

    # Contoured seat pan & side thigh bolsters
    add_beveled_box(f"{name}_SeatPan", (0.48, 0.48, 0.11), (cx, cy + 0.03, 0.96), col, mats["seat_olive"], bevel_width=0.04, bevel_segs=3)
    for sx in (-0.21, 0.21):
        add_beveled_box(f"{name}_ThighBolster_{sx:.2f}", (0.09, 0.44, 0.12), (cx + sx, cy + 0.03, 0.99), col, mats["seat_olive"], bevel_width=0.035, bevel_segs=3)

    # Reclined contoured backrest (10 deg) + lumbar bolsters + padded headrest
    tilt = math.radians(-10.0)
    add_beveled_box(f"{name}_Backrest", (0.46, 0.12, 0.66), (cx, cy - 0.18, 1.32), col, mats["seat_olive"], bevel_width=0.045, bevel_segs=3, rot=(tilt, 0, 0))
    for sx in (-0.20, 0.20):
        add_beveled_box(f"{name}_BackBolster_{sx:.2f}", (0.09, 0.14, 0.56), (cx + sx, cy - 0.16, 1.30), col, mats["seat_olive"], bevel_width=0.035, bevel_segs=3, rot=(tilt, 0, 0))
        # Crimson accent piping strip on back edge
        add_beveled_box(f"{name}_CrimsonTrim_{sx:.2f}", (0.025, 0.04, 0.50), (cx + sx * 1.12, cy - 0.22, 1.30), col, mats["seat_crimson"], bevel_width=0.008, rot=(tilt, 0, 0))
    add_beveled_box(f"{name}_Headrest", (0.34, 0.13, 0.20), (cx, cy - 0.23, 1.72), col, mats["seat_olive"], bevel_width=0.045, bevel_segs=3, rot=(tilt, 0, 0))

    # Golden Chollima crest medallion on rear of headrest/backrest (visible from driver/cabin POV!)
    add_cylinder(f"{name}_GoldCrest", 0.075, 0.018, (cx, cy - 0.255, 1.50), col, mats["trim_gold"], segs=20, rot=(math.radians(80), 0, 0))
    add_beveled_box(f"{name}_GoldBanner", (0.22, 0.016, 0.045), (cx, cy - 0.225, 1.33), col, mats["seat_crimson"], bevel_width=0.005, rot=(tilt, 0, 0))

    # Padded armrests
    for sx in (-0.27, 0.27):
        add_beveled_box(f"{name}_Armrest_{sx:.2f}", (0.065, 0.34, 0.055), (cx + sx, cy - 0.02, 1.15), col, mats["dark_metal"], bevel_width=0.02)


def build_part4_cockpit_props(mats):
    mats.update({
        "seat_olive": make_mat(
            "seat_olive", (0.14, 0.20, 0.11),
            metallic=0.0, roughness=0.82, ao_strength=0.40, rough_var=0.08, bump_strength=0.028, noise_scale=75.0
        ),
        "seat_crimson": make_mat(
            "seat_crimson", (0.46, 0.06, 0.06),
            metallic=0.05, roughness=0.65, ao_strength=0.35
        ),
        "ceramic_white": make_mat(
            "ceramic_white", (0.76, 0.74, 0.70),
            metallic=0.0, roughness=0.45, coat=0.3, ao_strength=0.25
        ),
        "leaf_green": make_mat(
            "leaf_green", (0.16, 0.42, 0.15),
            metallic=0.0, roughness=0.65, ao_strength=0.25
        ),
    })

    col = bpy.data.collections.new("WF_Chollima_Part4_CockpitProps")
    bpy.context.scene.collection.children.link(col)

    # 1. Dual Cushioned Olive-Green High-Back Crew Seats (x=±0.64, y=2.04)
    build_highback_seat("Seat_DriverL", -0.64, 2.04, col, mats)
    build_highback_seat("Seat_CopilotR", 0.64, 2.04, col, mats)

    # 2. Sculpted Golden Rearing Chollima Horse Statue on Mahogany Plinth (right glareshield top z=1.49)
    add_sculpted_horse_statue((0.82, 3.22, 1.49), col, mats)

    # Lathed curved-belly ceramic flower vase with multi-petal red blossoms & draping green leaves
    vase_profile = [
        (0.026, 0.000),
        (0.028, 0.006),
        (0.043, 0.032),
        (0.045, 0.056),
        (0.036, 0.082),
        (0.024, 0.098),
        (0.023, 0.108),
        (0.030, 0.118),
        (0.026, 0.120),
    ]
    add_lathed_vessel("Props_VaseBody", vase_profile, (0.56, 3.22, 1.49), col, mats["ceramic_white"], segs=24)
    for idx, (fx, fy, fz) in enumerate([(0.56, 3.22, 1.675), (0.526, 3.205, 1.652), (0.594, 3.235, 1.658)]):
        add_pipe(f"Props_FlowerStem_{idx}", [(0.56, 3.22, 1.56), (0.56 + (fx - 0.56) * 0.45, 3.22, 1.618), (fx, fy, fz - 0.010)], 0.0032, col, mats["leaf_green"], segs=6)
        # Green calyx cup + 6 larger cupped crimson petals + golden stamen center
        add_cylinder(f"Props_FlowerCalyx_{idx}", 0.008, 0.010, (fx, fy, fz - 0.010), col, mats["leaf_green"], segs=8, radius2=0.013)
        for pi in range(6):
            pa = pi * math.pi / 3.0 + idx * 0.4
            px = fx + 0.014 * math.cos(pa)
            py = fy + 0.014 * math.sin(pa)
            add_beveled_box(f"Props_PetalOut_{idx}_{pi}", (0.018, 0.013, 0.006), (px, py, fz),
                            col, mats["paint_red_metal"], bevel_width=0.002, rot=(math.radians(28) * math.sin(pa), math.radians(-28) * math.cos(pa), pa))
        for pi in range(4):
            pa = pi * math.pi / 2.0 + 0.35 + idx * 0.4
            px = fx + 0.008 * math.cos(pa)
            py = fy + 0.008 * math.sin(pa)
            add_beveled_box(f"Props_PetalIn_{idx}_{pi}", (0.013, 0.010, 0.005), (px, py, fz + 0.006),
                            col, mats["seat_crimson"], bevel_width=0.0015, rot=(math.radians(42) * math.sin(pa), math.radians(-42) * math.cos(pa), pa))
        add_uv_sphere(f"Props_Stamen_{idx}", 0.0055, (fx, fy, fz + 0.007), col, mats["trim_gold"], segs=8, rings=6)

    for li in range(4):
        la = li * math.pi / 2.0 + 0.45
        lx0, ly0 = 0.56 + 0.014 * math.cos(la), 3.22 + 0.014 * math.sin(la)
        lx1, ly1 = 0.56 + 0.052 * math.cos(la), 3.22 + 0.052 * math.sin(la)
        add_tapered_loft(f"Props_Leaf_{li}", [
            ((lx0, ly0, 1.595), 0.003, 0.008),
            ((0.56 + 0.034 * math.cos(la), 3.22 + 0.034 * math.sin(la), 1.628), 0.003, 0.014),
            ((lx1, ly1, 1.610), 0.001, 0.004),
        ], col, mats["leaf_green"], segs=6, subsurf=0)

    # 3. Center Console Tray Hero Props (resting cleanly on z=0.78 tray, clear of sloped screen)
    tz = 0.78
    # Precision lathed stainless-steel vacuum thermos with stepped shoulder, crimson band & screw-on cup cap
    thermos_profile = [
        (0.042, 0.000),
        (0.044, 0.012),
        (0.044, 0.165),
        (0.038, 0.188),
        (0.035, 0.194),
        (0.041, 0.196),
        (0.040, 0.244),
        (0.034, 0.250),
    ]
    add_lathed_vessel("Props_ThermosBody", thermos_profile, (-0.19, 2.40, tz), col, mats["steel_bright"], segs=28)
    add_cylinder("Props_ThermosBand", 0.0452, 0.042, (-0.19, 2.40, tz + 0.115), col, mats["seat_crimson"], segs=28)
    add_torus_ring("Props_ThermosCapSeam", 0.0405, 0.003, (-0.19, 2.40, tz + 0.195), col, mats["dark_metal"], segs=24, minor_segs=6)

    # Vintage matchbox with slid inner tray & tiny red-tipped matches
    add_beveled_box("Props_MatchboxOuter", (0.095, 0.065, 0.026), (-0.04, 2.40, tz + 0.013), col, mats["guard_yellow"], bevel_width=0.004)
    add_beveled_box("Props_MatchboxInner", (0.085, 0.055, 0.020), (-0.02, 2.38, tz + 0.011), col, mats["wood_warm"], bevel_width=0.003)
    for mi in range(3):
        add_cylinder(f"Props_MatchStick_{mi}", 0.0025, 0.04, (-0.01 + mi * 0.01, 2.365, tz + 0.024), col, mats["wood_warm"], segs=6, rot=(math.radians(82), 0, math.radians(15 * mi)))
        add_uv_sphere(f"Props_MatchTip_{mi}", 0.004, (-0.01 + mi * 0.01, 2.345, tz + 0.026), col, mats["paint_red_metal"], segs=8, rings=6)

    # Heavy cast-metal ashtray
    add_cylinder("Props_AshtrayOuter", 0.055, 0.026, (0.09, 2.40, tz + 0.013), col, mats["dark_metal"], segs=24)
    add_cylinder("Props_AshtrayBowl", 0.042, 0.012, (0.09, 2.40, tz + 0.022), col, mats["rubber_seal"], segs=24)

    # Crimson field notebook with gold spine & embossed star disc
    add_beveled_box("Props_NotebookBody", (0.11, 0.15, 0.022), (0.20, 2.48, tz + 0.011), col, mats["seat_crimson"], bevel_width=0.004, rot=(0, 0, math.radians(-12)))
    add_cylinder("Props_NotebookStar", 0.016, 0.006, (0.20, 2.48, tz + 0.023), col, mats["trim_gold"], segs=10)

    # 4. Overhead Rearview Mirror with Red & Gold Chinese Knot Tassel (x=0.0, y=2.84, z=2.52)
    add_cylinder("Mirror_Stalk", 0.014, 0.18, (0.0, 2.86, 2.66), col, mats["dark_metal"], segs=14)
    add_beveled_box("Mirror_Housing", (0.38, 0.04, 0.11), (0.0, 2.84, 2.54), col, mats["dark_metal"], bevel_width=0.014, bevel_segs=3)
    add_beveled_box("Mirror_Glass", (0.34, 0.015, 0.082), (0.0, 2.825, 2.54), col, mats["steel_bright"], bevel_width=0.004)
    # Chinese knot + golden medallion + flowing crimson tassel
    add_pipe("Mirror_Cord", [(0.0, 2.83, 2.49), (0.0, 2.83, 2.42)], 0.004, col, mats["seat_crimson"], segs=6)
    add_beveled_box("Mirror_ChineseKnot", (0.048, 0.018, 0.048), (0.0, 2.83, 2.40), col, mats["paint_red_metal"], bevel_width=0.008, rot=(0, math.radians(45), 0))
    add_cylinder("Mirror_GoldMedallion", 0.028, 0.012, (0.0, 2.83, 2.33), col, mats["trim_gold"], segs=20, rot=(math.radians(90), 0, 0))
    add_cylinder("Mirror_Tassel", 0.014, 0.10, (0.0, 2.83, 2.25), col, mats["paint_red_metal"], segs=14, radius2=0.024)


def main():
    clear_scene()
    mats = create_materials()
    build_part1_hull(mats)
    build_part2_propulsion_roof(mats)
    build_part3_cockpit_dash(mats)
    build_part4_cockpit_props(mats)
    scene, cam = setup_render()

    sky_fill = bpy.data.objects.get("SkyFill")
    if sky_fill and sky_fill.data:
        sky_fill.data.energy = 180.0

    cab_light = bpy.data.lights.new("CockpitFill", type='AREA')
    cab_light.energy = 26.0
    cab_light.color = (1.0, 0.88, 0.72)
    cab_light.size = 1.6
    cl_obj = bpy.data.objects.new("CockpitFill", cab_light)
    scene.collection.objects.link(cl_obj)
    cl_obj.location = (0.0, 2.15, 2.25)
    cl_obj.rotation_euler = (Vector((0.0, 2.95, 1.05)) - cl_obj.location).to_track_quat('-Z', 'Y').to_euler()

    def render_p4(loc, target, out_name, lens=28):
        cam.data.lens = lens
        cam.location = Vector(loc)
        cam.rotation_euler = (Vector(target) - cam.location).to_track_quat('-Z', 'Y').to_euler()
        scene.render.filepath = os.path.join(PREVIEW_DIR, out_name)
        bpy.ops.render.render(write_still=True)

    render_p4((0.0, 1.25, 1.56), (0.0, 2.95, 1.15), "p4_01_cockpit_full_pov.png", lens=24)
    render_p4((0.25, 2.38, 1.82), (0.74, 3.22, 1.70), "p4_02_chollima_statue_closeup.png", lens=40)
    render_p4((-0.05, 1.75, 1.48), (0.0, 2.68, 0.88), "p4_03_seats_console_props_closeup.png", lens=32)
    print("PART4_BUILD_OK")


if __name__ == "__main__":
    main()
