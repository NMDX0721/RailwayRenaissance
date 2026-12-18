"""
Part 6: 第三代「沙鲸」原型沙舰（重沙艇 / WF_SandAirship_Cruiser.fbx）
Hero-grade Blender 5.2 headless build + FBX export + 5 EEVEE QA renders (1600x900).

Coordinate frame: +Y Forward, +Z Up, +X Right.
Industrial logic: Closed-loop fluidized silica-bed arc reactors (NO aviation fan blades,
no sand exhaust; top sand hopper silos + ventral vitrified silica-slag discharge hatches).
Material keys match Assets/Scripts/World/CorridorSandCraftTraffic.cs.
"""

import math
import os
import bpy
import bmesh
from mathutils import Vector

PROJECT_ROOT = r"D:\Unity Project\RailwayRenaissance"
FBX_OUT = os.path.join(PROJECT_ROOT, "Assets", "Resources", "Models", "World", "WF_SandAirship_Cruiser.fbx")
QA_DIR = r"C:\Users\Oe_Lee\.gemini\antigravity\brain\7ceaf691-8463-46c6-9bc6-6809dfe206be\sand_cruiser_part6"

# 14-station envelope profile: (y, center_z, rx, rz_top, rz_bot)
ENVELOPE_CZ = 3.25
ENVELOPE_STATIONS = [
    (-18.2, ENVELOPE_CZ + 0.35, 0.20, 0.20, 0.16),
    (-16.8, ENVELOPE_CZ + 0.28, 1.15, 1.08, 0.90),
    (-14.5, ENVELOPE_CZ + 0.16, 2.25, 2.08, 1.75),
    (-11.5, ENVELOPE_CZ + 0.06, 3.30, 3.08, 2.55),
    (-8.0,  ENVELOPE_CZ,        3.95, 3.68, 3.02),
    (-4.0,  ENVELOPE_CZ,        4.26, 3.96, 3.24),
    (0.0,   ENVELOPE_CZ,        4.32, 4.02, 3.28),
    (4.5,   ENVELOPE_CZ,        4.22, 3.92, 3.20),
    (8.5,   ENVELOPE_CZ - 0.02, 3.85, 3.60, 2.92),
    (12.0,  ENVELOPE_CZ - 0.06, 3.12, 2.94, 2.38),
    (14.8,  ENVELOPE_CZ - 0.12, 2.15, 2.04, 1.66),
    (16.8,  ENVELOPE_CZ - 0.20, 1.12, 1.06, 0.88),
    (17.8,  ENVELOPE_CZ - 0.26, 0.48, 0.45, 0.38),
    (18.3,  ENVELOPE_CZ - 0.30, 0.16, 0.16, 0.13),
]


def sample_envelope(y_query):
    """Linearly interpolate (cz, rx, rz_top, rz_bot) from ENVELOPE_STATIONS."""
    st = ENVELOPE_STATIONS
    if y_query <= st[0][0]:
        return st[0][1], st[0][2], st[0][3], st[0][4]
    if y_query >= st[-1][0]:
        return st[-1][1], st[-1][2], st[-1][3], st[-1][4]
    for i in range(len(st) - 1):
        y0 = st[i][0]
        y1 = st[i + 1][0]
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


def make_mat(name, base_col, metallic=0.2, roughness=0.45, emission=None, emission_strength=0.0, alpha=1.0):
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
    if emission is not None and emission_strength > 0.0:
        bsdf.inputs["Emission Color"].default_value = (*emission, 1.0)
        bsdf.inputs["Emission Strength"].default_value = emission_strength
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat


