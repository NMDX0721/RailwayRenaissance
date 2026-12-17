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

PREVIEW_DIR = r"C:\Users\Oe_Lee\.gemini\antigravity\brain\7ceaf691-8463-46c6-9bc6-6809dfe206be\sand_craft_part2"
os.makedirs(PREVIEW_DIR, exist_ok=True)


def add_uv_sphere(name, r, center, col, mat, segs=16, rings=10):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=rings, radius=r)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    col.objects.link(obj)
    obj.location = center
    obj.data.materials.append(mat)
    for p in obj.data.polygons:
        p.use_smooth = True
    return obj


def add_torus_ring(name, major_r, minor_r, center, col, mat, segs=28, minor_segs=10, rot=(0, 0, 0)):
    bm = bmesh.new()
    rings = []
    for i in range(segs):
        theta = 2.0 * math.pi * i / segs
        ct, st = math.cos(theta), math.sin(theta)
        ring = []
        for j in range(minor_segs):
            phi = 2.0 * math.pi * j / minor_segs
            r = major_r + minor_r * math.cos(phi)
            z = minor_r * math.sin(phi)
            ring.append(bm.verts.new((r * ct, r * st, z)))
        rings.append(ring)
    for i in range(segs):
        ni = (i + 1) % segs
        for j in range(minor_segs):
            nj = (j + 1) % minor_segs
            bm.faces.new((rings[i][j], rings[ni][j], rings[ni][nj], rings[i][nj]))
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


def attach_to_pivot(obj, pivot):
    """Reparent an object created in world space onto a hinge pivot while preserving its exact world position."""
    piv_loc = pivot.location
    if obj.location.length < 1e-6 and obj.type == 'MESH':
        for v in obj.data.vertices:
            v.co -= piv_loc
        obj.data.update()
        obj.parent = pivot
        obj.location = (0.0, 0.0, 0.0)
    elif obj.type == 'CURVE' and obj.location.length < 1e-6:
        for sp in obj.data.splines:
            for pt in sp.points:
                pt.co.x -= piv_loc.x
                pt.co.y -= piv_loc.y
                pt.co.z -= piv_loc.z
        obj.parent = pivot
        obj.location = (0.0, 0.0, 0.0)
    else:
        world_loc = obj.location.copy()
        obj.parent = pivot
        obj.location = world_loc - piv_loc


def build_deployable_airfoil_wing(name, sx, col, mat):
    """Build a tapered cobalt-blue deployable short wing spanning |x| = 1.70 .. 2.68 (zero hull clip!)."""
    stations = [
        # (x_abs, y_lead, y_trail, z_bot, z_top)
        (1.70, -2.42, -3.86, 0.94, 1.14),
        (2.00, -2.48, -3.82, 0.95, 1.13),
        (2.35, -2.56, -3.76, 0.96, 1.12),
        (2.68, -2.66, -3.70, 0.97, 1.10),
    ]
    bm = bmesh.new()
    rings = []
    for xa, yl, yt, zb, zt in stations:
        x = xa * sx
        zm = 0.5 * (zb + zt)
        hz = 0.5 * (zt - zb)
        yc = 0.5 * (yl + yt)
        # 8-point cambered airfoil profile around (yl..yt, zb..zt)
        pts = [
            (x, yl, zm),
            (x, yl + (yc - yl) * 0.45, zm + hz * 0.88),
            (x, yc, zt),
            (x, yt + (yc - yt) * 0.45, zm + hz * 0.72),
            (x, yt, zm),
            (x, yt + (yc - yt) * 0.45, zm - hz * 0.68),
            (x, yc, zb),
            (x, yl + (yc - yl) * 0.45, zm - hz * 0.82),
        ]
        rings.append([bm.verts.new(p) for p in pts])
    for i in range(len(rings) - 1):
        r0, r1 = rings[i], rings[i + 1]
        for k in range(8):
            nk = (k + 1) % 8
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
    apply_clean_normals(obj, angle_deg=38.0)
    return obj


