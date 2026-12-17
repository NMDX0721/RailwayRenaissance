"""
Part 7: 第二代可飞行民用沙梭「沙燕号」（2066 / WF_SandShuttle_Swallow.fbx）
造型定位：2066 复古流线型民用并列双座飞行轿跑 / 浮空快艇（彻底去战机化）。

Coordinate frame: +Y Forward, +Z Up, +X Right.
Industrial logic: Closed-loop fluidized silica-bed arc reactors (NO aviation fan blades,
no sand exhaust; dorsal semi-exposed silica tank + fill hatch + copper feed pipes + ventral slag hatch).
Material keys match Assets/Scripts/World/CorridorSandCraftTraffic.cs.
"""

import math
import os
import bpy
import bmesh
from mathutils import Vector

PROJECT_ROOT = r"D:\Unity Project\RailwayRenaissance"
FBX_OUT = os.path.join(PROJECT_ROOT, "Assets", "Resources", "Models", "World", "WF_SandShuttle_Swallow.fbx")
QA_DIR = r"C:\Users\Oe_Lee\.gemini\antigravity\brain\7ceaf691-8463-46c6-9bc6-6809dfe206be\sand_swallow_part7"

# Lower hull / coupe body profile: (y, center_z, rx, rz_top, rz_bot)
# Length ~5.8 m (-2.90..+2.90), body width ~1.88 m (rx_max = 0.94)
BODY_STATIONS = [
    (-2.90,  0.10, 0.24, 0.16, 0.14),
    (-2.45,  0.08, 0.56, 0.28, 0.24),
    (-1.85,  0.04, 0.78, 0.34, 0.30),
    (-1.10,  0.02, 0.88, 0.36, 0.34),
    (-0.20,  0.00, 0.94, 0.26, 0.36),
    ( 0.70,  0.00, 0.94, 0.26, 0.36),
    ( 1.45, -0.02, 0.88, 0.28, 0.34),
    ( 2.10, -0.05, 0.76, 0.26, 0.30),
    ( 2.60, -0.08, 0.56, 0.20, 0.24),
    ( 2.88, -0.10, 0.28, 0.12, 0.14),
]


def sample_body(y_query):
    st = BODY_STATIONS
    if y_query <= st[0][0]:
        return st[0][1], st[0][2], st[0][3], st[0][4]
    if y_query >= st[-1][0]:
        return st[-1][1], st[-1][2], st[-1][3], st[-1][4]
    for i in range(len(st) - 1):
        y0, y1 = st[i][0], st[i + 1][0]
        if y0 <= y_query <= y1:
            t = (y_query - y0) / max(1e-6, y1 - y0)
            return (
                st[i][1] + (st[i + 1][1] - st[i][1]) * t,
                st[i][2] + (st[i + 1][2] - st[i][2]) * t,
                st[i][3] + (st[i + 1][3] - st[i][3]) * t,
                st[i][4] + (st[i + 1][4] - st[i][4]) * t,
            )
    return st[-1][1], st[-1][2], st[-1][3], st[-1][4]


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = 'METRIC'
    scene.unit_settings.scale_length = 1.0
    return scene


def make_mat(name, base_col, metallic=0.2, roughness=0.45, emission=None, emission_strength=0.0, alpha=1.0, ior=1.45, coat=0.0):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Base Color"].default_value = (*base_col, 1.0)
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Alpha"].default_value = alpha
    bsdf.inputs["IOR"].default_value = ior
    if coat > 0.0 and "Coat Weight" in bsdf.inputs:
        bsdf.inputs["Coat Weight"].default_value = coat
        bsdf.inputs["Coat Roughness"].default_value = 0.02
    if emission is not None and emission_strength > 0.0:
        bsdf.inputs["Emission Color"].default_value = (*emission, 1.0)
        bsdf.inputs["Emission Strength"].default_value = emission_strength
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat


def build_materials():
    return {
        "hull": make_mat("hull_primary", (0.90, 0.90, 0.87), metallic=0.22, roughness=0.36),
        "dark": make_mat("ext_dark_metal", (0.14, 0.16, 0.19), metallic=0.58, roughness=0.42),
        "steel": make_mat("steel_bright", (0.72, 0.76, 0.82), metallic=0.85, roughness=0.22),
        "red": make_mat("trim_red", (0.78, 0.16, 0.14), metallic=0.22, roughness=0.36),
        "gold": make_mat("trim_gold", (0.82, 0.64, 0.24), metallic=0.55, roughness=0.32),
        "copper": make_mat("copper_pipe", (0.74, 0.44, 0.25), metallic=0.88, roughness=0.26),
        "rubber": make_mat("rubber_seal", (0.08, 0.08, 0.09), metallic=0.0, roughness=0.72),
        "leather": make_mat("dash_leather", (0.18, 0.13, 0.10), metallic=0.04, roughness=0.58),
        "dash_olive": make_mat("dash_olive", (0.17, 0.20, 0.17), metallic=0.24, roughness=0.48),
        "seat_olive": make_mat("seat_olive", (0.30, 0.37, 0.23), metallic=0.04, roughness=0.62),
        "wood": make_mat("wood_warm", (0.46, 0.28, 0.14), metallic=0.04, roughness=0.45),
        "glass": make_mat("glass_canopy", (0.14, 0.28, 0.38), metallic=0.05, roughness=0.02, alpha=0.22, ior=1.48, coat=1.0),
        "sand_amber": make_mat("glow_sand_amber", (1.0, 0.68, 0.18), metallic=0.0, roughness=0.25,
                               emission=(1.0, 0.60, 0.12), emission_strength=4.8),
        "cabin_warm": make_mat("glow_cabin_warm", (1.0, 0.85, 0.56), metallic=0.0, roughness=0.25,
                               emission=(1.0, 0.82, 0.48), emission_strength=3.2),
        "headlight": make_mat("glow_headlight", (1.0, 0.96, 0.82), metallic=0.0, roughness=0.15,
                              emission=(1.0, 0.94, 0.74), emission_strength=6.8),
        "thruster": make_mat("glow_thruster", (0.36, 0.86, 1.0), metallic=0.0, roughness=0.15,
                             emission=(0.28, 0.80, 1.0), emission_strength=7.0),
        "strobe": make_mat("glow_radar_strobe", (1.0, 0.42, 0.16), metallic=0.0, roughness=0.2,
                           emission=(1.0, 0.36, 0.12), emission_strength=5.2),
        "nav_red": make_mat("glow_nav_red", (1.0, 0.18, 0.14), metallic=0.0, roughness=0.2,
                            emission=(1.0, 0.14, 0.10), emission_strength=4.8),
        "nav_green": make_mat("glow_nav_green", (0.18, 0.96, 0.40), metallic=0.0, roughness=0.2,
                              emission=(0.14, 1.0, 0.34), emission_strength=4.8),
    }


def link_obj(name, mesh, mat, loc=(0, 0, 0), rot=(0, 0, 0)):
    obj = bpy.data.objects.new(name, mesh)
    obj.location = loc
    obj.rotation_euler = rot
    if mat is not None:
        obj.data.materials.append(mat)
    bpy.context.collection.objects.link(obj)
    return obj


def add_box(name, size, loc, mat, bevel=0.0, seg=2, rot=(0, 0, 0)):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=size, verts=bm.verts)
    if bevel > 0.0:
        bmesh.ops.bevel(bm, geom=bm.edges[:], offset=bevel, segments=seg, affect='EDGES', clamp_overlap=True)
    for f in bm.faces:
        f.smooth = True
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    return link_obj(name, mesh, mat, loc, rot)


def add_cyl(name, r1, r2, depth, seg, loc, mat, rot=(0, 0, 0), smooth=True):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=seg, radius1=r1, radius2=r2, depth=depth)
    for f in bm.faces:
        f.smooth = smooth
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    return link_obj(name, mesh, mat, loc, rot)