def build_materials():
    return {
        "hull": make_mat("hull_primary", (0.31, 0.37, 0.44), metallic=0.32, roughness=0.42),
        "dark": make_mat("ext_dark_metal", (0.12, 0.14, 0.17), metallic=0.58, roughness=0.44),
        "steel": make_mat("steel_bright", (0.64, 0.68, 0.74), metallic=0.80, roughness=0.26),
        "gold": make_mat("trim_gold", (0.76, 0.60, 0.22), metallic=0.58, roughness=0.34),
        "red": make_mat("trim_red", (0.72, 0.14, 0.12), metallic=0.18, roughness=0.46),
        "copper": make_mat("copper_pipe", (0.74, 0.44, 0.25), metallic=0.88, roughness=0.26),
        "glass": make_mat("glass_canopy", (0.10, 0.22, 0.36), metallic=0.25, roughness=0.10, alpha=0.68),
        "sand_amber": make_mat("glow_sand_amber", (1.0, 0.68, 0.18), metallic=0.0, roughness=0.25,
                               emission=(1.0, 0.60, 0.12), emission_strength=4.8),
        "cabin_warm": make_mat("glow_cabin_warm", (1.0, 0.85, 0.56), metallic=0.0, roughness=0.25,
                               emission=(1.0, 0.82, 0.48), emission_strength=3.4),
        "headlight": make_mat("glow_headlight", (1.0, 0.96, 0.82), metallic=0.0, roughness=0.15,
                              emission=(1.0, 0.94, 0.74), emission_strength=6.5),
        "thruster": make_mat("glow_thruster", (0.40, 0.86, 1.0), metallic=0.0, roughness=0.15,
                             emission=(0.30, 0.82, 1.0), emission_strength=7.0),
        "strobe": make_mat("glow_radar_strobe", (1.0, 0.42, 0.16), metallic=0.0, roughness=0.2,
                           emission=(1.0, 0.36, 0.12), emission_strength=5.2),
        "nav_red": make_mat("glow_nav_red", (1.0, 0.18, 0.14), metallic=0.0, roughness=0.2,
                            emission=(1.0, 0.14, 0.10), emission_strength=4.8),
        "nav_green": make_mat("glow_nav_green", (0.18, 0.96, 0.40), metallic=0.0, roughness=0.2,
                              emission=(0.14, 1.0, 0.34), emission_strength=4.8),
    }


def link_mesh(name, bm, mat, loc=(0, 0, 0), rot=(0, 0, 0), smooth=True):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    if smooth:
        for poly in mesh.polygons:
            poly.use_smooth = True
    obj = bpy.data.objects.new(name, mesh)
    obj.location = loc
    obj.rotation_euler = rot
    obj.data.materials.append(mat)
    bpy.context.collection.objects.link(obj)
    return obj


def add_box(name, size, loc, mat, bevel=0.02, rot=(0, 0, 0), smooth=False):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=size, verts=bm.verts)
    if bevel > 0.0:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=2, affect='EDGES', clamp_overlap=True)
    return link_mesh(name, bm, mat, loc=loc, rot=rot, smooth=smooth)


def add_cyl(name, r1, r2, depth, segs, loc, mat, rot=(0, 0, 0), cap=True):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=cap, cap_tris=False, segments=segs, radius1=r1, radius2=r2, depth=depth)
    return link_mesh(name, bm, mat, loc=loc, rot=rot, smooth=True)


def add_loft(name, stations, mat, segs=36, cap_ends=True, cx=0.0):
    bm = bmesh.new()
    rings = []
    for (y, cz, rx, rz_top, rz_bot) in stations:
        ring = []
        for i in range(segs):
            a = 2.0 * math.pi * i / segs
            ca, sa = math.cos(a), math.sin(a)
            rz = rz_top if sa >= 0.0 else rz_bot
            ring.append(bm.verts.new((cx + rx * ca, y, cz + rz * sa)))
        rings.append(ring)

    for j in range(len(rings) - 1):
        r0, r1 = rings[j], rings[j + 1]
        for i in range(segs):
            ni = (i + 1) % segs
            bm.faces.new((r0[i], r0[ni], r1[ni], r1[i]))

    if cap_ends:
        bm.faces.new(list(reversed(rings[0])))
        bm.faces.new(rings[-1])

    return link_mesh(name, bm, mat, smooth=True)


def add_lathe_y(name, profile, mat, segs=28, loc=(0, 0, 0)):
    bm = bmesh.new()
    rings = []
    for (y, rad) in profile:
        rad = max(1e-4, rad)
        ring = []
        for i in range(segs):
            a = 2.0 * math.pi * i / segs
            ring.append(bm.verts.new((rad * math.cos(a), y, rad * math.sin(a))))
        rings.append(ring)
    for j in range(len(rings) - 1):
        r0, r1 = rings[j], rings[j + 1]
        for i in range(segs):
            ni = (i + 1) % segs
            bm.faces.new((r0[i], r0[ni], r1[ni], r1[i]))
    return link_mesh(name, bm, mat, loc=loc, smooth=True)