def build_sand_reactor_pod(name, sx, col, mat):
    """
    Build a wingtip-mounted Closed-Loop Fluidized Silica-Bed Sand-Energy Reactor Pod.
    Centered at |x| = 2.95 (|x| = 2.60 .. 3.30, nearly 1 m clear of hull!).
    NO aviation fan blades: front armored thermal radiator louver cone + side pressurized quartz sand bed.
    """
    stations = [
        # (y, x_inner, x_outer, z_bot, z_top, superellipse_p)
        (-4.35, 2.66, 3.24, 0.62, 1.44, 3.0),
        (-4.20, 2.62, 3.28, 0.56, 1.50, 3.6),
        (-3.95, 2.60, 3.30, 0.54, 1.54, 4.2),
        (-3.20, 2.60, 3.30, 0.54, 1.54, 4.4),
        (-2.45, 2.60, 3.30, 0.54, 1.54, 4.2),
        (-2.18, 2.62, 3.28, 0.58, 1.48, 3.6),
        (-1.98, 2.66, 3.24, 0.64, 1.42, 3.0),
        (-1.86, 2.74, 3.16, 0.72, 1.34, 2.6),
    ]
    nt = 32
    bm = bmesh.new()
    rings = []
    for y, xi, xo, zb, zt, p in stations:
        cx = 0.5 * (xi + xo) * sx
        rx = 0.5 * (xo - xi)
        cz = 0.5 * (zb + zt)
        rz = 0.5 * (zt - zb)
        ring = []
        for i in range(nt):
            th = 2.0 * math.pi * i / nt
            c, s = math.cos(th), math.sin(th)
            nx = math.copysign(abs(c) ** (2.0 / p), c)
            nz = math.copysign(abs(s) ** (2.0 / p), s)
            ring.append(bm.verts.new((cx + nx * rx, y, cz + nz * rz)))
        rings.append(ring)

    for yi in range(len(stations) - 1):
        r0, r1 = rings[yi], rings[yi + 1]
        for i in range(nt):
            ni = (i + 1) % nt
            bm.faces.new((r0[i], r0[ni], r1[ni], r1[i]))
    bm.faces.new(rings[0][::-1])
    bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    col.objects.link(obj)
    obj.data.materials.append(mat)
    apply_clean_normals(obj, angle_deg=42.0)
    return obj