def add_loft(name, stations, segs, mat, cx=0.0, cap_ends=True, smooth=True):
    bm = bmesh.new()
    rings = []
    for (y, cz, rx, rz_top, rz_bot) in stations:
        ring = []
        for s in range(segs):
            ang = 2.0 * math.pi * s / segs
            ca, sa = math.cos(ang), math.sin(ang)
            rz = rz_top if sa >= 0.0 else rz_bot
            ring.append(bm.verts.new((cx + rx * ca, y, cz + rz * sa)))
        rings.append(ring)
    for i in range(len(rings) - 1):
        r0, r1 = rings[i], rings[i + 1]
        for s in range(segs):
            sn = (s + 1) % segs
            bm.faces.new((r0[s], r0[sn], r1[sn], r1[s]))
    if cap_ends and len(rings) >= 2:
        c0 = bm.verts.new((cx, stations[0][0], stations[0][1]))
        c1 = bm.verts.new((cx, stations[-1][0], stations[-1][1]))
        for s in range(segs):
            sn = (s + 1) % segs
            bm.faces.new((c0, rings[0][sn], rings[0][s]))
            bm.faces.new((c1, rings[-1][s], rings[-1][sn]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    for f in bm.faces:
        f.smooth = smooth
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    return link_obj(name, mesh, mat)


def add_pipe(name, points, radius, segs, mat):
    bm = bmesh.new()
    pts = [Vector(p) for p in points]
    rings = []
    for i, p in enumerate(pts):
        if i == 0:
            tangent = (pts[1] - pts[0]).normalized()
        elif i == len(pts) - 1:
            tangent = (pts[-1] - pts[-2]).normalized()
        else:
            tangent = (pts[i + 1] - pts[i - 1]).normalized()
        up = Vector((0, 0, 1)) if abs(tangent.z) < 0.9 else Vector((1, 0, 0))
        binorm = tangent.cross(up).normalized()
        norm = binorm.cross(tangent).normalized()
        ring = []
        for s in range(segs):
            ang = 2.0 * math.pi * s / segs
            offset = (binorm * math.cos(ang) + norm * math.sin(ang)) * radius
            ring.append(bm.verts.new(p + offset))
        rings.append(ring)
    for i in range(len(rings) - 1):
        r0, r1 = rings[i], rings[i + 1]
        for s in range(segs):
            sn = (s + 1) % segs
            bm.faces.new((r0[s], r0[sn], r1[sn], r1[s]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    for f in bm.faces:
        f.smooth = True
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    return link_obj(name, mesh, mat)


def add_capsule_tank_x(name, x_half, radius, cy, cz, segs, mat):
    """Build a pressurized capsule-ended horizontal tank along the X axis."""
    bm = bmesh.new()
    x_stations = [
        (-x_half - radius * 0.65, radius * 0.35),
        (-x_half - radius * 0.35, radius * 0.78),
        (-x_half,                 radius),
        ( x_half,                 radius),
        ( x_half + radius * 0.35, radius * 0.78),
        ( x_half + radius * 0.65, radius * 0.35),
    ]
    rings = []
    for (xp, rp) in x_stations:
        ring = []
        for s in range(segs):
            ang = 2.0 * math.pi * s / segs
            ring.append(bm.verts.new((xp, cy + rp * math.cos(ang), cz + rp * math.sin(ang))))
        rings.append(ring)
    for i in range(len(rings) - 1):
        r0, r1 = rings[i], rings[i + 1]
        for s in range(segs):
            sn = (s + 1) % segs
            bm.faces.new((r0[s], r1[s], r1[sn], r0[sn]))
    c0 = bm.verts.new((-x_half - radius * 0.72, cy, cz))
    c1 = bm.verts.new(( x_half + radius * 0.72, cy, cz))
    for s in range(segs):
        sn = (s + 1) % segs
        bm.faces.new((c0, rings[0][sn], rings[0][s]))
        bm.faces.new((c1, rings[-1][s], rings[-1][sn]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    for f in bm.faces:
        f.smooth = True
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    return link_obj(name, mesh, mat)


def build_coupe_body(mats):
    # Main rounded coupe hull
    add_loft("Swallow_CoupeBody", BODY_STATIONS, 40, mats["hull"], cap_ends=True)

    # Ventral dark skid-keel & silica-slag discharge hatches
    keel_st = [
        (-2.10, -0.24, 0.42, 0.05, 0.05),
        (-0.80, -0.34, 0.62, 0.06, 0.05),
        ( 0.80, -0.34, 0.62, 0.06, 0.05),
        ( 2.15, -0.25, 0.44, 0.05, 0.05),
    ]
    add_loft("Swallow_VentralKeel", keel_st, 20, mats["dark"])
    for idx, hy in enumerate((-0.75, 0.15)):
        add_box(f"Swallow_SlagHatch_{idx}", (0.48, 0.46, 0.045), (0.0, hy, -0.39), mats["steel"], bevel=0.008)

    # Conformal crimson + chrome beltline trim (car-like waist molding)
    for side in (-1, 1):
        pts_red, pts_chr = [], []
        for y in (-2.35, -1.70, -0.95, -0.15, 0.65, 1.35, 2.00, 2.50):
            cz, rx, _, _ = sample_body(y)
            pts_red.append((side * (rx * 0.99 + 0.006), y, cz + 0.03))
            pts_chr.append((side * (rx * 0.98 + 0.006), y, cz - 0.04))
        add_pipe(f"Swallow_WaistRed_{side}", pts_red, 0.018, 8, mats["red"])
        add_pipe(f"Swallow_WaistChrome_{side}", pts_chr, 0.012, 8, mats["steel"])

    # Retro rounded nose grille, front bumper & twin round headlights (flush with coupe nose)
    add_box("Swallow_FrontBumper", (0.98, 0.12, 0.08), (0.0, 2.74, -0.17), mats["steel"], bevel=0.03)
    for side in (-1, 1):
        add_box(f"Swallow_BumperMount_{side}", (0.08, 0.16, 0.05), (side * 0.32, 2.66, -0.17), mats["dark"], bevel=0.01)
    add_box("Swallow_FrontGrille", (0.56, 0.10, 0.13), (0.0, 2.74, -0.07), mats["dark"], bevel=0.02)
    for gi in range(4):
        add_box(f"Swallow_GrilleBar_{gi}", (0.50, 0.03, 0.012), (0.0, 2.785, -0.115 + gi * 0.030), mats["steel"], bevel=0.003)
    for side in (-1, 1):
        add_cyl(f"Swallow_HeadlightRing_{side}", 0.088, 0.088, 0.10, 20,
                (side * 0.44, 2.68, -0.03), mats["steel"], rot=(math.pi * 0.5, 0, 0))
        add_cyl(f"Swallow_HeadlightLens_{side}", 0.068, 0.068, 0.05, 20,
                (side * 0.44, 2.71, -0.03), mats["headlight"], rot=(math.pi * 0.5, 0, 0))

    # Rear pressurized capsule silica-sand tank with twin mounting straps, framed sight gauge & brass flanges
    ty, tz, tr = -1.42, 0.44, 0.21
    add_capsule_tank_x("Swallow_SilicaTank", 0.38, tr, ty, tz, 28, mats["steel"])
    for side in (-1, 1):
        # Conformal mounting strap & deck feet
        add_cyl(f"Swallow_TankStrap_{side}", tr + 0.015, tr + 0.015, 0.045, 28,
                (side * 0.24, ty, tz), mats["dark"], rot=(0, math.pi * 0.5, 0))
        add_box(f"Swallow_TankFoot_{side}", (0.06, 0.34, 0.14), (side * 0.24, ty, 0.28), mats["dark"], bevel=0.01)
        # Brass end-cap flange connecting feed pipe
        add_cyl(f"Swallow_TankFlange_{side}", 0.055, 0.055, 0.06, 6,
                (side * 0.53, ty, tz), mats["copper"], rot=(0, math.pi * 0.5, 0), smooth=False)
    # Framed silica sight gauge with 3 guard bars on rear-facing & side-visible upper face
    add_box("Swallow_TankSightFrame", (0.38, 0.07, 0.11), (0.0, ty + 0.18, tz + 0.08), mats["dark"], bevel=0.01, rot=(0.45, 0, 0))
    add_box("Swallow_TankSight", (0.33, 0.04, 0.07), (0.0, ty + 0.195, tz + 0.085), mats["sand_amber"], bevel=0.005, rot=(0.45, 0, 0))
    for gx in (-0.09, 0.0, 0.09):
        add_box(f"Swallow_TankSightBar_{gx}", (0.016, 0.05, 0.10), (gx, ty + 0.20, tz + 0.085), mats["steel"], bevel=0.003, rot=(0.45, 0, 0))
    # Bolted brass dorsal fill cap
    add_cyl("Swallow_SandFillNeck", 0.09, 0.10, 0.05, 18, (0.0, ty, tz + tr + 0.015), mats["dark"])
    add_cyl("Swallow_SandFillCap", 0.11, 0.11, 0.04, 18, (0.0, ty, tz + tr + 0.05), mats["copper"])

    # Wide civilian landing skids & flush chrome door handles (moved to actual door zone y = +0.46)
    for side in (-1, 1):
        add_box(f"Swallow_Skid_{side}", (0.14, 1.85, 0.045), (side * 0.56, 0.15, -0.54), mats["dark"], bevel=0.012)
        add_cyl(f"Swallow_SkidStrutF_{side}", 0.025, 0.025, 0.24, 10, (side * 0.54, 0.80, -0.42), mats["steel"], rot=(0.2, 0, 0))
        add_cyl(f"Swallow_SkidStrutR_{side}", 0.025, 0.025, 0.24, 10, (side * 0.54, -0.55, -0.42), mats["steel"], rot=(-0.2, 0, 0))
        add_box(f"Swallow_DoorHandleBase_{side}", (0.02, 0.18, 0.042), (side * 0.925, 0.46, 0.12), mats["dark"], bevel=0.006)
        add_box(f"Swallow_DoorHandle_{side}", (0.036, 0.14, 0.024), (side * 0.94, 0.46, 0.12), mats["steel"], bevel=0.007)


def add_curved_glass_panel(name, grid_pts, mat):
    """Build a crisp automotive glass panel from a 2D grid of 3D points (rows x cols)."""
    bm = bmesh.new()
    vgrid = [[bm.verts.new(p) for p in row] for row in grid_pts]
    rows, cols = len(vgrid), len(vgrid[0])
    for r in range(rows - 1):
        for c in range(cols - 1):
            bm.faces.new((vgrid[r][c], vgrid[r][c + 1], vgrid[r + 1][c + 1], vgrid[r + 1][c]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    for f in bm.faces:
        f.smooth = True
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    return link_obj(name, mesh, mat)


def build_hardtop_cabin(mats):
    # Side-by-side 2-seat panoramic hardtop coupe cabin (flush automotive glass + rubber seals)
    # 1) Curved panoramic front windshield (flush between A-pillars and roof front edge)
    ws_grid = [
        [(-0.67, 1.47, 0.22), (-0.34, 1.53, 0.23), (0.0, 1.55, 0.23), (0.34, 1.53, 0.23), (0.67, 1.47, 0.22)],
        [(-0.58, 1.24, 0.52), (-0.29, 1.29, 0.53), (0.0, 1.31, 0.53), (0.29, 1.29, 0.53), (0.58, 1.24, 0.52)],
        [(-0.50, 0.98, 0.80), (-0.25, 1.02, 0.82), (0.0, 1.03, 0.82), (0.25, 1.02, 0.82), (0.50, 0.98, 0.80)],
    ]
    add_curved_glass_panel("Swallow_Windshield", ws_grid, mats["glass"])

    # Rear window flush between C-pillars
    rw_grid = [
        [(-0.67, -0.82, 0.24), (0.0, -0.86, 0.25), (0.67, -0.82, 0.24)],
        [(-0.50, -0.78, 0.80), (0.0, -0.80, 0.81), (0.50, -0.78, 0.80)],
    ]
    add_curved_glass_panel("Swallow_RearWindow", rw_grid, mats["glass"])

    # Left & Right flush side windows (slightly convex automotive curvature)
    for side in (-1, 1):
        sw_grid = [
            [(side * 0.67, -0.82, 0.24), (side * 0.72, 0.32, 0.23), (side * 0.67, 1.47, 0.22)],
            [(side * 0.60, -0.80, 0.52), (side * 0.64, 0.20, 0.53), (side * 0.58, 1.24, 0.52)],
            [(side * 0.50, -0.78, 0.80), (side * 0.53, 0.10, 0.82), (side * 0.50, 0.98, 0.80)],
        ]
        add_curved_glass_panel(f"Swallow_SideWindow_{side}", sw_grid, mats["glass"])

    # 2) Solid pearl-white coupe hardtop roof cap + slim chrome roof rails & drip molding
    roof_st = [
        (-0.84, 0.80, 0.50, 0.08, 0.03),
        (-0.30, 0.84, 0.55, 0.10, 0.03),
        ( 0.45, 0.84, 0.55, 0.10, 0.03),
        ( 1.04, 0.80, 0.51, 0.07, 0.03),
    ]
    add_loft("Swallow_HardtopRoof", roof_st, 24, mats["hull"], cap_ends=True)
    # Rubber windshield cowl seal & twin wipers
    add_pipe("Swallow_CowlSeal",
             [(-0.67, 1.47, 0.22), (0.0, 1.55, 0.23), (0.67, 1.47, 0.22)], 0.018, 8, mats["rubber"])
    add_pipe("Swallow_RoofFrontSeal",
             [(-0.50, 0.98, 0.80), (0.0, 1.03, 0.82), (0.50, 0.98, 0.80)], 0.016, 8, mats["rubber"])
    for wx in (-0.32, 0.14):
        add_pipe(f"Swallow_Wiper_{wx}", [(wx, 1.51, 0.24), (wx + 0.26, 1.40, 0.36)], 0.008, 6, mats["dark"])

    # Interior rear-view mirror tucked cleanly under hardtop ceiling (zero roof penetration)
    add_box("Swallow_InteriorMirror", (0.15, 0.028, 0.045), (0.0, 0.92, 0.72), mats["dark"], bevel=0.008)
    add_cyl("Swallow_InteriorMirrorStem", 0.007, 0.007, 0.045, 8, (0.0, 0.94, 0.755), mats["steel"])

    for side in (-1, 1):
        add_pipe(f"Swallow_RoofRail_{side}",
                 [(side * 0.40, -0.76, 0.84), (side * 0.44, -0.35, 0.93), (side * 0.44, 0.45, 0.93), (side * 0.40, 0.82, 0.84)],
                 0.013, 8, mats["steel"])
        # Flush window sill rubber strip
        add_pipe(f"Swallow_SillSeal_{side}",
                 [(side * 0.67, -0.82, 0.24), (side * 0.72, 0.32, 0.23), (side * 0.67, 1.47, 0.22)],
                 0.016, 8, mats["rubber"])
        # Coupe A-pillar / B-pillar / C-pillar terminating cleanly under roof rim (no poking corners)
        add_pipe(f"Swallow_APillar_{side}",
                 [(side * 0.67, 1.47, 0.22), (side * 0.48, 0.98, 0.78)],
                 0.021, 8, mats["dark"])
        add_pipe(f"Swallow_BPillar_{side}",
                 [(side * 0.71, -0.18, 0.23), (side * 0.51, -0.18, 0.79)],
                 0.016, 8, mats["dark"])
        add_pipe(f"Swallow_CPillar_{side}",
                 [(side * 0.67, -0.82, 0.24), (side * 0.48, -0.78, 0.78)],
                 0.023, 8, mats["dark"])
        add_box(f"Swallow_MirrorArm_{side}", (0.14, 0.03, 0.03), (side * 0.80, 1.18, 0.32), mats["steel"], bevel=0.005)
        add_box(f"Swallow_MirrorHead_{side}", (0.07, 0.12, 0.08), (side * 0.90, 1.16, 0.34), mats["hull"], bevel=0.02)

    # 3) Side-by-side 2-seat civilian car interior + center console throttle
    add_box("Swallow_CabinFloor", (1.32, 2.05, 0.04), (0.0, 0.35, 0.25), mats["dash_olive"], bevel=0.01)
    add_box("Swallow_CenterConsole", (0.18, 1.25, 0.12), (0.0, 0.28, 0.31), mats["leather"], bevel=0.02)
    add_cyl("Swallow_ThrottleLever", 0.014, 0.014, 0.16, 10, (0.0, 0.38, 0.42), mats["steel"], rot=(0.25, 0, 0))
    add_box("Swallow_ThrottleGrip", (0.07, 0.04, 0.03), (0.0, 0.36, 0.49), mats["red"], bevel=0.008)
    for side in (-1, 1):
        sx = side * 0.34
        add_box(f"Swallow_SeatBase_{side}", (0.42, 0.44, 0.10), (sx, 0.12, 0.32), mats["seat_olive"], bevel=0.025)
        add_box(f"Swallow_SeatBack_{side}", (0.40, 0.10, 0.44), (sx, -0.08, 0.54), mats["seat_olive"], bevel=0.025, rot=(-0.16, 0, 0))
        # Side bolsters
        for bs in (-1, 1):
            add_box(f"Swallow_SeatBolster_{side}_{bs}", (0.06, 0.12, 0.36), (sx + bs * 0.19, -0.05, 0.52),
                    mats["seat_olive"], bevel=0.018, rot=(-0.16, 0, 0))
        add_box(f"Swallow_Headrest_{side}", (0.22, 0.08, 0.13), (sx, -0.13, 0.76), mats["leather"], bevel=0.02)
    # Sleek lower automotive dashboard + wood inlay + twin lit instrument clusters + steering wheel
    add_box("Swallow_DashMain", (1.24, 0.28, 0.16), (0.0, 0.95, 0.36), mats["leather"], bevel=0.03, rot=(0.15, 0, 0))
    add_box("Swallow_DashWood", (1.16, 0.04, 0.06), (0.0, 0.80, 0.39), mats["wood"], bevel=0.008)
    for sx in (-0.34, 0.0):
        add_box(f"Swallow_GaugeCluster_{sx}", (0.26, 0.03, 0.08), (sx, 0.78, 0.41), mats["cabin_warm"], bevel=0.005)
    add_cyl("Swallow_SteerCol", 0.020, 0.020, 0.24, 12, (-0.34, 0.68, 0.41), mats["dark"], rot=(1.15, 0, 0))
    add_cyl("Swallow_SteerWheel", 0.135, 0.135, 0.024, 20, (-0.34, 0.56, 0.46), mats["wood"], rot=(1.15, 0, 0))
    # Cabin dome light
    add_box("Swallow_DomeLight", (0.22, 0.12, 0.03), (0.0, 0.15, 0.82), mats["cabin_warm"], bevel=0.006)


def add_swept_stub_wing(name, side, stations, mat):
    bm = bmesh.new()
    rings = []
    segs = 16
    for (x, yc, zc, chord, thick) in stations:
        ring = []
        for s in range(segs):
            ang = 2.0 * math.pi * s / segs
            dy = math.cos(ang) * (chord * 0.5)
            dz = math.sin(ang) * (thick * 0.5)
            ring.append(bm.verts.new((side * x, yc + dy, zc + dz)))
        rings.append(ring)
    for i in range(len(rings) - 1):
        r0, r1 = rings[i], rings[i + 1]
        for s in range(segs):
            sn = (s + 1) % segs
            if side > 0:
                bm.faces.new((r0[s], r1[s], r1[sn], r0[sn]))
            else:
                bm.faces.new((r0[s], r0[sn], r1[sn], r1[s]))
    tip_c = bm.verts.new((side * stations[-1][0], stations[-1][1], stations[-1][2]))
    for s in range(segs):
        sn = (s + 1) % segs
        if side > 0:
            bm.faces.new((tip_c, rings[-1][s], rings[-1][sn]))
        else:
            bm.faces.new((tip_c, rings[-1][sn], rings[-1][s]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    for f in bm.faces:
        f.smooth = True
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    return link_obj(name, mesh, mat)


def build_stub_wings_and_tip_pods(mats):
    # Compact lateral stub wings (~3.9 m total span) with smooth root fillet & integrated tip pods
    for side in (-1, 1):
        wing_st = [
            (0.70, -0.30, -0.02, 1.62, 0.28),
            (0.92, -0.36, -0.01, 1.38, 0.22),
            (1.30, -0.46,  0.00, 1.18, 0.18),
            (1.68, -0.56,  0.02, 0.96, 0.15),
        ]
        add_swept_stub_wing(f"Swallow_StubWing_{side}", side, wing_st, mats["hull"])

        # Integrated wingtip closed-loop fluidized silica-bed reactor pod (NO pylons, NO fan blades)
        px, py, pz = side * 1.88, -0.58, 0.02
        pod_st = [
            (py - 0.88, pz, 0.17, 0.17, 0.17),
            (py - 0.62, pz, 0.27, 0.26, 0.26),
            (py - 0.15, pz, 0.30, 0.29, 0.28),
            (py + 0.35, pz, 0.29, 0.28, 0.27),
            (py + 0.74, pz, 0.22, 0.21, 0.21),
            (py + 0.94, pz, 0.10, 0.10, 0.10),
        ]
        add_loft(f"Swallow_TipPod_{side}", pod_st, 26, mats["hull"], cx=px)

        # Conformal pod collar rings matched to exact local radius
        for ridx, (ry, rr) in enumerate([(py - 0.45, 0.288), (py + 0.05, 0.306), (py + 0.44, 0.286)]):
            add_cyl(f"Swallow_PodRing_{side}_{ridx}", rr, rr, 0.044, 24,
                    (px, ry, pz), mats["dark"], rot=(math.pi * 0.5, 0, 0))

        # Integrated nav light on leading shoulder of pod
        nav_mat = mats["nav_red"] if side < 0 else mats["nav_green"]
        add_cyl(f"Swallow_NavLight_{side}", 0.036, 0.028, 0.08, 12,
                (px + side * 0.20, py + 0.72, pz + 0.10), nav_mat, rot=(math.pi * 0.5, 0, 0))

        # Outboard 4-pane warm amber silica-bed sight window + steel guard bars
        wx_out = px + side * 0.285
        add_box(f"Swallow_SilicaFrame_{side}", (0.04, 0.62, 0.17), (wx_out, py - 0.05, pz), mats["dark"], bevel=0.01)
        add_box(f"Swallow_SilicaGlow_{side}", (0.03, 0.54, 0.12), (wx_out + side * 0.012, py - 0.05, pz), mats["sand_amber"])
        for bi in range(4):
            by = py - 0.26 + bi * 0.135
            add_box(f"Swallow_SilicaBar_{side}_{bi}", (0.025, 0.018, 0.15), (wx_out + side * 0.024, by, pz), mats["steel"], bevel=0.003)

        # Exposed copper sand-feed pipe from rear silica tank flange to tip pod
        pipe_pts = [
            (side * 0.53, -1.42, 0.44),
            (side * 0.88, -1.05, 0.18),
            (side * 1.32, -0.72, 0.08),
            (px,          -0.60, pz + 0.24),
        ]
        add_pipe(f"Swallow_FeedPipe_{side}", pipe_pts, 0.022, 10, mats["copper"])

        # Rear bell magnetic-confinement ion nozzle + twin copper coils + 6 cooling fins
        nz_y = py - 0.94
        add_cyl(f"Swallow_NozzleThroat_{side}", 0.17, 0.14, 0.16, 20, (px, nz_y, pz), mats["dark"], rot=(math.pi * 0.5, 0, 0))
        add_cyl(f"Swallow_NozzleBell_{side}", 0.21, 0.15, 0.22, 20, (px, nz_y - 0.16, pz), mats["steel"], rot=(math.pi * 0.5, 0, 0))
        add_cyl(f"Swallow_NozzleCore_{side}", 0.16, 0.10, 0.14, 18, (px, nz_y - 0.22, pz), mats["thruster"], rot=(math.pi * 0.5, 0, 0))
        for ci, cy in enumerate((nz_y - 0.06, nz_y - 0.15)):
            add_cyl(f"Swallow_CopperCoil_{side}_{ci}", 0.195, 0.195, 0.028, 22, (px, cy, pz), mats["copper"], rot=(math.pi * 0.5, 0, 0))
        for fi in range(6):
            ang = 2.0 * math.pi * fi / 6.0
            add_box(f"Swallow_NozzleFin_{side}_{fi}", (0.022, 0.20, 0.06),
                    (px + 0.20 * math.cos(ang), nz_y - 0.10, pz + 0.20 * math.sin(ang)),
                    mats["dark"], bevel=0.004, rot=(0, ang, 0))


def build_swallow_tail(mats):
    # Graceful horizontal forked swallow-tail stabilizers tucked cleanly into tail cone
    for side in (-1, 1):
        fork_st = [
            (0.14, -2.35, 0.10, 0.72, 0.08),
            (0.82, -2.72, 0.14, 0.52, 0.06),
            (1.36, -3.12, 0.18, 0.22, 0.04),
        ]
        add_swept_stub_wing(f"Swallow_ForkTail_{side}", side, fork_st, mats["hull"])
        tip_st = [
            (1.18, -2.98, 0.165, 0.32, 0.052),
            (1.42, -3.16, 0.185, 0.18, 0.042),
        ]
        add_swept_stub_wing(f"Swallow_ForkTip_{side}", side, tip_st, mats["red"])

    # Retro wide red taillight bar + dorsal strobe beacon
    add_box("Swallow_TailLight", (0.58, 0.06, 0.06), (0.0, -2.86, 0.10), mats["red"], bevel=0.01)
    add_cyl("Swallow_TailStrobeBase", 0.065, 0.08, 0.07, 16, (0.0, -2.55, 0.27), mats["dark"])
    add_cyl("Swallow_TailStrobe", 0.050, 0.050, 0.09, 16, (0.0, -2.55, 0.34), mats["strobe"])


def generate_box_uvs():
    for obj in bpy.data.objects:
        if obj.type != 'MESH':
            continue
        mesh = obj.data
        if not mesh.uv_layers:
            mesh.uv_layers.new(name="UVMap")
        uv_layer = mesh.uv_layers.active.data
        verts = mesh.vertices
        mw = obj.matrix_world
        for poly in mesh.polygons:
            n = (mw.to_3x3() @ poly.normal).normalized()
            ax, ay, az = abs(n.x), abs(n.y), abs(n.z)
            for li in poly.loop_indices:
                v_world = mw @ verts[mesh.loops[li].vertex_index].co
                if ax >= ay and ax >= az:
                    u, v = v_world.y, v_world.z
                elif ay >= ax and ay >= az:
                    u, v = v_world.x, v_world.z
                else:
                    u, v = v_world.x, v_world.y
                uv_layer[li].uv = (u * 0.65, v * 0.65)


def export_fbx():
    os.makedirs(os.path.dirname(FBX_OUT), exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=FBX_OUT,
        use_selection=False,
        object_types={'MESH'},
        apply_scale_options='FBX_SCALE_UNITS',
        bake_space_transform=False,
        mesh_smooth_type='FACE',
        add_leaf_bones=False,
    )
    meshes = [o for o in bpy.data.objects if o.type == 'MESH']
    tris = sum(sum(max(1, len(p.vertices) - 2) for p in o.data.polygons) for o in meshes)
    print(f"SWALLOW_FBX_EXPORT_OK meshes={len(meshes)} tris={tris} path={FBX_OUT}", flush=True)


def render_qa_shots(scene):
    os.makedirs(QA_DIR, exist_ok=True)
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    scene.cycles.samples = 28
    scene.cycles.use_denoising = True
    scene.cycles.max_bounces = 2
    scene.render.resolution_x = 1280
    scene.render.resolution_y = 720
    scene.render.image_settings.file_format = 'PNG'

    world = bpy.data.worlds.new("QAWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")

    sun_data = bpy.data.lights.new("QASun", type='SUN')
    sun = bpy.data.objects.new("QASun", sun_data)
    bpy.context.collection.objects.link(sun)

    cam_data = bpy.data.cameras.new("QACam")
    cam_data.lens = 38.0
    cam = bpy.data.objects.new("QACam", cam_data)
    bpy.context.collection.objects.link(cam)
    scene.camera = cam

    def look_at(pos, target):
        cam.location = Vector(pos)
        cam.rotation_euler = (Vector(target) - cam.location).to_track_quat('-Z', 'Y').to_euler()

    shots = [
        ("s01_front34.png", (4.8, 5.2, 2.2), (0.0, -0.05, 0.18), (0.62, 0.74, 0.90), 0.95, 3.2, (0.65, 0.35, -0.8)),
        ("s02_rear34.png", (-4.8, -5.4, 2.2), (0.0, -0.25, 0.18), (0.62, 0.74, 0.90), 0.95, 3.2, (0.65, 0.35, -0.8)),
        ("s03_pod_closeup.png", (3.6, -0.1, 0.42), (1.88, -0.62, 0.02), (0.58, 0.70, 0.86), 0.90, 2.8, (0.7, 0.4, -0.7)),
        ("s04_cockpit_closeup.png", (1.85, 2.25, 1.35), (0.0, 0.45, 0.48), (0.58, 0.70, 0.86), 0.90, 2.8, (0.7, 0.4, -0.7)),
        ("s05_dusk_lighting.png", (4.6, 4.8, 1.9), (0.0, -0.1, 0.16), (0.12, 0.15, 0.26), 0.35, 0.85, (0.3, 0.85, -0.35)),
    ]
    for (fname, pos, tgt, sky_col, sky_str, sun_str, sun_rot) in shots:
        bg.inputs["Color"].default_value = (*sky_col, 1.0)
        bg.inputs["Strength"].default_value = sky_str
        sun_data.energy = sun_str
        sun.rotation_euler = sun_rot
        look_at(pos, tgt)
        scene.render.filepath = os.path.join(QA_DIR, fname)
        bpy.ops.render.render(write_still=True)


def main():
    scene = reset_scene()
    mats = build_materials()
    build_coupe_body(mats)
    build_hardtop_cabin(mats)
    build_stub_wings_and_tip_pods(mats)
    build_swallow_tail(mats)
    bpy.context.view_layer.update()
    generate_box_uvs()
    export_fbx()
    render_qa_shots(scene)


if __name__ == "__main__":
    main()