def add_pipe(name, points, radius, mat, segs=10):
    """Create a smooth solid pipe along 3D polyline points using pure bmesh."""
    bm = bmesh.new()
    rings = []
    for idx, pt in enumerate(points):
        p = Vector(pt)
        if idx == 0:
            tangent = (Vector(points[1]) - p).normalized()
        elif idx == len(points) - 1:
            tangent = (p - Vector(points[-2])).normalized()
        else:
            tangent = (Vector(points[idx + 1]) - Vector(points[idx - 1])).normalized()
        if tangent.length < 1e-6:
            tangent = Vector((0, 1, 0))
        up = Vector((0, 0, 1)) if abs(tangent.z) < 0.9 else Vector((1, 0, 0))
        side = tangent.cross(up).normalized()
        binorm = side.cross(tangent).normalized()
        ring = []
        for i in range(segs):
            a = 2.0 * math.pi * i / segs
            offset = (side * math.cos(a) + binorm * math.sin(a)) * radius
            ring.append(bm.verts.new(p + offset))
        rings.append(ring)
    for j in range(len(rings) - 1):
        r0, r1 = rings[j], rings[j + 1]
        for i in range(segs):
            ni = (i + 1) % segs
            bm.faces.new((r0[i], r0[ni], r1[ni], r1[i]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    return link_mesh(name, bm, mat, smooth=True)


def build_envelope(mats):
    # Main 36m armored hull
    add_loft("Cruiser_Envelope", ENVELOPE_STATIONS, mats["hull"], segs=48)

    # Armored dark-metal nose cap + mooring ring + twin pitot probes
    add_cyl("Cruiser_NoseCap", 0.50, 0.14, 0.95, 24, (0.0, 17.95, ENVELOPE_CZ - 0.27), mats["dark"], rot=(math.pi * 0.5, 0, 0))
    add_cyl("Cruiser_NoseRing", 0.26, 0.26, 0.10, 20, (0.0, 18.22, ENVELOPE_CZ - 0.29), mats["gold"], rot=(math.pi * 0.5, 0, 0))
    for side in (-1, 1):
        add_cyl(f"Cruiser_Pitot_{side}", 0.025, 0.012, 0.95, 10,
                (side * 0.38, 18.05, ENVELOPE_CZ - 0.18), mats["steel"], rot=(math.pi * 0.5, 0, 0))

    # 10 exact-fit circumferential structural armor ribs (zero gap!)
    rib_ys = [-14.2, -11.2, -8.2, -5.0, -1.8, 1.4, 4.6, 7.8, 11.0, 14.0]
    for idx, ry in enumerate(rib_ys):
        cz0, rx0, rzt0, rzb0 = sample_envelope(ry - 0.15)
        cz1, rx1, rzt1, rzb1 = sample_envelope(ry + 0.15)
        rib_st = [
            (ry - 0.15, cz0, rx0 + 0.06, rzt0 + 0.06, rzb0 + 0.05),
            (ry + 0.15, cz1, rx1 + 0.06, rzt1 + 0.06, rzb1 + 0.05),
        ]
        add_loft(f"Cruiser_HullRib_{idx}", rib_st, mats["dark"], segs=48)

    # Flush longitudinal gold & crimson livery stripes hugging exact hull contour
    sample_ys = [-13.5, -10.0, -6.0, -2.0, 2.0, 6.0, 10.0, 13.5]
    for side in (-1, 1):
        for band_idx, (dz, h, m_key) in enumerate([(0.34, 0.24, "gold"), (-0.08, 0.18, "red")]):
            bm = bmesh.new()
            pts = []
            for y in sample_ys:
                cz_y, rx_y, _, _ = sample_envelope(y)
                pts.append((side * (rx_y + 0.015), y, cz_y + dz))
            for k in range(len(pts) - 1):
                x0, y0, z0 = pts[k]
                x1, y1, z1 = pts[k + 1]
                v0 = bm.verts.new((x0, y0, z0 - h * 0.5))
                v1 = bm.verts.new((x0, y0, z0 + h * 0.5))
                v2 = bm.verts.new((x1, y1, z1 + h * 0.5))
                v3 = bm.verts.new((x1, y1, z1 - h * 0.5))
                bm.faces.new((v0, v3, v2, v1) if side > 0 else (v0, v1, v2, v3))
            bmesh.ops.solidify(bm, geom=list(bm.faces), thickness=0.05)
            link_mesh(f"Cruiser_Stripe_{side}_{band_idx}", bm, mats[m_key], smooth=False)

        # Mid-flank thermal radiator louver banks + copper header pipes
        for ly in (-3.4, 3.0):
            cz_y, rx_y, _, _ = sample_envelope(ly)
            add_box(f"Cruiser_FlankVentBox_{side}_{ly}", (0.14, 1.85, 0.72),
                    (side * (rx_y - 0.02), ly, cz_y + 1.10), mats["dark"], bevel=0.02)
            for li in range(5):
                add_box(f"Cruiser_FlankLouver_{side}_{ly}_{li}", (0.16, 0.12, 0.54),
                        (side * (rx_y + 0.02), ly - 0.64 + li * 0.32, cz_y + 1.10), mats["steel"], bevel=0.01)
            add_cyl(f"Cruiser_FlankHeader_{side}_{ly}", 0.06, 0.06, 1.9, 10,
                    (side * (rx_y + 0.02), ly, cz_y + 1.52), mats["copper"], rot=(math.pi * 0.5, 0, 0))

    # Dorsal catwalk spine + 14 stanchion pairs + continuous guardrails
    spine_z = ENVELOPE_CZ + 3.66
    add_box("Cruiser_DorsalSpine", (1.28, 19.2, 0.44), (0.0, -0.4, spine_z), mats["dark"], bevel=0.04)
    for side in (-1, 1):
        add_cyl(f"Cruiser_CatwalkRail_{side}", 0.028, 0.028, 18.6, 8,
                (side * 0.58, -0.4, spine_z + 0.56), mats["steel"], rot=(math.pi * 0.5, 0, 0))
        for si in range(13):
            sy = -9.4 + si * 1.5
            add_cyl(f"Cruiser_Stanchion_{side}_{si}", 0.025, 0.025, 0.36, 8,
                    (side * 0.58, sy, spine_z + 0.38), mats["steel"])

    # 4 heavy bolted silica-sand hopper silos along dorsal spine
    for i, hy in enumerate((-7.5, -2.5, 2.5, 7.2)):
        add_cyl(f"Cruiser_SandHopperRim_{i}", 0.74, 0.68, 0.22, 24, (0.0, hy, spine_z + 0.28), mats["dark"])
        add_cyl(f"Cruiser_SandHopperCap_{i}", 0.58, 0.52, 0.15, 24, (0.0, hy, spine_z + 0.42), mats["steel"])
        add_box(f"Cruiser_SandHopperBar_{i}", (0.88, 0.09, 0.08), (0.0, hy, spine_z + 0.52), mats["gold"], bevel=0.01)
        for bi in range(6):
            ba = 2.0 * math.pi * bi / 6.0
            add_cyl(f"Cruiser_HopperBolt_{i}_{bi}", 0.032, 0.032, 0.06, 6,
                    (0.62 * math.cos(ba), hy + 0.62 * math.sin(ba), spine_z + 0.39), mats["gold"])

    # Forward radar dish + mast + strobe, and aft comm mast + strobe
    add_cyl("Cruiser_Mast_Fwd", 0.09, 0.04, 2.3, 12, (0.0, 10.6, ENVELOPE_CZ + 4.35), mats["steel"])
    add_cyl("Cruiser_RadarDish", 0.52, 0.14, 0.24, 20, (0.0, 10.85, ENVELOPE_CZ + 4.65), mats["steel"], rot=(1.15, 0, 0))
    add_cyl("Cruiser_Mast_FwdStrobe", 0.15, 0.15, 0.24, 16, (0.0, 10.6, ENVELOPE_CZ + 5.56), mats["strobe"])

    add_cyl("Cruiser_Mast_Aft", 0.10, 0.05, 2.1, 12, (0.0, -10.8, ENVELOPE_CZ + 4.05), mats["steel"])
    add_cyl("Cruiser_Mast_AftStrobe", 0.15, 0.15, 0.24, 16, (0.0, -10.8, ENVELOPE_CZ + 5.16), mats["strobe"])


def build_gondola(mats):
    gondola_st = [
        (-11.4, -0.55, 0.72, 0.86, 0.86),
        (-9.6,  -0.55, 1.60, 1.18, 1.06),
        (-4.0,  -0.55, 2.00, 1.28, 1.16),
        (5.5,   -0.55, 2.00, 1.28, 1.16),
        (9.6,   -0.50, 1.62, 1.15, 1.04),
        (11.8,  -0.42, 0.78, 0.84, 0.76),
    ]
    add_loft("Cruiser_Gondola", gondola_st, mats["hull"], segs=28)

    # 8 diagonal armored keel trusses with gusset collars
    for i, ty in enumerate((-8.8, -3.2, 2.4, 7.8)):
        for side in (-1, 1):
            add_box(f"Cruiser_KeelStrut_{i}_{side}", (0.24, 0.38, 1.85),
                    (side * 1.48, ty, 0.85), mats["dark"], bevel=0.02, rot=(0.0, side * 0.26, 0.0))

    # Armored forward command bridge with brow visor, 5 mullions, glass, and warm interior (proud of gondola nose)
    add_box("Cruiser_BridgeBrow", (2.68, 0.72, 0.18), (0.0, 11.45, 0.24), mats["dark"], bevel=0.03, rot=(-0.18, 0, 0))
    add_box("Cruiser_BridgeFrame", (2.56, 1.85, 0.86), (0.0, 10.98, -0.22), mats["dark"], bevel=0.04, rot=(-0.20, 0, 0))
    add_box("Cruiser_BridgeGlow", (2.18, 1.50, 0.60), (0.0, 11.02, -0.23), mats["cabin_warm"], bevel=0.02, rot=(-0.20, 0, 0))
    add_box("Cruiser_BridgeGlass", (2.40, 1.72, 0.68), (0.0, 11.18, -0.21), mats["glass"], bevel=0.02, rot=(-0.20, 0, 0))
    for mi, mx in enumerate((-0.90, -0.45, 0.0, 0.45, 0.90)):
        add_box(f"Cruiser_BridgeMullion_{mi}", (0.07, 0.14, 0.74),
                (mx, 11.98, -0.21), mats["dark"], bevel=0.01, rot=(-0.20, 0, 0))

    # Twin gimbal-mounted nose searchlights
    for side in (-1, 1):
        add_box(f"Cruiser_SearchMount_{side}", (0.18, 0.36, 0.24), (side * 0.80, 11.35, -0.78), mats["steel"], bevel=0.01)
        add_cyl(f"Cruiser_SearchHousing_{side}", 0.32, 0.24, 0.56, 18,
                (side * 0.80, 11.55, -0.78), mats["dark"], rot=(math.pi * 0.5, 0, 0))
        add_cyl(f"Cruiser_SearchLens_{side}", 0.22, 0.22, 0.08, 18,
                (side * 0.80, 11.84, -0.78), mats["headlight"], rot=(math.pi * 0.5, 0, 0))

    # 10 brass-ringed warm portholes per side + mid-belly cargo bay doors
    for side in (-1, 1):
        for i in range(10):
            py = -8.2 + i * 1.85
            add_cyl(f"Cruiser_PortholeRim_{side}_{i}", 0.23, 0.23, 0.08, 16,
                    (side * 1.98, py, -0.38), mats["gold"], rot=(0, math.pi * 0.5, 0))
            add_cyl(f"Cruiser_PortholeGlow_{side}_{i}", 0.16, 0.16, 0.10, 16,
                    (side * 2.00, py, -0.38), mats["cabin_warm"], rot=(0, math.pi * 0.5, 0))

        add_box(f"Cruiser_CargoDoor_{side}", (0.10, 2.55, 1.12),
                (side * 1.98, -0.6, -0.92), mats["dark"], bevel=0.02)
        add_box(f"Cruiser_CargoSeam_{side}", (0.12, 0.06, 1.04),
                (side * 2.00, -0.6, -0.92), mats["gold"], bevel=0.01)

    # 3 ventral vitrified silica-slag discharge hatches + hydraulic landing skids
    for i, hy in enumerate((-5.8, 0.4, 6.2)):
        add_box(f"Cruiser_VentralSlagHatch_{i}", (1.38, 1.60, 0.16), (0.0, hy, -1.68), mats["dark"], bevel=0.02)
        add_box(f"Cruiser_VentralSlagLatch_{i}", (0.95, 0.12, 0.08), (0.0, hy, -1.78), mats["gold"], bevel=0.01)

    for side in (-1, 1):
        add_box(f"Cruiser_Skid_{side}", (0.26, 14.0, 0.22), (side * 1.36, -0.4, -2.08), mats["dark"], bevel=0.03)
        for sy in (-5.8, 0.0, 5.4):
            add_cyl(f"Cruiser_SkidStrut_{side}_{sy}", 0.10, 0.08, 0.62, 12, (side * 1.28, sy, -1.78), mats["steel"])


def build_reactor_pod(tag, cx, cy, cz, side_sign, mats):
    """Hero-grade Closed-Loop Fluidized Silica-Bed Arc Reactor Pod (NO aviation blades)."""
    pod_st = [
        (cy - 2.38, cz, 0.94, 0.90, 0.90),
        (cy - 1.25, cz, 1.22, 1.15, 1.15),
        (cy + 1.15, cz, 1.20, 1.13, 1.13),
        (cy + 2.38, cz, 0.84, 0.80, 0.80),
        (cy + 2.90, cz, 0.36, 0.34, 0.34),
    ]
    add_loft(f"Cruiser_Pod_{tag}", pod_st, mats["hull"], segs=28, cx=cx)

    # Fore/aft structural clamp rings
    add_cyl(f"Cruiser_PodRingF_{tag}", 1.23, 1.23, 0.18, 28, (cx, cy + 1.10, cz), mats["dark"], rot=(math.pi * 0.5, 0, 0))
    add_cyl(f"Cruiser_PodRingR_{tag}", 1.24, 1.24, 0.18, 28, (cx, cy - 1.20, cz), mats["dark"], rot=(math.pi * 0.5, 0, 0))

    # Forward bolted magnetic containment dome (closed, NO fan blades)
    add_cyl(f"Cruiser_PodCap_{tag}", 0.82, 0.56, 0.44, 24, (cx, cy + 2.58, cz), mats["dark"], rot=(math.pi * 0.5, 0, 0))
    add_cyl(f"Cruiser_PodCapRing_{tag}", 0.60, 0.60, 0.14, 24, (cx, cy + 2.78, cz), mats["gold"], rot=(math.pi * 0.5, 0, 0))
    add_cyl(f"Cruiser_PodCapTip_{tag}", 0.24, 0.16, 0.20, 16, (cx, cy + 2.94, cz), mats["steel"], rot=(math.pi * 0.5, 0, 0))

    # Outboard fluidized silica-bed sight window + 5 cage bars + upper/lower cooling louvers
    wx = cx + side_sign * 1.18
    add_box(f"Cruiser_PodBedFrame_{tag}", (0.14, 2.18, 0.72), (wx, cy - 0.05, cz), mats["dark"], bevel=0.02)
    add_box(f"Cruiser_PodBedGlow_{tag}", (0.10, 1.94, 0.48), (wx + side_sign * 0.03, cy - 0.05, cz), mats["sand_amber"], bevel=0.01)
    for b_idx in range(5):
        by = cy - 0.82 + b_idx * 0.39
        add_box(f"Cruiser_PodBedBar_{tag}_{b_idx}", (0.08, 0.065, 0.60),
                (wx + side_sign * 0.07, by, cz), mats["steel"], bevel=0.01)

    # Top sand-hopper silo + copper thermal manifold
    add_cyl(f"Cruiser_PodHopperRim_{tag}", 0.38, 0.34, 0.18, 18, (cx, cy + 0.42, cz + 1.14), mats["dark"])
    add_cyl(f"Cruiser_PodHopperCap_{tag}", 0.28, 0.24, 0.12, 18, (cx, cy + 0.42, cz + 1.25), mats["steel"])
    add_box(f"Cruiser_PodHopperBar_{tag}", (0.42, 0.06, 0.05), (cx, cy + 0.42, cz + 1.33), mats["gold"], bevel=0.01)
    add_cyl(f"Cruiser_PodCopperPipe_{tag}", 0.075, 0.075, 1.95, 12, (cx, cy - 0.58, cz + 1.14), mats["copper"], rot=(math.pi * 0.5, 0, 0))

    # Ventral slag hatch
    add_box(f"Cruiser_PodSlagHatch_{tag}", (0.72, 1.15, 0.12), (cx, cy - 0.1, cz - 1.14), mats["dark"], bevel=0.02)

    # Rear lathed converging-diverging magnetic ion bell nozzle + dual coils + cooling fins + deeply recessed throat
    bell_prof = [
        (cy - 2.34, 0.90),
        (cy - 2.58, 0.56),
        (cy - 2.90, 0.66),
        (cy - 3.38, 0.96),
        (cy - 3.42, 0.88),
        (cy - 2.72, 0.52),
    ]
    add_lathe_y(f"Cruiser_PodIonBell_{tag}", bell_prof, mats["dark"], segs=28, loc=(cx, 0.0, cz))
    add_cyl(f"Cruiser_PodCoilA_{tag}", 0.74, 0.74, 0.16, 24, (cx, cy - 2.68, cz), mats["copper"], rot=(math.pi * 0.5, 0, 0))
    add_cyl(f"Cruiser_PodCoilB_{tag}", 0.85, 0.85, 0.14, 24, (cx, cy - 2.98, cz), mats["gold"], rot=(math.pi * 0.5, 0, 0))
    for fi in range(6):
        fa = 2.0 * math.pi * fi / 6.0
        add_box(f"Cruiser_PodBellFin_{tag}_{fi}", (0.06, 0.75, 0.18),
                (cx + 0.86 * math.cos(fa), cy - 2.95, cz + 0.86 * math.sin(fa)),
                mats["steel"], bevel=0.01, rot=(0, -fa, 0))
    # Deeply recessed plasma throat (>= 15cm inside bell lip -> zero Z-fighting)
    add_cyl(f"Cruiser_PodIonGlow_{tag}", 0.46, 0.38, 0.16, 24, (cx, cy - 2.58, cz), mats["thruster"], rot=(math.pi * 0.5, 0, 0))


def build_wings_and_tail(mats):
    wing_specs = [
        ("FL", -1, +5.2, 2.25, 7.8),
        ("FR", +1, +5.2, 2.25, 7.8),
        ("RL", -1, -6.4, 2.05, 8.4),
        ("RR", +1, -6.4, 2.05, 8.4),
    ]
    for (tag, side, wy, wz, span) in wing_specs:
        bm = bmesh.new()
        x0, x1 = side * 3.55, side * (span + 0.12)
        y_sweep = -0.35
        pts_bot = [(x0, wy + 1.20, wz - 0.18), (x0, wy - 1.20, wz - 0.16),
                   (x1, wy + y_sweep - 0.80, wz - 0.11), (x1, wy + y_sweep + 0.80, wz - 0.13)]
        pts_top = [(x0, wy + 1.20, wz + 0.18), (x0, wy - 1.20, wz + 0.16),
                   (x1, wy + y_sweep - 0.80, wz + 0.11), (x1, wy + y_sweep + 0.80, wz + 0.13)]
        vb = [bm.verts.new(p) for p in pts_bot]
        vt = [bm.verts.new(p) for p in pts_top]
        bm.faces.new(vt)
        bm.faces.new(list(reversed(vb)))
        for k in range(4):
            nk = (k + 1) % 4
            bm.faces.new((vb[k], vb[nk], vt[nk], vt[k]))
        link_mesh(f"Cruiser_Wing_{tag}", bm, mats["hull"], smooth=False)

        add_box(f"Cruiser_WingRoot_{tag}", (0.82, 2.68, 0.68), (side * 3.75, wy, wz), mats["dark"], bevel=0.05)

        # External pressurized copper sand-feed pipe from hull flank into pod hopper
        pod_x = side * span
        add_pipe(f"Cruiser_WingFeedPipe_{tag}", [
            (side * 3.65, wy + 0.45, wz + 0.42),
            (side * 4.40, wy + 0.35, wz + 0.42),
            (pod_x - side * 0.45, wy + 0.22, wz + 0.96),
            (pod_x, wy + 0.17, wz + 1.04),
        ], 0.085, mats["copper"])

        build_reactor_pod(tag, pod_x, wy - 0.25, wz - 0.18, side, mats)

        # Nav light on upper-outer pod fin
        nav_mat = mats["nav_red"] if side < 0 else mats["nav_green"]
        add_box(f"Cruiser_NavFin_{tag}", (0.38, 0.52, 0.09),
                (pod_x + side * 1.14, wy - 0.25, wz + 0.48), mats["dark"], bevel=0.01)
        add_cyl(f"Cruiser_NavLight_{tag}", 0.10, 0.10, 0.22, 12,
                (pod_x + side * 1.32, wy - 0.25, wz + 0.48), nav_mat, rot=(math.pi * 0.5, 0, 0))

    # Cruciform tail stabilizers
    tcz = ENVELOPE_CZ + 0.25
    add_box("Cruiser_Tail_Dorsal", (0.24, 3.9, 3.5), (0.0, -15.2, tcz + 2.35), mats["hull"], bevel=0.04, rot=(-0.24, 0, 0))
    add_box("Cruiser_Tail_DorsalRed", (0.27, 3.2, 0.44), (0.0, -15.3, tcz + 3.45), mats["red"], bevel=0.02, rot=(-0.24, 0, 0))
    add_box("Cruiser_Tail_DorsalGold", (0.27, 2.9, 0.18), (0.0, -15.2, tcz + 3.05), mats["gold"], bevel=0.01, rot=(-0.24, 0, 0))
    add_box("Cruiser_Tail_RudderActuator", (0.32, 0.75, 0.34), (0.0, -16.75, tcz + 1.85), mats["dark"], bevel=0.02)
    add_cyl("Cruiser_Tail_Strobe", 0.16, 0.16, 0.28, 16, (0.0, -16.28, tcz + 4.20), mats["strobe"])

    add_box("Cruiser_Tail_Ventral", (0.22, 3.3, 2.2), (0.0, -15.0, tcz - 1.85), mats["dark"], bevel=0.04, rot=(0.20, 0, 0))
    for side in (-1, 1):
        add_box(f"Cruiser_Tail_Horiz_{side}", (3.9, 2.8, 0.24),
                (side * 2.68, -15.2, tcz), mats["hull"], bevel=0.04, rot=(0, 0, side * -0.14))
        add_box(f"Cruiser_Tail_Trim_{side}", (3.4, 0.12, 0.26),
                (side * 2.68, -16.3, tcz), mats["dark"], bevel=0.01, rot=(0, 0, side * -0.14))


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
                uv_layer[li].uv = (u * 0.45, v * 0.45)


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
    print(f"CRUISER_FBX_EXPORT_OK meshes={len(meshes)} tris={tris} path={FBX_OUT}", flush=True)


def render_qa_shots(scene):
    os.makedirs(QA_DIR, exist_ok=True)
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    scene.cycles.samples = 16
    scene.cycles.use_denoising = False
    scene.cycles.max_bounces = 2
    scene.render.resolution_x = 1280
    scene.render.resolution_y = 720
    scene.render.image_settings.file_format = 'PNG'

    world = bpy.data.worlds.new("QAWorld")
    scene.world = world
    world.use_nodes = True
    nt = world.node_tree
    bg = nt.nodes.get("Background")

    sun_data = bpy.data.lights.new("QASun", type='SUN')
    sun = bpy.data.objects.new("QASun", sun_data)
    bpy.context.collection.objects.link(sun)

    cam_data = bpy.data.cameras.new("QACam")
    cam_data.lens = 36.0
    cam = bpy.data.objects.new("QACam", cam_data)
    bpy.context.collection.objects.link(cam)
    scene.camera = cam

    def look_at(pos, target):
        cam.location = Vector(pos)
        direction = Vector(target) - cam.location
        cam.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()

    shots = [
        ("c01_front34.png", (25.5, 27.5, 12.8), (0.0, 0.5, 1.8), (0.62, 0.74, 0.90), 0.95, 3.2, (0.65, 0.35, -0.8)),
        ("c02_rear34.png", (-24.5, -27.5, 11.8), (0.0, -1.5, 2.0), (0.62, 0.74, 0.90), 0.95, 3.2, (0.65, 0.35, -0.8)),
        ("c03_reactor_pod_closeup.png", (14.2, 1.5, 4.2), (7.8, 4.9, 2.1), (0.58, 0.70, 0.86), 0.9, 2.8, (0.7, 0.4, -0.7)),
        ("c04_bridge_closeup.png", (5.8, 16.2, 1.2), (0.0, 9.8, -0.2), (0.58, 0.70, 0.86), 0.9, 2.8, (0.7, 0.4, -0.7)),
        ("c05_dusk_lighting.png", (23.5, 23.5, 8.8), (0.0, 0.0, 1.6), (0.14, 0.16, 0.28), 0.35, 0.9, (0.3, 0.85, -0.35)),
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
    build_envelope(mats)
    build_gondola(mats)
    build_wings_and_tail(mats)
    bpy.context.view_layer.update()
    generate_box_uvs()
    export_fbx()
    render_qa_shots(scene)


if __name__ == "__main__":
    main()
