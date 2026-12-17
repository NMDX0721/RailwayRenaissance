"""
Part 8: 3 星交安局高速拦截沙梭「沙隼号」（2069 · 民改警 / WF_SandShuttle_Falcon.fbx）
母体：基于「沙燕号」民用飞行轿跑骨架进行硬核执法改装，搭载双联 US-25M「霹雳」强化流化硅床推进堆。

Coordinate frame: +Y Forward, +Z Up, +X Right.
Industrial logic: Twin-pod US-25M "Thunderbolt" closed-loop fluidized silica-bed arc reactors
(4 magnetic-confinement ion nozzles total, NO aviation fan blades, dual dorsal armored silica tanks).
Material keys match Assets/Scripts/World/CorridorSandCraftTraffic.cs.
"""

import math
import os
import bpy
import bmesh
from mathutils import Vector

PROJECT_ROOT = r"D:\Unity Project\RailwayRenaissance"
FBX_OUT = os.path.join(PROJECT_ROOT, "Assets", "Resources", "Models", "World", "WF_SandShuttle_Falcon.fbx")
LIVERY_TEX_PATH = os.path.join(PROJECT_ROOT, "Assets", "Resources", "Models", "World", "Textures", "Falcon", "Falcon_Body_Livery_Albedo.png")
QA_DIR = r"C:\Users\Oe_Lee\.gemini\antigravity\brain\7ceaf691-8463-46c6-9bc6-6809dfe206be\sand_falcon_part8"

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


def make_livery_mat(name, tex_path, metallic=0.22, roughness=0.30, coat=0.45):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.inputs["Metallic"].default_value = metallic
    bsdf.inputs["Roughness"].default_value = roughness
    if "Coat Weight" in bsdf.inputs:
        bsdf.inputs["Coat Weight"].default_value = coat
        bsdf.inputs["Coat Roughness"].default_value = 0.08
    if os.path.exists(tex_path):
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = bpy.data.images.load(tex_path)
        nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    else:
        bsdf.inputs["Base Color"].default_value = (0.93, 0.94, 0.96, 1.0)
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat


def build_materials():
    return {
        "livery": make_livery_mat("hull_falcon_livery", LIVERY_TEX_PATH),
        "hull": make_mat("hull_police_blue", (0.05, 0.10, 0.22), metallic=0.34, roughness=0.32),
        "white": make_mat("trim_white", (0.93, 0.94, 0.96), metallic=0.16, roughness=0.32),
        "dark": make_mat("ext_dark_metal", (0.11, 0.13, 0.16), metallic=0.65, roughness=0.38),
        "steel": make_mat("steel_bright", (0.72, 0.76, 0.82), metallic=0.86, roughness=0.22),
        "red": make_mat("trim_red", (0.80, 0.12, 0.10), metallic=0.22, roughness=0.36),
        "gold": make_mat("trim_gold", (0.88, 0.68, 0.20), metallic=0.72, roughness=0.28),
        "copper": make_mat("copper_pipe", (0.74, 0.44, 0.25), metallic=0.88, roughness=0.26),
        "rubber": make_mat("rubber_seal", (0.08, 0.08, 0.09), metallic=0.0, roughness=0.72),
        "leather": make_mat("dash_leather", (0.12, 0.13, 0.15), metallic=0.06, roughness=0.56),
        "dash_olive": make_mat("dash_olive", (0.14, 0.16, 0.18), metallic=0.26, roughness=0.46),
        "seat_tactical": make_mat("seat_olive", (0.19, 0.22, 0.25), metallic=0.06, roughness=0.58),
        "glass": make_mat("glass_canopy", (0.14, 0.26, 0.38), metallic=0.05, roughness=0.02, alpha=0.22, ior=1.48, coat=1.0),
        "sand_amber": make_mat("glow_sand_amber", (1.0, 0.64, 0.14), metallic=0.0, roughness=0.24,
                               emission=(1.0, 0.56, 0.08), emission_strength=6.2),
        "cabin_warm": make_mat("glow_cabin_warm", (0.45, 0.86, 1.0), metallic=0.0, roughness=0.22,
                               emission=(0.35, 0.82, 1.0), emission_strength=4.2),
        "headlight": make_mat("glow_headlight", (1.0, 0.97, 0.88), metallic=0.0, roughness=0.10,
                              emission=(1.0, 0.96, 0.84), emission_strength=14.0),
        "thruster": make_mat("glow_thruster", (0.32, 0.88, 1.0), metallic=0.0, roughness=0.12,
                             emission=(0.24, 0.84, 1.0), emission_strength=9.5),
        "police_red": make_mat("glow_police_red", (1.0, 0.03, 0.03), metallic=0.0, roughness=0.14,
                               emission=(1.0, 0.03, 0.03), emission_strength=18.0),
        "police_blue": make_mat("glow_police_blue", (0.03, 0.28, 1.0), metallic=0.0, roughness=0.14,
                                emission=(0.03, 0.28, 1.0), emission_strength=18.0),
        "strobe": make_mat("glow_radar_strobe", (1.0, 0.42, 0.16), metallic=0.0, roughness=0.2,
                           emission=(1.0, 0.36, 0.12), emission_strength=6.5),
        "nav_red": make_mat("glow_nav_red", (1.0, 0.14, 0.10), metallic=0.0, roughness=0.2,
                            emission=(1.0, 0.12, 0.08), emission_strength=6.0),
        "nav_green": make_mat("glow_nav_green", (0.14, 1.0, 0.36), metallic=0.0, roughness=0.2,
                              emission=(0.12, 1.0, 0.32), emission_strength=6.0),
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


def build_interceptor_body(mats):
    # Main police interceptor hull using seamless 2K painted livery texture (ZERO surface-clipping blocks!)
    body_obj = add_loft("Falcon_Body", BODY_STATIONS, 48, mats["livery"], cap_ends=True)
    generate_body_livery_uv(body_obj)

    # Ventral dark armor keel & silica-slag discharge hatches
    keel_st = [
        (-2.10, -0.24, 0.42, 0.05, 0.05),
        (-0.80, -0.34, 0.62, 0.06, 0.05),
        ( 0.80, -0.34, 0.62, 0.06, 0.05),
        ( 2.15, -0.25, 0.44, 0.05, 0.05),
    ]
    add_loft("Falcon_VentralKeel", keel_st, 20, mats["dark"])
    for idx, hy in enumerate((-0.75, 0.15)):
        add_box(f"Falcon_SlagHatch_{idx}", (0.48, 0.46, 0.045), (0.0, hy, -0.39), mats["steel"], bevel=0.008)

    # Ventral gimbaled searchlight & electro-optical tracking ball (for aerial pursuit)
    add_cyl("Falcon_SearchTurretBase", 0.16, 0.19, 0.10, 18, (0.0, 1.55, -0.37), mats["dark"])
    add_cyl("Falcon_SearchLampBody", 0.12, 0.13, 0.24, 18, (0.0, 1.62, -0.46), mats["dark"], rot=(math.pi * 0.44, 0, 0))
    add_cyl("Falcon_SearchLampLens", 0.105, 0.105, 0.04, 18, (0.0, 1.74, -0.48), mats["headlight"], rot=(math.pi * 0.44, 0, 0))
    add_cyl("Falcon_EOBall", 0.10, 0.10, 0.14, 16, (0.0, 2.02, -0.40), mats["dark"])

    # Heavy tubular police bullbar + embedded red/blue grille strobes + loudhailers + twin headlights
    add_box("Falcon_BullbarMain", (1.12, 0.10, 0.14), (0.0, 2.86, -0.13), mats["dark"], bevel=0.03)
    add_box("Falcon_BullbarCross", (1.08, 0.06, 0.04), (0.0, 2.90, -0.04), mats["steel"], bevel=0.01)
    for side in (-1, 1):
        add_box(f"Falcon_BullbarUpright_{side}", (0.05, 0.14, 0.22), (side * 0.34, 2.81, -0.10), mats["dark"], bevel=0.012)
        # Red/Blue bullbar grille strobe pods
        gmat = mats["police_red"] if side < 0 else mats["police_blue"]
        add_box(f"Falcon_GrilleStrobe_{side}", (0.12, 0.05, 0.055), (side * 0.20, 2.91, -0.10), gmat, bevel=0.008)
        # Loudhailer speaker horn beside bullbar
        add_cyl(f"Falcon_Hailer_{side}", 0.065, 0.032, 0.14, 14, (side * 0.42, 2.83, -0.18), mats["steel"], rot=(math.pi * 0.5, 0, 0))
        add_cyl(f"Falcon_HeadlightRing_{side}", 0.088, 0.088, 0.10, 20,
                (side * 0.44, 2.68, -0.02), mats["steel"], rot=(math.pi * 0.5, 0, 0))
        add_cyl(f"Falcon_HeadlightLens_{side}", 0.068, 0.068, 0.05, 20,
                (side * 0.44, 2.71, -0.02), mats["headlight"], rot=(math.pi * 0.5, 0, 0))
    add_cyl("Falcon_RadarCone", 0.16, 0.09, 0.18, 20, (0.0, 2.85, -0.05), mats["dark"], rot=(math.pi * 0.5, 0, 0))

    # Rear twin armored high-pressure silica tanks (US-25M dual-feed reserve)
    for tidx, (ty, tz) in enumerate(((-1.26, 0.42), (-1.70, 0.38))):
        tr = 0.175
        add_capsule_tank_x(f"Falcon_SilicaTank_{tidx}", 0.36, tr, ty, tz, 24, mats["steel"])
        for side in (-1, 1):
            add_cyl(f"Falcon_TankStrap_{tidx}_{side}", tr + 0.015, tr + 0.015, 0.040, 24,
                    (side * 0.22, ty, tz), mats["dark"], rot=(0, math.pi * 0.5, 0))
            add_box(f"Falcon_TankFoot_{tidx}_{side}", (0.055, 0.26, 0.14), (side * 0.22, ty, 0.27), mats["dark"], bevel=0.008)
            add_cyl(f"Falcon_TankFlange_{tidx}_{side}", 0.048, 0.048, 0.055, 6,
                    (side * 0.48, ty, tz), mats["copper"], rot=(0, math.pi * 0.5, 0), smooth=False)
        add_cyl(f"Falcon_SandFillCap_{tidx}", 0.085, 0.095, 0.045, 16, (0.0, ty, tz + tr + 0.02), mats["copper"])
    # Armored cage bar over dual tanks
    for side in (-1, 1):
        add_pipe(f"Falcon_TankCage_{side}",
                 [(side * 0.32, -1.06, 0.32), (side * 0.32, -1.26, 0.63), (side * 0.32, -1.70, 0.59), (side * 0.32, -1.90, 0.28)],
                 0.016, 8, mats["dark"])

    # Heavy police skids & door handles
    for side in (-1, 1):
        add_box(f"Falcon_Skid_{side}", (0.15, 1.90, 0.05), (side * 0.56, 0.15, -0.54), mats["dark"], bevel=0.012)
        add_cyl(f"Falcon_SkidStrutF_{side}", 0.028, 0.028, 0.24, 10, (side * 0.54, 0.80, -0.42), mats["steel"], rot=(0.2, 0, 0))
        add_cyl(f"Falcon_SkidStrutR_{side}", 0.028, 0.028, 0.24, 10, (side * 0.54, -0.55, -0.42), mats["steel"], rot=(-0.2, 0, 0))
        add_box(f"Falcon_DoorHandleBase_{side}", (0.02, 0.18, 0.042), (side * 0.925, 0.46, 0.12), mats["dark"], bevel=0.006)
        add_box(f"Falcon_DoorHandle_{side}", (0.036, 0.14, 0.024), (side * 0.94, 0.46, 0.12), mats["steel"], bevel=0.007)


def add_curved_glass_panel(name, grid_pts, mat):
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


def build_police_cabin(mats):
    ws_grid = [
        [(-0.67, 1.47, 0.22), (-0.34, 1.53, 0.23), (0.0, 1.55, 0.23), (0.34, 1.53, 0.23), (0.67, 1.47, 0.22)],
        [(-0.58, 1.24, 0.52), (-0.29, 1.29, 0.53), (0.0, 1.31, 0.53), (0.29, 1.29, 0.53), (0.58, 1.24, 0.52)],
        [(-0.50, 0.98, 0.80), (-0.25, 1.02, 0.82), (0.0, 1.03, 0.82), (0.25, 1.02, 0.82), (0.50, 0.98, 0.80)],
    ]
    add_curved_glass_panel("Falcon_Windshield", ws_grid, mats["glass"])

    rw_grid = [
        [(-0.67, -0.82, 0.24), (0.0, -0.86, 0.25), (0.67, -0.82, 0.24)],
        [(-0.50, -0.78, 0.80), (0.0, -0.80, 0.81), (0.50, -0.78, 0.80)],
    ]
    add_curved_glass_panel("Falcon_RearWindow", rw_grid, mats["glass"])

    for side in (-1, 1):
        sw_grid = [
            [(side * 0.67, -0.82, 0.24), (side * 0.72, 0.32, 0.23), (side * 0.67, 1.47, 0.22)],
            [(side * 0.60, -0.80, 0.52), (side * 0.64, 0.20, 0.53), (side * 0.58, 1.24, 0.52)],
            [(side * 0.50, -0.78, 0.80), (side * 0.53, 0.10, 0.82), (side * 0.50, 0.98, 0.80)],
        ]
        add_curved_glass_panel(f"Falcon_SideWindow_{side}", sw_grid, mats["glass"])

    # White police hardtop roof + streamlined Red/White/Blue lightbar!
    roof_st = [
        (-0.84, 0.80, 0.50, 0.08, 0.03),
        (-0.30, 0.84, 0.55, 0.10, 0.03),
        ( 0.45, 0.84, 0.55, 0.10, 0.03),
        ( 1.04, 0.80, 0.51, 0.07, 0.03),
    ]
    add_loft("Falcon_HardtopRoof", roof_st, 24, mats["white"], cap_ends=True)

    # Heavy-duty dual-tier Red/White/Blue police strobe lightbar with siren grille
    add_box("Falcon_LightbarBase", (1.04, 0.26, 0.045), (0.0, 0.24, 0.93), mats["dark"], bevel=0.012)
    add_box("Falcon_LightbarRed", (0.38, 0.22, 0.095), (-0.31, 0.24, 0.985), mats["police_red"], bevel=0.016)
    add_box("Falcon_LightbarCenter", (0.24, 0.23, 0.10), (0.0, 0.24, 0.985), mats["dark"], bevel=0.012)
    add_box("Falcon_LightbarSirenFace", (0.18, 0.03, 0.06), (0.0, 0.35, 0.985), mats["steel"], bevel=0.005)
    add_box("Falcon_LightbarBlue", (0.38, 0.22, 0.095), (0.31, 0.24, 0.985), mats["police_blue"], bevel=0.016)

    # Seals, wipers & interior mirror strictly below roof ceiling (zero penetration!)
    add_pipe("Falcon_CowlSeal", [(-0.67, 1.47, 0.22), (0.0, 1.55, 0.23), (0.67, 1.47, 0.22)], 0.018, 8, mats["rubber"])
    add_pipe("Falcon_RoofFrontSeal", [(-0.50, 0.98, 0.80), (0.0, 1.03, 0.82), (0.50, 0.98, 0.80)], 0.016, 8, mats["rubber"])
    for wx in (-0.32, 0.14):
        add_pipe(f"Falcon_Wiper_{wx}", [(wx, 1.51, 0.24), (wx + 0.26, 1.40, 0.36)], 0.008, 6, mats["dark"])

    add_box("Falcon_InteriorMirror", (0.15, 0.028, 0.045), (0.0, 0.90, 0.66), mats["dark"], bevel=0.008)
    add_cyl("Falcon_InteriorMirrorStem", 0.007, 0.007, 0.035, 8, (0.0, 0.91, 0.695), mats["steel"])

    for side in (-1, 1):
        add_pipe(f"Falcon_SillSeal_{side}",
                 [(side * 0.67, -0.82, 0.24), (side * 0.72, 0.32, 0.23), (side * 0.67, 1.47, 0.22)],
                 0.016, 8, mats["rubber"])
        add_pipe(f"Falcon_APillar_{side}", [(side * 0.67, 1.47, 0.22), (side * 0.48, 0.98, 0.78)], 0.021, 8, mats["dark"])
        add_pipe(f"Falcon_BPillar_{side}", [(side * 0.71, -0.18, 0.23), (side * 0.51, -0.18, 0.79)], 0.016, 8, mats["dark"])
        add_pipe(f"Falcon_CPillar_{side}", [(side * 0.67, -0.82, 0.24), (side * 0.48, -0.78, 0.78)], 0.023, 8, mats["dark"])
        # Classic police A-pillar tactical spotlight
        add_box(f"Falcon_SpotArm_{side}", (0.12, 0.03, 0.03), (side * 0.72, 1.32, 0.42), mats["dark"], bevel=0.005)
        add_cyl(f"Falcon_SpotBody_{side}", 0.055, 0.062, 0.12, 16, (side * 0.79, 1.34, 0.44), mats["dark"], rot=(math.pi * 0.45, 0, side * -0.18))
        add_cyl(f"Falcon_SpotLens_{side}", 0.048, 0.048, 0.03, 16, (side * 0.80, 1.40, 0.43), mats["headlight"], rot=(math.pi * 0.45, 0, side * -0.18))
        add_box(f"Falcon_MirrorArm_{side}", (0.14, 0.03, 0.03), (side * 0.80, 1.18, 0.32), mats["steel"], bevel=0.005)
        add_box(f"Falcon_MirrorHead_{side}", (0.07, 0.12, 0.08), (side * 0.90, 1.16, 0.34), mats["hull"], bevel=0.02)

    # Tactical 2-seat cockpit interior + police radar/dispatch terminal
    add_box("Falcon_CabinFloor", (1.32, 2.05, 0.04), (0.0, 0.35, 0.25), mats["dash_olive"], bevel=0.01)
    add_box("Falcon_CenterConsole", (0.20, 1.25, 0.13), (0.0, 0.28, 0.31), mats["leather"], bevel=0.02)
    add_box("Falcon_PoliceTerminal", (0.16, 0.14, 0.12), (0.04, 0.62, 0.44), mats["dark"], bevel=0.01, rot=(-0.25, 0, 0))
    add_box("Falcon_PoliceScreen", (0.13, 0.02, 0.09), (0.04, 0.55, 0.45), mats["cabin_warm"], bevel=0.004, rot=(-0.25, 0, 0))
    add_cyl("Falcon_ThrottleLever", 0.014, 0.014, 0.16, 10, (-0.04, 0.36, 0.42), mats["steel"], rot=(0.25, 0, 0))
    add_box("Falcon_ThrottleGrip", (0.07, 0.04, 0.03), (-0.04, 0.34, 0.49), mats["red"], bevel=0.008)
    for side in (-1, 1):
        sx = side * 0.34
        add_box(f"Falcon_SeatBase_{side}", (0.42, 0.44, 0.10), (sx, 0.12, 0.32), mats["seat_tactical"], bevel=0.025)
        add_box(f"Falcon_SeatBack_{side}", (0.40, 0.10, 0.44), (sx, -0.08, 0.54), mats["seat_tactical"], bevel=0.025, rot=(-0.16, 0, 0))
        for bs in (-1, 1):
            add_box(f"Falcon_SeatBolster_{side}_{bs}", (0.06, 0.12, 0.36), (sx + bs * 0.19, -0.05, 0.52),
                    mats["seat_tactical"], bevel=0.018, rot=(-0.16, 0, 0))
        add_box(f"Falcon_Headrest_{side}", (0.22, 0.08, 0.13), (sx, -0.13, 0.76), mats["leather"], bevel=0.02)
    add_box("Falcon_DashMain", (1.24, 0.28, 0.16), (0.0, 0.95, 0.36), mats["leather"], bevel=0.03, rot=(0.15, 0, 0))
    for sx in (-0.34, 0.0):
        add_box(f"Falcon_GaugeCluster_{sx}", (0.26, 0.03, 0.08), (sx, 0.78, 0.41), mats["cabin_warm"], bevel=0.005)
    add_cyl("Falcon_SteerCol", 0.020, 0.020, 0.24, 12, (-0.34, 0.68, 0.41), mats["dark"], rot=(1.15, 0, 0))
    add_cyl("Falcon_SteerWheel", 0.135, 0.135, 0.024, 20, (-0.34, 0.56, 0.46), mats["dark"], rot=(1.15, 0, 0))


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


def build_twin_us25m_pods(mats):
    # Reinforced stub wings + Dual-stacked US-25M "Thunderbolt" fluidized silica-bed pods on each wingtip
    for side in (-1, 1):
        wing_st = [
            (0.70, -0.32, -0.01, 1.66, 0.30),
            (0.95, -0.38,  0.00, 1.42, 0.24),
            (1.36, -0.48,  0.01, 1.24, 0.20),
            (1.74, -0.58,  0.02, 1.08, 0.18),
        ]
        add_swept_stub_wing(f"Falcon_StubWing_{side}", side, wing_st, mats["hull"])

        px, py = side * 1.92, -0.60
        # Armored twin-pod yoke clamp joining upper & lower US-25M pods solidly to wingtip
        add_box(f"Falcon_PodYoke_{side}", (0.34, 0.92, 0.56), (px, py - 0.02, 0.02), mats["dark"], bevel=0.04)

        for tidx, (pz, tag) in enumerate(((0.22, "Top"), (-0.18, "Bot"))):
            pod_st = [
                (py - 0.90, pz, 0.14, 0.14, 0.14),
                (py - 0.64, pz, 0.22, 0.21, 0.21),
                (py - 0.16, pz, 0.24, 0.23, 0.23),
                (py + 0.36, pz, 0.23, 0.22, 0.22),
                (py + 0.76, pz, 0.17, 0.16, 0.16),
                (py + 0.95, pz, 0.08, 0.08, 0.08),
            ]
            add_loft(f"Falcon_US25M_{tag}_{side}", pod_st, 24, mats["hull"], cx=px)

            # Conformal armored collar rings
            for ridx, (ry, rr) in enumerate([(py - 0.45, 0.236), (py + 0.05, 0.246), (py + 0.46, 0.234)]):
                add_cyl(f"Falcon_PodRing_{tag}_{side}_{ridx}", rr, rr, 0.040, 24,
                        (px, ry, pz), mats["dark"], rot=(math.pi * 0.5, 0, 0))

            # Outboard 4-pane warm amber silica-bed sight window
            wx_out = px + side * 0.232
            add_box(f"Falcon_SilicaFrame_{tag}_{side}", (0.035, 0.54, 0.13), (wx_out, py - 0.05, pz), mats["dark"], bevel=0.008)
            add_box(f"Falcon_SilicaGlow_{tag}_{side}", (0.028, 0.46, 0.09), (wx_out + side * 0.010, py - 0.05, pz), mats["sand_amber"])
            for bi in range(4):
                by = py - 0.22 + bi * 0.115
                add_box(f"Falcon_SilicaBar_{tag}_{side}_{bi}", (0.022, 0.015, 0.11),
                        (wx_out + side * 0.020, by, pz), mats["steel"], bevel=0.003)

            # Magnetic-confinement bell nozzle + twin copper induction coils + 6 cooling fins
            nz_y = py - 0.95
            add_cyl(f"Falcon_NozzleThroat_{tag}_{side}", 0.14, 0.11, 0.15, 18, (px, nz_y, pz), mats["dark"], rot=(math.pi * 0.5, 0, 0))
            add_cyl(f"Falcon_NozzleBell_{tag}_{side}", 0.175, 0.125, 0.20, 18, (px, nz_y - 0.15, pz), mats["steel"], rot=(math.pi * 0.5, 0, 0))
            add_cyl(f"Falcon_NozzleCore_{tag}_{side}", 0.13, 0.08, 0.12, 16, (px, nz_y - 0.21, pz), mats["thruster"], rot=(math.pi * 0.5, 0, 0))
            for ci, cy in enumerate((nz_y - 0.06, nz_y - 0.14)):
                add_cyl(f"Falcon_CopperCoil_{tag}_{side}_{ci}", 0.165, 0.165, 0.024, 20, (px, cy, pz), mats["copper"], rot=(math.pi * 0.5, 0, 0))
            for fi in range(6):
                ang = 2.0 * math.pi * fi / 6.0
                add_box(f"Falcon_NozzleFin_{tag}_{side}_{fi}", (0.018, 0.18, 0.05),
                        (px + 0.168 * math.cos(ang), nz_y - 0.09, pz + 0.168 * math.sin(ang)),
                        mats["dark"], bevel=0.003, rot=(0, ang, 0))

        # Integrated nav light on upper pod nose
        nav_mat = mats["nav_red"] if side < 0 else mats["nav_green"]
        add_cyl(f"Falcon_NavLight_{side}", 0.032, 0.024, 0.07, 12,
                (px + side * 0.16, py + 0.72, 0.30), nav_mat, rot=(math.pi * 0.5, 0, 0))

        # Twin heavy copper feed pipes from dual rear tanks to upper/lower US-25M pods
        add_pipe(f"Falcon_FeedPipeTop_{side}",
                 [(side * 0.48, -1.26, 0.42), (side * 0.90, -0.95, 0.24), (side * 1.42, -0.68, 0.20), (px, -0.58, 0.42)],
                 0.020, 10, mats["copper"])
        add_pipe(f"Falcon_FeedPipeBot_{side}",
                 [(side * 0.48, -1.70, 0.38), (side * 0.92, -1.25, 0.08), (side * 1.42, -0.78, -0.04), (px, -0.62, -0.02)],
                 0.020, 10, mats["copper"])


def build_tail_and_comms(mats):
    # Horizontal forked swallow-tail with crisp white police tips
    for side in (-1, 1):
        fork_st = [
            (0.14, -2.35, 0.10, 0.72, 0.08),
            (0.82, -2.72, 0.14, 0.52, 0.06),
            (1.36, -3.12, 0.18, 0.22, 0.04),
        ]
        add_swept_stub_wing(f"Falcon_ForkTail_{side}", side, fork_st, mats["hull"])
        tip_st = [
            (1.18, -2.98, 0.165, 0.32, 0.052),
            (1.42, -3.16, 0.185, 0.18, 0.042),
        ]
        add_swept_stub_wing(f"Falcon_ForkTip_{side}", side, tip_st, mats["white"])
        # Twin long-whip encrypted radio antennas on rear deck
        add_cyl(f"Falcon_AntennaBase_{side}", 0.028, 0.022, 0.06, 10, (side * 0.24, -2.30, 0.25), mats["dark"])
        add_cyl(f"Falcon_AntennaWhip_{side}", 0.008, 0.004, 0.85, 8, (side * 0.24, -2.42, 0.66), mats["steel"], rot=(-0.28, 0, 0))

    add_box("Falcon_TailLight", (0.58, 0.06, 0.06), (0.0, -2.86, 0.10), mats["red"], bevel=0.01)
    add_cyl("Falcon_TailStrobeBase", 0.065, 0.08, 0.07, 16, (0.0, -2.55, 0.27), mats["dark"])
    add_cyl("Falcon_TailStrobe", 0.050, 0.050, 0.09, 16, (0.0, -2.55, 0.34), mats["strobe"])


def generate_body_livery_uv(obj):
    """Seamless cylindrical UV with bottom-belly seam (v=0/1 at ventral centerline)."""
    mesh = obj.data
    if not mesh.uv_layers:
        mesh.uv_layers.new(name="UVMap")
    uv_layer = mesh.uv_layers.active.data
    verts = mesh.vertices
    for poly in mesh.polygons:
        loop_uvs = []
        for li in poly.loop_indices:
            co = verts[mesh.loops[li].vertex_index].co
            cz, _, _, _ = sample_body(co.y)
            u = max(0.0, min(1.0, (co.y + 2.95) / 5.90))
            ang = math.atan2(co.x, co.z - cz)  # 0 at top (+Z), +pi/2 at +X, -pi/2 at -X, +-pi at belly
            v = 0.5 + ang / (2.0 * math.pi)
            loop_uvs.append((li, u, v))
        vs = [v for (_, _, v) in loop_uvs]
        wrap_fix = (max(vs) - min(vs)) > 0.5
        for (li, u, v) in loop_uvs:
            if wrap_fix and v < 0.5:
                v += 1.0
            uv_layer[li].uv = (u, v)


def generate_box_uvs():
    for obj in bpy.data.objects:
        if obj.type != 'MESH':
            continue
        mesh = obj.data
        if mesh.uv_layers:
            continue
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
    print(f"FALCON_FBX_EXPORT_OK meshes={len(meshes)} tris={tris} path={FBX_OUT}", flush=True)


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

    # Add physical night-pursuit lights (active only on f05_night_pursuit)
    def add_pt_light(name, loc, color, energy, radius=0.18):
        ldata = bpy.data.lights.new(name, type='POINT')
        ldata.color = color
        ldata.energy = 0.0
        ldata.shadow_soft_size = radius
        lobj = bpy.data.objects.new(name, ldata)
        lobj.location = loc
        bpy.context.collection.objects.link(lobj)
        return (ldata, energy)

    def add_spot_light(name, loc, rot, color, energy, spot_deg=42.0):
        ldata = bpy.data.lights.new(name, type='SPOT')
        ldata.color = color
        ldata.energy = 0.0
        ldata.spot_size = math.radians(spot_deg)
        ldata.spot_blend = 0.35
        ldata.shadow_soft_size = 0.10
        lobj = bpy.data.objects.new(name, ldata)
        lobj.location = loc
        lobj.rotation_euler = rot
        bpy.context.collection.objects.link(lobj)
        return (ldata, energy)

    night_lights = [
        add_pt_light("NL_BarRed", (-0.36, 0.24, 1.12), (1.0, 0.05, 0.05), 110.0),
        add_pt_light("NL_BarBlue", (0.36, 0.24, 1.12), (0.05, 0.32, 1.0), 110.0),
        add_pt_light("NL_GrilleRed", (-0.22, 3.02, -0.10), (1.0, 0.05, 0.05), 45.0),
        add_pt_light("NL_GrilleBlue", (0.22, 3.02, -0.10), (0.05, 0.32, 1.0), 45.0),
        add_spot_light("NL_HeadL", (-0.44, 2.78, -0.02), (math.radians(82), 0, 0), (1.0, 0.96, 0.82), 180.0, 38.0),
        add_spot_light("NL_HeadR", (0.44, 2.78, -0.02), (math.radians(82), 0, 0), (1.0, 0.96, 0.82), 180.0, 38.0),
        add_spot_light("NL_Search", (0.0, 1.80, -0.52), (math.radians(72), 0, 0), (0.92, 0.97, 1.0), 260.0, 30.0),
    ]

    # Try enabling subtle fog-glow bloom on Blender 5.2 compositor for dramatic night police strobes
    try:
        scene.use_nodes = True
        cnt = scene.node_tree
        rl = next((n for n in cnt.nodes if n.type == 'R_LAYERS'), None)
        comp = next((n for n in cnt.nodes if n.type == 'COMPOSITE'), None)
        if rl and comp:
            glare = cnt.nodes.new("CompositorNodeGlare")
            glare.glare_type = 'FOG_GLOW'
            glare.quality = 'MEDIUM'
            glare.threshold = 1.6
            glare.size = 7
            cnt.links.new(rl.outputs["Image"], glare.inputs["Image"])
            cnt.links.new(glare.outputs["Image"], comp.inputs["Image"])
    except Exception as ex:
        print(f"COMPOSITOR_SKIP {ex}", flush=True)

    shots = [
        ("f01_front34.png", (4.9, 5.3, 2.2), (0.0, -0.05, 0.18), (0.62, 0.74, 0.90), 0.95, 3.2, (0.65, 0.35, -0.8)),
        ("f02_rear34.png", (-4.9, -5.5, 2.2), (0.0, -0.25, 0.18), (0.62, 0.74, 0.90), 0.95, 3.2, (0.65, 0.35, -0.8)),
        ("f03_us25m_pod_closeup.png", (3.7, -0.05, 0.48), (1.92, -0.62, 0.02), (0.58, 0.70, 0.86), 0.90, 2.8, (0.7, 0.4, -0.7)),
        ("f04_cockpit_lightbar_closeup.png", (1.85, 2.25, 1.40), (0.0, 0.40, 0.55), (0.58, 0.70, 0.86), 0.90, 2.8, (0.7, 0.4, -0.7)),
        ("f05_night_pursuit.png", (4.7, 4.9, 1.8), (0.0, -0.1, 0.14), (0.03, 0.04, 0.09), 0.16, 0.25, (0.3, 0.85, -0.35)),
    ]
    for (fname, pos, tgt, sky_col, sky_str, sun_str, sun_rot) in shots:
        is_night = (fname == "f05_night_pursuit.png")
        for (ldata, e) in night_lights:
            ldata.energy = e if is_night else 0.0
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
    build_interceptor_body(mats)
    build_police_cabin(mats)
    build_twin_us25m_pods(mats)
    build_tail_and_comms(mats)
    bpy.context.view_layer.update()
    generate_box_uvs()
    export_fbx()
    render_qa_shots(scene)


if __name__ == "__main__":
    main()