def build_part2_propulsion_roof(mats):
    if "glow_red" not in mats:
        mats["glow_red"] = make_mat(
            "glow_red", (1.0, 0.20, 0.16), metallic=0.0, roughness=0.20,
            emission=(1.0, 0.18, 0.14), emission_strength=4.5
        )
    if "glow_green" not in mats:
        mats["glow_green"] = make_mat(
            "glow_green", (0.20, 1.0, 0.45), metallic=0.0, roughness=0.20,
            emission=(0.18, 1.0, 0.42), emission_strength=4.0
        )
    if "glow_sand_amber" not in mats:
        mats["glow_sand_amber"] = make_mat(
            "glow_sand_amber", (1.0, 0.66, 0.16), metallic=0.0, roughness=0.18,
            emission=(1.0, 0.60, 0.12), emission_strength=4.8
        )
    if "glow_radar_strobe" not in mats:
        mats["glow_radar_strobe"] = make_mat(
            "glow_radar_strobe", (1.0, 0.42, 0.16), metallic=0.0, roughness=0.14,
            emission=(1.0, 0.36, 0.12), emission_strength=5.5
        )
    if "copper_pipe" not in mats:
        mats["copper_pipe"] = make_mat("copper_pipe", (0.72, 0.44, 0.26), metallic=0.88, roughness=0.25, brushed=True)
    if "guard_yellow" not in mats:
        mats["guard_yellow"] = make_mat("guard_yellow", (0.82, 0.64, 0.14), metallic=0.06, roughness=0.38)

    ext_dark = mats.get("ext_dark_metal", mats["dark_metal"])

    col = bpy.data.collections.new("WF_Chollima_Part2_PropulsionRoof")
    bpy.context.scene.collection.children.link(col)

    # 1. Deployable Folding Side-Wings + Wingtip Closed-Loop Fluidized Silica-Bed Sand-Energy Reactors
    for tag, sx in [("R", 1.0), ("L", -1.0)]:
        # Hinge Pivot on side hull wall (|x|=1.67, y=-3.10, z=1.04) — rotates cleanly in Unity for flight deploy/stow!
        pivot = bpy.data.objects.new(f"Chollima_WingPivot_{tag}", None)
        pivot.empty_display_type = 'ARROWS'
        pivot.empty_display_size = 0.25
        pivot.location = (sx * 1.67, -3.10, 1.04)
        col.objects.link(pivot)

        # Hull-side fixed hinge knuckle (stays on hull, not parented to wing)
        add_cylinder(
            f"Chollima_WingHullKnuckle_{tag}", 0.085, 0.90,
            (sx * 1.65, -3.14, 1.04), col, ext_dark, segs=16, rot=(math.radians(90), 0, 0)
        )

        wing_children = []
        # 1a. Deployable Tapered Cobalt-Blue Short Wing + Gold Leading Edge + Flap Seam
        wing_children.append(build_deployable_airfoil_wing(f"Wing_MainAirfoil_{tag}", sx, col, mats["hull_primary"]))
        wing_children.append(add_beveled_box(
            f"Wing_LeadingGold_{tag}", (0.88, 0.04, 0.032),
            (sx * 2.18, -2.52, 1.04), col, mats["trim_gold"], bevel_width=0.005, rot=(0, 0, math.radians(-sx * 13.0))
        ))
        wing_children.append(add_beveled_box(
            f"Wing_FlapSeam_{tag}", (0.84, 0.026, 0.022),
            (sx * 2.18, -3.72, 1.03), col, ext_dark, bevel_width=0.004, rot=(0, 0, math.radians(sx * 6.0))
        ))
        wing_children.append(add_beveled_box(
            f"Wing_HydraulicStrut_{tag}", (0.48, 0.06, 0.06),
            (sx * 1.92, -3.14, 0.88), col, mats["steel_bright"], bevel_width=0.008, rot=(0, math.radians(sx * -22.0), 0)
        ))

        # 1b. Wingtip Closed-Loop Fluidized Silica-Bed Reactor Pod (|x|=2.60..3.30, centered at |x|=2.95)
        pod_cx = sx * 2.95
        wing_children.append(build_sand_reactor_pod(f"Pod_ReactorShell_{tag}", sx, col, mats["hull_primary"]))
        wing_children.append(add_beveled_box(
            f"Pod_GoldTrim_{tag}", (0.03, 1.72, 0.042),
            (sx * 3.295, -3.20, 0.72), col, mats["trim_gold"], bevel_width=0.005
        ))

        # Front Armored Thermal Radiator Cone & Amber Magnetic Containment Ring (NO aviation fan blades!)
        wing_children.append(add_torus_ring(
            f"Pod_MagFrontRing_{tag}", 0.23, 0.034,
            (pod_cx, -1.87, 1.03), col, ext_dark, segs=28, minor_segs=10, rot=(math.radians(90), 0, 0)
        ))
        wing_children.append(add_torus_ring(
            f"Pod_MagAmberRing_{tag}", 0.175, 0.018,
            (pod_cx, -1.855, 1.03), col, mats["glow_sand_amber"], segs=24, minor_segs=8, rot=(math.radians(90), 0, 0)
        ))
        wing_children.append(add_cylinder(
            f"Pod_SensorNoseCap_{tag}", 0.095, 0.12,
            (pod_cx, -1.83, 1.03), col, mats["trim_gold"], segs=20, rot=(math.radians(90), 0, 0), radius2=0.035
        ))
        for li in range(5):
            lz = 0.89 + li * 0.07
            wing_children.append(add_beveled_box(
                f"Pod_FrontThermalLouver_{tag}_{li}", (0.28, 0.045, 0.018),
                (pod_cx, -1.86, lz), col, ext_dark, bevel_width=0.004
            ))

        # Outer Side Pressurized Quartz-Glass Fluidized Silica-Bed Chamber (glowing amber sand + cyan arc filaments!)
        wing_children.append(add_beveled_box(
            f"Pod_QuartzBezel_{tag}", (0.075, 0.96, 0.30),
            (sx * 3.29, -3.20, 1.18), col, ext_dark, bevel_width=0.020, bevel_segs=3
        ))
        wing_children.append(add_beveled_box(
            f"Pod_QuartzChamber_{tag}", (0.055, 0.86, 0.22),
            (sx * 3.305, -3.20, 1.18), col, mats["rubber_seal"], bevel_width=0.006
        ))
        # Glowing fluidized silica bed (golden-amber core) + twin cyan electric-arc plasma filaments
        wing_children.append(add_beveled_box(
            f"Pod_FluidizedSandBed_{tag}", (0.045, 0.80, 0.15),
            (sx * 3.314, -3.20, 1.165), col, mats["glow_sand_amber"], bevel_width=0.010
        ))
        for az in (1.13, 1.21):
            wing_children.append(add_cylinder(
                f"Pod_PlasmaArc_{tag}_{az:.2f}", 0.013, 0.78,
                (sx * 3.326, -3.20, az), col, mats["glow_thruster"], segs=12, rot=(math.radians(90), 0, 0)
            ))
        for ry in (-3.50, -3.30, -3.10, -2.90):
            wing_children.append(add_beveled_box(
                f"Pod_QuartzCageBar_{tag}_{ry:.2f}", (0.036, 0.024, 0.25),
                (sx * 3.338, ry, 1.18), col, mats["steel_bright"], bevel_width=0.004
            ))

        # Top Bolted Sand-Fuel Hopper Cap + Cross-Bar Handle + 6 Bolts + Dual Silica Feed Pipes
        wing_children.append(add_cylinder(
            f"Pod_SandHopperCollar_{tag}", 0.16, 0.05,
            (pod_cx, -2.95, 1.54), col, ext_dark, segs=22
        ))
        wing_children.append(add_cylinder(
            f"Pod_SandHopperLid_{tag}", 0.13, 0.035,
            (pod_cx, -2.95, 1.57), col, mats["steel_bright"], segs=22
        ))
        wing_children.append(add_beveled_box(
            f"Pod_SandHopperHandle_{tag}", (0.17, 0.028, 0.022),
            (pod_cx, -2.95, 1.595), col, ext_dark, bevel_width=0.004
        ))
        for bi in range(6):
            ba = bi * math.pi / 3.0
            wing_children.append(add_cylinder(
                f"Pod_SandHopperBolt_{tag}_{bi}", 0.010, 0.016,
                (pod_cx + 0.115 * math.cos(ba), -2.95 + 0.115 * math.sin(ba), 1.59), col, ext_dark, segs=6
            ))
        wing_children.append(add_pipe(
            f"Pod_SilicaFeedPipe_{tag}",
            [(sx * 1.78, -2.95, 1.10), (sx * 2.30, -2.95, 1.14), (sx * 2.66, -2.95, 1.46)],
            0.020, col, mats["copper_pipe"], segs=10
        ))
        wing_children.append(add_pipe(
            f"Pod_CoolantReturnPipe_{tag}",
            [(sx * 1.78, -3.38, 1.10), (sx * 2.30, -3.38, 1.14), (sx * 2.66, -3.38, 1.46)],
            0.018, col, mats["steel_bright"], segs=10
        ))

        # Bottom Vitrified Silica-Slag Maintenance Hatch + Caution-Yellow Latch Bar
        wing_children.append(add_beveled_box(
            f"Pod_SlagHatch_{tag}", (0.34, 0.64, 0.04),
            (pod_cx, -3.20, 0.535), col, ext_dark, bevel_width=0.008
        ))
        wing_children.append(add_beveled_box(
            f"Pod_SlagLatch_{tag}", (0.26, 0.05, 0.028),
            (pod_cx, -3.42, 0.515), col, mats["guard_yellow"], bevel_width=0.005
        ))

        # Wingtip Nav Light (Red Port / Green Starboard)
        nav_mat = mats["glow_red"] if sx < 0 else mats["glow_green"]
        wing_children.append(add_uv_sphere(
            f"Pod_WingtipNav_{tag}", 0.034, (sx * 3.31, -2.36, 1.04), col, nav_mat, segs=12, rings=8
        ))

        # Rear Precision Lathed Converging-Diverging Magnetic-Confinement Ion Bell Nozzle (ZERO Z-fighting!)
        # Profile in (y, r_outer, r_inner)
        bell_stations = [
            (-4.28, 0.255, 0.175),
            (-4.35, 0.235, 0.170),
            (-4.42, 0.215, 0.178),
            (-4.50, 0.232, 0.198),
            (-4.54, 0.236, 0.210),
        ]
        bm_bell = bmesh.new()
        nt_b = 32
        outer_rings, inner_rings = [], []
        for by, ro, ri in bell_stations:
            ro_ring, ri_ring = [], []
            for k in range(nt_b):
                a = 2.0 * math.pi * k / nt_b
                ca, sa = math.cos(a), math.sin(a)
                ro_ring.append(bm_bell.verts.new((pod_cx + ro * ca, by, 1.03 + ro * sa)))
                ri_ring.append(bm_bell.verts.new((pod_cx + ri * ca, by, 1.03 + ri * sa)))
            outer_rings.append(ro_ring)
            inner_rings.append(ri_ring)
        for i in range(len(bell_stations) - 1):
            for k in range(nt_b):
                nk = (k + 1) % nt_b
                bm_bell.faces.new((outer_rings[i][k], outer_rings[i][nk], outer_rings[i + 1][nk], outer_rings[i + 1][k]))
                bm_bell.faces.new((inner_rings[i][nk], inner_rings[i][k], inner_rings[i + 1][k], inner_rings[i + 1][nk]))
        # Front cap & rear lip bevel face
        for k in range(nt_b):
            nk = (k + 1) % nt_b
            bm_bell.faces.new((inner_rings[0][k], inner_rings[0][nk], outer_rings[0][nk], outer_rings[0][k]))
            bm_bell.faces.new((outer_rings[-1][k], outer_rings[-1][nk], inner_rings[-1][nk], inner_rings[-1][k]))
        bmesh.ops.recalc_face_normals(bm_bell, faces=bm_bell.faces)
        bell_mesh = bpy.data.meshes.new(f"Pod_IonBell_{tag}")
        bm_bell.to_mesh(bell_mesh)
        bm_bell.free()
        bell_obj = bpy.data.objects.new(f"Pod_IonBell_{tag}", bell_mesh)
        col.objects.link(bell_obj)
        bell_obj.data.materials.append(ext_dark)
        apply_clean_normals(bell_obj, angle_deg=38.0)
        wing_children.append(bell_obj)

        # Dual copper induction coils & golden magnetic stabilizer ring
        for cy_coil, r_coil in [(-4.36, 0.238), (-4.44, 0.222)]:
            wing_children.append(add_torus_ring(
                f"Pod_IonCoil_{tag}_{cy_coil:.2f}", r_coil, 0.015,
                (pod_cx, cy_coil, 1.03), col, mats["copper_pipe"], segs=28, minor_segs=8, rot=(math.radians(90), 0, 0)
            ))
        wing_children.append(add_torus_ring(
            f"Pod_IonGoldRing_{tag}", 0.195, 0.010,
            (pod_cx, -4.46, 1.03), col, mats["trim_gold"], segs=28, minor_segs=8, rot=(math.radians(90), 0, 0)
        ))
        # Dark recessed throat backing at y=-4.33 & proud luminous ion emitter at y=-4.38 (5 cm clear -> ZERO Z-fighting!)
        wing_children.append(add_cylinder(
            f"Pod_IonBore_{tag}", 0.168, 0.04,
            (pod_cx, -4.32, 1.03), col, mats["rubber_seal"], segs=24, rot=(math.radians(90), 0, 0)
        ))
        wing_children.append(add_cylinder(
            f"Pod_IonGlow_{tag}", 0.155, 0.03,
            (pod_cx, -4.38, 1.03), col, mats["glow_thruster"], segs=24, rot=(math.radians(90), 0, 0)
        ))

        for child in wing_children:
            attach_to_pivot(child, pivot)

    # 2. Twin Balanced Recessed Auxiliary Vector Thruster Ports in Rear Diffuser (x = ±0.44, y = -5.16, z = 0.72)
    for sx in (-0.44, 0.44):
        add_torus_ring(f"Chollima_AuxNozzleRing_{sx:.2f}", 0.11, 0.025, (sx, -5.17, 0.72), col, ext_dark, segs=24, minor_segs=8, rot=(math.radians(90), 0, 0))
        add_cylinder(f"Chollima_AuxNozzleCore_{sx:.2f}", 0.08, 0.05, (sx, -5.18, 0.72), col, mats["glow_thruster"], segs=20, rot=(math.radians(90), 0, 0))

    # 3. NF-5K-Grade Roof Cooling Deck, 8-Blade Turbines, Coolant Pipes & Hatches
    add_beveled_box("Chollima_RoofSpine", (1.32, 5.20, 0.18), (0.0, -0.95, 3.09), col, ext_dark, bevel_width=0.055, bevel_segs=4)
    add_beveled_box("Chollima_RoofSpineGold", (1.36, 4.94, 0.030), (0.0, -0.95, 3.04), col, mats["trim_gold"], bevel_width=0.006)
    add_beveled_box("Chollima_RoofFrontCap", (1.10, 0.66, 0.10), (0.0, 1.76, 3.04), col, ext_dark, bevel_width=0.035)

    for hy in (-2.28, 0.96):
        add_beveled_box(f"Chollima_RoofHatch_{hy:.2f}", (0.76, 0.44, 0.04), (0.0, hy, 3.18), col, mats["rubber_seal"], bevel_width=0.01)
        add_beveled_box(f"Chollima_RoofHatchHandle_{hy:.2f}", (0.16, 0.04, 0.025), (0.0, hy + 0.14, 3.205), col, mats["steel_bright"], bevel_width=0.005)

    for fy in (-1.38, 0.04):
        add_torus_ring(f"Chollima_FanCowling_{fy:.2f}", 0.46, 0.045, (0.0, fy, 3.18), col, mats["steel_bright"], segs=32, minor_segs=10)
        add_cylinder(f"Chollima_FanWell_{fy:.2f}", 0.43, 0.06, (0.0, fy, 3.18), col, mats["rubber_seal"], segs=32)
        add_cylinder(f"Chollima_FanHub_{fy:.2f}", 0.11, 0.08, (0.0, fy, 3.195), col, mats["steel_bright"], segs=20)
        for bi in range(8):
            ang = bi * math.pi / 4.0
            bx = 0.25 * math.cos(ang)
            by = fy + 0.25 * math.sin(ang)
            add_beveled_box(
                f"Chollima_FanBlade_{fy:.2f}_{bi}", (0.24, 0.065, 0.014),
                (bx, by, 3.185), col, ext_dark, bevel_width=0.003,
                rot=(math.radians(20), 0, ang)
            )
        add_torus_ring(f"Chollima_FanWireInner_{fy:.2f}", 0.24, 0.010, (0.0, fy, 3.225), col, mats["steel_bright"], segs=28, minor_segs=6)
        add_torus_ring(f"Chollima_FanWireOuter_{fy:.2f}", 0.36, 0.010, (0.0, fy, 3.225), col, mats["steel_bright"], segs=28, minor_segs=6)
        for rot_z in (0.0, math.pi * 0.5):
            add_beveled_box(
                f"Chollima_FanStrut_{fy:.2f}_{rot_z:.1f}", (0.86, 0.020, 0.016),
                (0.0, fy, 3.222), col, mats["steel_bright"], bevel_width=0.004, rot=(0, 0, rot_z)
            )
        for bi in range(12):
            ang = bi * math.pi / 6.0
            add_cylinder(
                f"Chollima_FanBolt_{fy:.2f}_{bi}", 0.014, 0.022,
                (0.46 * math.cos(ang), fy + 0.46 * math.sin(ang), 3.218), col, ext_dark, segs=6
            )

    for sx in (-0.54, 0.54):
        c_pts = [(sx, -3.10, 3.20), (sx, -2.50, 3.21), (sx * 0.94, -1.80, 3.21), (sx * 0.94, 0.75, 3.21), (sx * 0.80, 1.25, 3.18)]
        add_pipe(f"Chollima_RoofCoolantPipe_{sx:.2f}", c_pts, 0.016, col, mats["copper_pipe"], segs=10)

    for sx in (-0.76, 0.76):
        pts = [(sx * 0.92, -3.30, 3.02), (sx, -3.30, 3.15), (sx, 1.35, 3.15), (sx * 0.92, 1.35, 3.02)]
        add_pipe(f"Chollima_RoofGrabRail_{sx:.2f}", pts, 0.018, col, mats["steel_bright"], segs=10)
        for sy in (-2.20, -0.65, 0.80):
            add_cylinder(f"Chollima_RailStandoff_{sx:.2f}_{sy:.2f}", 0.012, 0.10, (sx, sy, 3.10), col, ext_dark, segs=8)

    # 4. Clean 40-deg Rearward-Angled Gold-Tipped Radio Mast (no mid-mast rings!)
    ant_base_y, ant_base_z = -3.05, 3.18
    add_beveled_box("Chollima_AntennaBasePlate", (0.50, 0.54, 0.065), (0.0, ant_base_y, ant_base_z + 0.032), col, ext_dark, bevel_width=0.014, bevel_segs=3)
    add_cylinder("Chollima_AntennaTurret", 0.13, 0.055, (0.0, ant_base_y, ant_base_z + 0.088), col, mats["trim_gold"], segs=22)
    for sx in (-0.075, 0.075):
        add_beveled_box(f"Chollima_AntennaYoke_{sx:.3f}", (0.028, 0.09, 0.12), (sx, ant_base_y, ant_base_z + 0.145), col, ext_dark, bevel_width=0.006)
    add_cylinder("Chollima_AntennaPin", 0.016, 0.19, (0.0, ant_base_y, ant_base_z + 0.165), col, mats["steel_bright"], segs=14, rot=(0, math.radians(90), 0))
    add_pipe("Chollima_AntennaCoax", [(0.08, ant_base_y + 0.14, ant_base_z + 0.05), (0.11, ant_base_y + 0.04, ant_base_z + 0.10), (0.04, ant_base_y - 0.02, ant_base_z + 0.15)], 0.009, col, mats["rubber_seal"], segs=8)

    ang = math.radians(40.0)
    mast_len = 1.24
    mast_cy = ant_base_y - 0.5 * mast_len * math.sin(ang)
    mast_cz = ant_base_z + 0.165 + 0.5 * mast_len * math.cos(ang)
    add_cylinder("Chollima_AntennaMast", 0.032, mast_len, (0.0, mast_cy, mast_cz), col, ext_dark, segs=18, rot=(ang, 0, 0), radius2=0.017)
    tip_y = ant_base_y - (mast_len + 0.04) * math.sin(ang)
    tip_z = ant_base_z + 0.165 + (mast_len + 0.04) * math.cos(ang)
    add_cylinder("Chollima_TailRadarCollar", 0.036, 0.045, (0.0, tip_y + 0.02 * math.sin(ang), tip_z - 0.02 * math.cos(ang)),
                 col, mats["trim_gold"], segs=18, rot=(ang, 0, 0))
    add_torus_ring("Chollima_TailRadarDishRing", 0.088, 0.014, (0.0, tip_y, tip_z),
                   col, ext_dark, segs=24, minor_segs=8, rot=(ang, 0, 0))
    add_uv_sphere("Chollima_TailRadarGlobe", 0.062, (0.0, tip_y, tip_z), col, mats["glow_radar_strobe"], segs=18, rings=12)

    # 5. Roof Navigation & Protected Strobe Beacon Lights
    add_beveled_box("Chollima_BeaconBase", (0.14, 0.14, 0.04), (0.0, -4.45, 2.74), col, ext_dark, bevel_width=0.01)
    add_torus_ring("Chollima_BeaconCage", 0.068, 0.009, (0.0, -4.45, 2.79), col, ext_dark, segs=20, minor_segs=6)
    add_uv_sphere("Chollima_RearBeacon", 0.055, (0.0, -4.45, 2.79), col, mats["glow_red"], segs=14, rings=10)
    for sx, mat_k in [(-1.26, "glow_red"), (1.26, "glow_green")]:
        add_beveled_box(f"Chollima_RoofNavHousing_{sx:.2f}", (0.06, 0.15, 0.05), (sx, 2.38, 2.94), col, ext_dark, bevel_width=0.01)
        add_beveled_box(f"Chollima_RoofNavLight_{sx:.2f}", (0.05, 0.11, 0.032), (sx * 1.02, 2.38, 2.94), col, mats[mat_k], bevel_width=0.008)


def main():
    clear_scene()
    mats = create_materials()
    build_part1_hull(mats)
    build_part2_propulsion_roof(mats)
    scene, cam = setup_render()

    def render_p2(loc, target, out_name, lens=36):
        cam.data.lens = lens
        cam.location = Vector(loc)
        cam.rotation_euler = (Vector(target) - cam.location).to_track_quat('-Z', 'Y').to_euler()
        scene.render.filepath = os.path.join(PREVIEW_DIR, out_name)
        bpy.ops.render.render(write_still=True)

    render_p2((-8.4, -7.8, 3.3), (0.0, -0.5, 1.5), "p2_01_full_rear34.png", lens=36)
    render_p2((6.6, -2.0, 2.0), (2.7, -3.1, 1.15), "p2_02_thruster_pod_closeup.png", lens=40)
    render_p2((2.8, -5.8, 4.8), (0.0, -1.6, 3.2), "p2_03_roof_antenna_closeup.png", lens=38)
    render_p2((8.2, 7.6, 3.1), (0.0, 0.2, 1.5), "p2_04_full_front34.png", lens=38)
    print("PART2_BUILD_OK")


if __name__ == "__main__":
    main()
