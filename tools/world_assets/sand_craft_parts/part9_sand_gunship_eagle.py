"""
Part 9 (Clean-Slate Monolithic Warship Rebuild):
5 星边防军独立重装炮艇「沙雕号」（2073 · 2 代半独立军用 / WF_SandGunship_Eagle.fbx）

Design Philosophy:
- Monolithic, functionally logical, weathered heavy-steel Border Guard armored gunboat.
- Zero scattered red blocks, zero kitbashed box clutter, zero plastic flat shading.
- Anti-plastic Cycles PBR shader graph: AmbientOcclusion cavity grime + 3D multi-scale Noise
  roughness/bump + Pointiness edge wear.
- Five cohesive assemblies:
  1. Continuous 10-station monolithic faceted warship hull (deep-V boat bottom + chine + tumblehome flanks + foredeck)
  2. Continuous armored superstructure spine (forward command bridge + mid barbette + aft silica-sand bunker & sensor mast)
  3. Commanding twin-barrel super-heavy electromagnetic sand-cannon turret
  4. Twin deeply integrated flank US-25M propulsion nacelles (intake -> silica reactor window & copper feed -> shrouded nozzles)
  5. Flush retractable 4-leg hydraulic landing gear (Eagle_GearLeg_{R|L}_{F|R})

Coordinate frame: +Y Forward, +Z Up, +X Right.
"""

import math
import os
import bpy
import bmesh
from mathutils import Vector

PROJECT_ROOT = r"D:\Unity Project\RailwayRenaissance"
FBX_OUT = os.path.join(PROJECT_ROOT, "Assets", "Resources", "Models", "World", "WF_SandGunship_Eagle.fbx")
LIVERY_TEX_PATH = os.path.join(PROJECT_ROOT, "Assets", "Resources", "Models", "World", "Textures", "Eagle", "Eagle_Hull_Livery_Albedo.png")
ARMOR_ALB_PATH = os.path.join(PROJECT_ROOT, "Assets", "Resources", "Models", "World", "Textures", "Eagle", "Eagle_Armor_Albedo.png")
ARMOR_RGH_PATH = os.path.join(PROJECT_ROOT, "Assets", "Resources", "Models", "World", "Textures", "Eagle", "Eagle_Armor_Roughness.png")
ARMOR_BMP_PATH = os.path.join(PROJECT_ROOT, "Assets", "Resources", "Models", "World", "Textures", "Eagle", "Eagle_Armor_Bump.png")
QA_DIR = r"C:\Users\Oe_Lee\.gemini\antigravity\brain\7ceaf691-8463-46c6-9bc6-6809dfe206be\sand_eagle_part9"

# 10-station monolithic warship hull profile:
# (y, w_chine, z_chine, w_mid, z_mid, w_deck, z_deck, z_keel, z_crown)
HULL_STATIONS = [
    (-4.20, 1.04, -0.34, 1.24,  0.10, 0.96, 0.56, -0.62, 0.62),
    (-3.30, 1.38, -0.44, 1.62,  0.08, 1.28, 0.64, -0.82, 0.72),
    (-2.00, 1.54, -0.50, 1.72,  0.08, 1.38, 0.68, -0.96, 0.76),
    (-0.50, 1.56, -0.52, 1.72,  0.08, 1.38, 0.70, -1.00, 0.78),
    ( 1.00, 1.52, -0.50, 1.68,  0.06, 1.32, 0.68, -0.96, 0.76),
    ( 3.10, 1.08, -0.36, 1.18, -0.04, 0.84, 0.48, -0.70, 0.56),
    ( 3.75, 0.74, -0.26, 0.82, -0.08, 0.56, 0.34, -0.50, 0.42),
    ( 4.18, 0.42, -0.18, 0.46, -0.10, 0.32, 0.22, -0.32, 0.28),
    ( 4.35, 0.22, -0.12, 0.24, -0.08, 0.16, 0.14, -0.20, 0.18),
]


def sample_hull(yq):
    st = HULL_STATIONS
    if yq <= st[0][0]:
        return st[0][1:]
    if yq >= st[-1][0]:
        return st[-1][1:]
    for i in range(len(st) - 1):
        y0, y1 = st[i][0], st[i + 1][0]
        if y0 <= yq <= y1:
            t = (yq - y0) / max(1e-6, y1 - y0)
            return tuple(st[i][k] + (st[i + 1][k] - st[i][k]) * t for k in range(1, len(st[i])))
    return st[-1][1:]


def reset_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = 'METRIC'
    scene.unit_settings.scale_length = 1.0
    return scene


def make_emissive_or_simple_mat(name, base_col, metallic=0.38, roughness=0.42, emission=None, emission_strength=0.0, alpha=1.0):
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


def _wire_ao_noise_wear(nt, bsdf, base_col_socket, metallic_val, rough_min=0.34, rough_max=0.76, bump_str=0.22, edge_wear=0.24):
    """Anti-plastic multi-layer Cycles shader:
    1) AmbientOcclusion cavity grime into Base Color
    2) Pointiness bare-metal edge wear on sharp 3D bevels
    3) Multi-scale 3D Noise modulating Roughness + micro-cast-steel Bump
    """
    tex_coord = nt.nodes.new("ShaderNodeTexCoord")

    # 1. Cavity AO grime
    ao = nt.nodes.new("ShaderNodeAmbientOcclusion")
    ao.samples = 16
    ao.only_local = True
    ao.inputs["Distance"].default_value = 0.55
    ao_ramp = nt.nodes.new("ShaderNodeValToRGB")
    ao_ramp.color_ramp.elements[0].position = 0.15
    ao_ramp.color_ramp.elements[0].color = (0.48, 0.50, 0.52, 1.0)
    ao_ramp.color_ramp.elements[1].position = 0.85
    ao_ramp.color_ramp.elements[1].color = (1.0, 1.0, 1.0, 1.0)
    nt.links.new(ao.outputs["AO"], ao_ramp.inputs["Fac"])

    ao_mul = nt.nodes.new("ShaderNodeMix")
    ao_mul.data_type = 'RGBA'
    ao_mul.blend_type = 'MULTIPLY'
    ao_mul.inputs[0].default_value = 0.88
    nt.links.new(base_col_socket, ao_mul.inputs[6])
    nt.links.new(ao_ramp.outputs["Color"], ao_mul.inputs[7])

    # 2. Pointiness bare-metal edge wear along bevels
    geom = nt.nodes.new("ShaderNodeNewGeometry")
    edge_ramp = nt.nodes.new("ShaderNodeValToRGB")
    edge_ramp.color_ramp.elements[0].position = 0.53
    edge_ramp.color_ramp.elements[0].color = (0.0, 0.0, 0.0, 1.0)
    edge_ramp.color_ramp.elements[1].position = 0.62
    edge_ramp.color_ramp.elements[1].color = (1.0, 1.0, 1.0, 1.0)
    nt.links.new(geom.outputs["Pointiness"], edge_ramp.inputs["Fac"])

    wear_mix = nt.nodes.new("ShaderNodeMix")
    wear_mix.data_type = 'RGBA'
    wear_mix.blend_type = 'MIX'
    wear_fac = nt.nodes.new("ShaderNodeMath")
    wear_fac.operation = 'MULTIPLY'
    wear_fac.inputs[1].default_value = edge_wear
    nt.links.new(edge_ramp.outputs["Color"], wear_fac.inputs[0])
    nt.links.new(wear_fac.outputs["Value"], wear_mix.inputs[0])
    nt.links.new(ao_mul.outputs[2], wear_mix.inputs[6])
    wear_mix.inputs[7].default_value = (0.44, 0.47, 0.50, 1.0)
    nt.links.new(wear_mix.outputs[2], bsdf.inputs["Base Color"])

    # 3. Multi-scale 3D object-space noise for roughness & cast-steel micro-bump
    noise_macro = nt.nodes.new("ShaderNodeTexNoise")
    noise_macro.inputs["Scale"].default_value = 4.5
    noise_macro.inputs["Detail"].default_value = 6.0
    noise_macro.inputs["Roughness"].default_value = 0.65
    nt.links.new(tex_coord.outputs["Object"], noise_macro.inputs["Vector"])

    noise_micro = nt.nodes.new("ShaderNodeTexNoise")
    noise_micro.inputs["Scale"].default_value = 18.0
    noise_micro.inputs["Detail"].default_value = 8.0
    nt.links.new(tex_coord.outputs["Object"], noise_micro.inputs["Vector"])

    rgh_map = nt.nodes.new("ShaderNodeMapRange")
    rgh_map.inputs["From Min"].default_value = 0.25
    rgh_map.inputs["From Max"].default_value = 0.78
    rgh_map.inputs["To Min"].default_value = rough_min
    rgh_map.inputs["To Max"].default_value = rough_max
    nt.links.new(noise_macro.outputs["Fac"], rgh_map.inputs["Value"])
    nt.links.new(rgh_map.outputs["Result"], bsdf.inputs["Roughness"])

    bsdf.inputs["Metallic"].default_value = metallic_val
    if "Specular IOR Level" in bsdf.inputs:
        bsdf.inputs["Specular IOR Level"].default_value = 0.35

    bump = nt.nodes.new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = bump_str
    bump.inputs["Distance"].default_value = 0.015
    nt.links.new(noise_micro.outputs["Fac"], bump.inputs["Height"])
    return bump


def make_warship_steel_mat(name, base_col, metallic=0.58, rough_min=0.36, rough_max=0.76, bump_str=0.22, edge_wear=0.24):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    if os.path.exists(ARMOR_ALB_PATH):
        alb = nt.nodes.new("ShaderNodeTexImage")
        alb.image = bpy.data.images.load(ARMOR_ALB_PATH)
        tint = nt.nodes.new("ShaderNodeMix")
        tint.data_type = 'RGBA'
        tint.blend_type = 'MULTIPLY'
        tint.inputs[0].default_value = 1.0
        tint.inputs[7].default_value = (*base_col, 1.0)
        nt.links.new(alb.outputs["Color"], tint.inputs[6])
        col_socket = tint.outputs[2]
    else:
        rgb = nt.nodes.new("ShaderNodeRGB")
        rgb.outputs[0].default_value = (*base_col, 1.0)
        col_socket = rgb.outputs[0]

    micro_bump = _wire_ao_noise_wear(nt, bsdf, col_socket, metallic, rough_min, rough_max, bump_str, edge_wear)

    if os.path.exists(ARMOR_BMP_PATH):
        bmp_tex = nt.nodes.new("ShaderNodeTexImage")
        bmp_tex.image = bpy.data.images.load(ARMOR_BMP_PATH)
        bmp_tex.image.colorspace_settings.name = 'Non-Color'
        seam_bump = nt.nodes.new("ShaderNodeBump")
        seam_bump.inputs["Strength"].default_value = 0.42
        seam_bump.inputs["Distance"].default_value = 0.02
        nt.links.new(bmp_tex.outputs["Color"], seam_bump.inputs["Height"])
        nt.links.new(micro_bump.outputs["Normal"], seam_bump.inputs["Normal"])
        nt.links.new(seam_bump.outputs["Normal"], bsdf.inputs["Normal"])
    else:
        nt.links.new(micro_bump.outputs["Normal"], bsdf.inputs["Normal"])

    return mat


def make_livery_mat(name, tex_path):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    if os.path.exists(tex_path):
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = bpy.data.images.load(tex_path)
        col_socket = tex.outputs["Color"]
    else:
        rgb = nt.nodes.new("ShaderNodeRGB")
        rgb.outputs[0].default_value = (0.15, 0.18, 0.20, 1.0)
        col_socket = rgb.outputs[0]

    micro_bump = _wire_ao_noise_wear(nt, bsdf, col_socket, metallic_val=0.12, rough_min=0.48, rough_max=0.78, bump_str=0.18, edge_wear=0.16)
    nt.links.new(micro_bump.outputs["Normal"], bsdf.inputs["Normal"])
    return mat


def build_materials():
    return {
        "livery": make_livery_mat("hull_eagle_livery", LIVERY_TEX_PATH),
        "hull_primary": make_warship_steel_mat("hull_naval_slate", (0.26, 0.31, 0.29), metallic=0.14, rough_min=0.48, rough_max=0.78, bump_str=0.30, edge_wear=0.32),
        "hull_deck": make_warship_steel_mat("hull_deck_steel", (0.44, 0.48, 0.46), metallic=0.12, rough_min=0.50, rough_max=0.80, bump_str=0.28, edge_wear=0.32),
        "hull_dark": make_warship_steel_mat("ext_dark_metal", (0.16, 0.18, 0.19), metallic=0.38, rough_min=0.42, rough_max=0.70, bump_str=0.26, edge_wear=0.26),
        "crimson": make_warship_steel_mat("trim_crimson_armor", (0.36, 0.055, 0.045), metallic=0.08, rough_min=0.48, rough_max=0.76, bump_str=0.26, edge_wear=0.22),
        "gold": make_emissive_or_simple_mat("trim_tactical_gold", (0.74, 0.56, 0.20), metallic=0.78, roughness=0.34),
        "steel": make_emissive_or_simple_mat("steel_bright", (0.44, 0.48, 0.52), metallic=0.88, roughness=0.28),
        "copper": make_emissive_or_simple_mat("copper_pipe", (0.62, 0.35, 0.18), metallic=0.86, roughness=0.32),
        "glass": make_emissive_or_simple_mat("glass_canopy", (0.04, 0.09, 0.11), metallic=0.22, roughness=0.06, alpha=0.48),
        "sand_amber": make_emissive_or_simple_mat("glow_sand_amber", (1.0, 0.60, 0.12), metallic=0.0, roughness=0.24,
                                                  emission=(1.0, 0.52, 0.08), emission_strength=6.5),
        "thruster": make_emissive_or_simple_mat("glow_thruster", (0.32, 0.86, 1.0), metallic=0.0, roughness=0.14,
                                                emission=(0.24, 0.82, 1.0), emission_strength=9.5),
        "searchlight": make_emissive_or_simple_mat("glow_headlight", (1.0, 0.96, 0.86), metallic=0.0, roughness=0.10,
                                                   emission=(1.0, 0.94, 0.80), emission_strength=16.0),
        "tac_red": make_emissive_or_simple_mat("glow_police_red", (1.0, 0.12, 0.06), metallic=0.0, roughness=0.2,
                                               emission=(1.0, 0.10, 0.05), emission_strength=7.5),
        "strobe": make_emissive_or_simple_mat("glow_radar_strobe", (1.0, 0.20, 0.08), metallic=0.0, roughness=0.2,
                                              emission=(1.0, 0.16, 0.06), emission_strength=7.0),
        "nav_red": make_emissive_or_simple_mat("glow_nav_red", (1.0, 0.14, 0.10), metallic=0.0, roughness=0.2,
                                               emission=(1.0, 0.12, 0.08), emission_strength=5.5),
        "nav_green": make_emissive_or_simple_mat("glow_nav_green", (0.14, 1.0, 0.36), metallic=0.0, roughness=0.2,
                                                 emission=(0.12, 1.0, 0.32), emission_strength=5.5),
    }


def link_obj(name, mesh, mat, loc=(0, 0, 0), rot=(0, 0, 0)):
    obj = bpy.data.objects.new(name, mesh)
    obj.location = loc
    obj.rotation_euler = rot
    if mat is not None:
        obj.data.materials.append(mat)
    bpy.context.collection.objects.link(obj)
    return obj


def add_box(name, size, loc, mat, bevel=0.0, seg=1, rot=(0, 0, 0), smooth=False):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=size, verts=bm.verts)
    if bevel > 0.0:
        bmesh.ops.bevel(bm, geom=bm.edges[:], offset=bevel, segments=seg, affect='EDGES', clamp_overlap=True)
    for f in bm.faces:
        f.smooth = smooth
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


def add_hollow_cyl(name, r_out, r_in, depth, seg, loc, mat, rot=(0, 0, 0), smooth=False):
    """Create a real thick-walled hollow tube/shroud with open interior bore (no cork-plug end caps)."""
    bm = bmesh.new()
    hz = depth * 0.5
    o_bot, o_top, i_bot, i_top = [], [], [], []
    for s in range(seg):
        ang = 2.0 * math.pi * s / seg
        ca, sa = math.cos(ang), math.sin(ang)
        o_bot.append(bm.verts.new((r_out * ca, r_out * sa, -hz)))
        o_top.append(bm.verts.new((r_out * ca, r_out * sa,  hz)))
        i_bot.append(bm.verts.new((r_in  * ca, r_in  * sa, -hz)))
        i_top.append(bm.verts.new((r_in  * ca, r_in  * sa,  hz)))
    for s in range(seg):
        sn = (s + 1) % seg
        bm.faces.new((o_bot[s], o_bot[sn], o_top[sn], o_top[s]))
        bm.faces.new((i_bot[sn], i_bot[s], i_top[s], i_top[sn]))
        bm.faces.new((o_top[s], o_top[sn], i_top[sn], i_top[s]))
        bm.faces.new((i_bot[s], i_bot[sn], o_bot[sn], o_bot[s]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    for f in bm.faces:
        f.smooth = smooth
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    return link_obj(name, mesh, mat, loc, rot)


def add_extruded_slab(name, poly_2d, z0, z1, mat, bevel=0.04, taper_top=0.90, rot=(0, 0, 0), z_slope_y=0.0):
    bm = bmesh.new()
    cx = sum(p[0] for p in poly_2d) / len(poly_2d)
    cy = sum(p[1] for p in poly_2d) / len(poly_2d)
    bot = [bm.verts.new((x, y, z0 + (y - cy) * z_slope_y)) for (x, y) in poly_2d]
    top = [bm.verts.new((cx + (x - cx) * taper_top, cy + (y - cy) * taper_top, z1 + (y - cy) * z_slope_y)) for (x, y) in poly_2d]
    bm.faces.new(list(reversed(bot)))
    bm.faces.new(top)
    n = len(poly_2d)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((bot[i], bot[j], top[j], top[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    if bevel > 0.0:
        bmesh.ops.bevel(bm, geom=bm.edges[:], offset=bevel, segments=1, affect='EDGES', clamp_overlap=True)
    for f in bm.faces:
        f.smooth = False
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    return link_obj(name, mesh, mat, (0, 0, 0), rot)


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


def generate_hull_livery_uv(obj):
    mesh = obj.data
    if not mesh.uv_layers:
        mesh.uv_layers.new(name="UVMap")
    uv_layer = mesh.uv_layers.active.data
    verts = mesh.vertices
    for poly in mesh.polygons:
        loop_uvs = []
        for li in poly.loop_indices:
            co = verts[mesh.loops[li].vertex_index].co
            u = max(0.0, min(1.0, (co.y + 4.25) / 8.65))
            ang = math.atan2(co.x, co.z - 0.0)
            v = 0.5 + ang / (2.0 * math.pi)
            loop_uvs.append((li, u, v))
        vs = [v for (_, _, v) in loop_uvs]
        wrap_fix = (max(vs) - min(vs)) > 0.5
        for (li, u, v) in loop_uvs:
            if wrap_fix and v < 0.5:
                v += 1.0
            uv_layer[li].uv = (u, v)


def build_monolithic_hull(mats):
    """Assembly 1: Continuous 10-station monolithic faceted warship hull
    (deep-V boat bottom + sharp chine + tumblehome flanks + sloped foredeck)."""
    bm = bmesh.new()
    rings = []
    for (y, wc, zc, wm, zm, wd, zd, zk, zcr) in HULL_STATIONS:
        # 8-point closed section counter-clockwise around +Y axis
        pts = [
            ( 0.0, y, zcr),   # 0: top deck crown
            ( wd,  y, zd),    # 1: stbd deck edge
            ( wm,  y, zm),    # 2: stbd shoulder/tumblehome
            ( wc,  y, zc),    # 3: stbd chine
            ( 0.0, y, zk),    # 4: V-hull keel
            (-wc,  y, zc),    # 5: port chine
            (-wm,  y, zm),    # 6: port shoulder/tumblehome
            (-wd,  y, zd),    # 7: port deck edge
        ]
        rings.append([bm.verts.new(p) for p in pts])

    n = 8
    for i in range(len(rings) - 1):
        r0, r1 = rings[i], rings[i + 1]
        for s in range(n):
            sn = (s + 1) % n
            bm.faces.new((r0[s], r0[sn], r1[sn], r1[s]))
    # Stern & bow caps
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    for f in bm.faces:
        f.smooth = False
    mesh = bpy.data.meshes.new("Eagle_MonolithicHull")
    bm.to_mesh(mesh)
    bm.free()
    hull_obj = link_obj("Eagle_MonolithicHull", mesh, mats["livery"])
    generate_hull_livery_uv(hull_obj)

    # Purposeful hull-integrated hardware:
    # 1) Forged-steel centerline bar-keel + 2 chine spray-rails
    add_pipe("Eagle_KeelBar", [(0.0, y, zk - 0.03) for (y, wc, zc, wm, zm, wd, zd, zk, zcr) in HULL_STATIONS], 0.085, 6, mats["hull_dark"])
    for side in (-1, 1):
        add_pipe(f"Eagle_ChineRail_{side}",
                 [(side * (wc + 0.02), y, zc) for (y, wc, zc, wm, zm, wd, zd, zk, zcr) in HULL_STATIONS[:-1]],
                 0.055, 6, mats["hull_primary"])

    # 2) Harmonious flush-tapered bow nose cap & tucked armored headlights
    add_extruded_slab("Eagle_BowNoseCap", [(-0.40, 3.82), (0.40, 3.82), (0.24, 4.32), (-0.24, 4.32)],
                      -0.12, 0.20, mats["hull_dark"], bevel=0.025, taper_top=0.80, z_slope_y=-0.10)
    add_box("Eagle_ChinBumper", (0.46, 0.12, 0.10), (0.0, 4.34, -0.09), mats["hull_primary"], bevel=0.02)
    for side in (-1, 1):
        # Twin recessed rectangular armored headlight bezels tucked flush into bow cheeks
        add_box(f"Eagle_BowLampBezel_{side}", (0.18, 0.18, 0.14), (side * 0.36, 3.98, 0.06),
                mats["hull_dark"], bevel=0.018, rot=(0.0, 0.0, side * -0.38))
        add_box(f"Eagle_BowLampLens_{side}", (0.13, 0.04, 0.09), (side * 0.38, 4.05, 0.06),
                mats["searchlight"], rot=(0.0, 0.0, side * -0.38))
        add_box(f"Eagle_BowLampGuard_{side}", (0.13, 0.03, 0.02), (side * 0.39, 4.06, 0.06),
                mats["steel"], rot=(0.0, 0.0, side * -0.38))

    add_cyl("Eagle_ChinEOBase", 0.18, 0.20, 0.12, 12, (0.0, 3.68, -0.44), mats["hull_dark"], smooth=False)
    add_cyl("Eagle_ChinEOBall", 0.13, 0.13, 0.18, 12, (0.0, 3.80, -0.48), mats["hull_primary"], rot=(math.pi * 0.46, 0, 0))
    add_cyl("Eagle_ChinEOLens", 0.075, 0.075, 0.04, 12, (0.0, 3.90, -0.48), mats["tac_red"], rot=(math.pi * 0.46, 0, 0))

    # Muscular 30mm Twin Chin Autocannon Turret (armored housing, side ammo drum, ventilated jackets, flash hiders)
    add_cyl("Eagle_ChinGunRing", 0.38, 0.42, 0.14, 14, (0.0, 2.98, -0.58), mats["hull_dark"], smooth=False)
    add_box("Eagle_ChinGunHousing", (0.56, 0.68, 0.30), (0.0, 3.06, -0.74), mats["hull_primary"], bevel=0.03)
    add_cyl("Eagle_ChinAmmoDrum", 0.18, 0.18, 0.20, 12, (-0.34, 2.98, -0.74), mats["hull_dark"], rot=(0.0, math.pi * 0.5, 0.0))
    for side in (-1, 1):
        add_box(f"Eagle_ChinJacket_{side}", (0.11, 0.54, 0.12), (side * 0.16, 3.64, -0.74), mats["hull_dark"], bevel=0.015)
        add_cyl(f"Eagle_ChinBarrel_{side}", 0.048, 0.042, 1.15, 12,
                (side * 0.16, 3.98, -0.74), mats["steel"], rot=(math.pi * 0.5, 0, 0))
        add_hollow_cyl(f"Eagle_ChinFlashHider_{side}", 0.056, 0.036, 0.18, 10,
                       (side * 0.16, 4.58, -0.74), mats["hull_dark"], rot=(math.pi * 0.5, 0, 0))

    # 3) Clean lower-flank armor skirt stopping cleanly at y=+0.42 BEFORE the boarding hatch at y=+0.88
    for side in (-1, 1):
        wc_a, zc_a, wm_a, _, _, _, _, _ = sample_hull(-3.35)
        wc_b, zc_b, wm_b, _, _, _, _, _ = sample_hull(0.42)
        skirt_poly = [
            (side * (wm_a - 0.06), -3.35), (side * (wm_a + 0.06), -3.35),
            (side * (wm_b + 0.06),  0.42), (side * (wm_b - 0.06),  0.42),
        ]
        if side < 0:
            skirt_poly = list(reversed(skirt_poly))
        add_extruded_slab(f"Eagle_FlankSkirtCont_{side}", skirt_poly, zc_b + 0.02, zc_b + 0.36,
                          mats["hull_primary"], bevel=0.03, taper_top=0.88, rot=(0, side * -0.14, 0))

        # Unobstructed flush armored crew boarding hatch seated cleanly outboard of shoulder crease (y = +0.88)
        _, zc_h, wm_h, _, _, _, _, _ = sample_hull(0.88)
        hx = side * (wm_h + 0.03)
        add_box(f"Eagle_BoardingHatchFrame_{side}", (0.06, 0.52, 0.54), (hx, 0.88, zc_h + 0.56),
                mats["hull_dark"], bevel=0.015, rot=(0, side * -0.22, 0))
        add_box(f"Eagle_BoardingHatchDoor_{side}", (0.05, 0.42, 0.44), (hx + side * 0.018, 0.88, zc_h + 0.56),
                mats["hull_deck"], bevel=0.012, rot=(0, side * -0.22, 0))
        add_box(f"Eagle_BoardingHandle_{side}", (0.04, 0.12, 0.03), (hx + side * 0.052, 0.72, zc_h + 0.54),
                mats["steel"], bevel=0.005, rot=(0, side * -0.22, 0))
        for hz_off in (-0.12, 0.12):
            add_cyl(f"Eagle_BoardingHinge_{side}_{hz_off}", 0.022, 0.022, 0.06, 8,
                    (hx + side * 0.032, 1.10, zc_h + 0.56 + hz_off), mats["steel"], rot=(0.0, 0.0, 0.0))
        for ri in range(3):
            add_box(f"Eagle_BoardingRung_{side}_{ri}", (0.05, 0.22, 0.026),
                    (side * (wm_h + 0.06), 0.88, zc_h + 0.06 + ri * 0.11), mats["steel"], bevel=0.005)

    # 4) Two flush recessed ventral hover-stabilizer louver grilles integrated into V-belly
    for vy in (1.25, -1.65):
        add_box(f"Eagle_VentralGridFrame_{vy}", (0.86, 0.92, 0.08), (0.0, vy, -0.94), mats["hull_dark"], bevel=0.015)
        for gi in range(4):
            add_box(f"Eagle_VentralGridVane_{vy}_{gi}", (0.74, 0.06, 0.05),
                    (0.0, vy - 0.30 + gi * 0.20, -0.97), mats["steel"], bevel=0.005)
        add_box(f"Eagle_VentralGridGlow_{vy}", (0.64, 0.72, 0.03), (0.0, vy, -0.92), mats["thruster"])

    # 5) Clean, cohesive armored stern transom with unoccluded hollow circular boost thruster
    add_extruded_slab("Eagle_SternBulkhead", [(-1.04, -4.38), (1.04, -4.38), (1.14, -4.16), (-1.14, -4.16)],
                      -0.34, 0.54, mats["hull_dark"], bevel=0.035, taper_top=0.90)
    add_extruded_slab("Eagle_SternDeckCowl", [(-1.08, -4.46), (1.08, -4.46), (1.18, -3.95), (-1.18, -3.95)],
                      0.50, 0.66, mats["hull_deck"], bevel=0.03, taper_top=0.90, z_slope_y=0.06)
    # Mounted cleanly aft of y=-4.38 so bulkhead never blocks the hollow nozzle interior
    add_cyl("Eagle_SternBoostCollar", 0.38, 0.38, 0.08, 24, (0.0, -4.42, 0.08), mats["hull_primary"], rot=(math.pi * 0.5, 0, 0))
    add_cyl("Eagle_SternBoostCoil", 0.35, 0.35, 0.05, 24, (0.0, -4.45, 0.08), mats["copper"], rot=(math.pi * 0.5, 0, 0))
    add_hollow_cyl("Eagle_SternBoostBell", 0.33, 0.25, 0.26, 24, (0.0, -4.53, 0.08),
                   mats["hull_dark"], rot=(math.pi * 0.5, 0, 0), smooth=True)
    add_cyl("Eagle_SternBoostBack", 0.26, 0.26, 0.04, 24, (0.0, -4.43, 0.08), mats["hull_dark"], rot=(math.pi * 0.5, 0, 0))
    add_cyl("Eagle_SternBoostCore", 0.22, 0.22, 0.04, 24, (0.0, -4.46, 0.08), mats["thruster"], rot=(math.pi * 0.5, 0, 0))
    for side in (-1, 1):
        add_box(f"Eagle_SternBumper_{side}", (0.22, 0.24, 0.56), (side * 0.88, -4.36, 0.08), mats["hull_primary"], bevel=0.03)
        fin_poly = [(side * 0.56, -4.10), (side * 0.70, -4.10), (side * 0.70, -2.75), (side * 0.56, -3.10)]
        if side < 0:
            fin_poly = list(reversed(fin_poly))
        add_extruded_slab(f"Eagle_SternSkeg_{side}", fin_poly, -0.92, -0.42, mats["hull_dark"], bevel=0.02, taper_top=0.88)


def build_superstructure_and_bridge(mats):
    """Assembly 2: Continuous armored superstructure spine:
    - Forward sloped command bridge (3-facet armored ballistic glass)
    - Mid reinforced circular gun-barbette
    - Aft fluidized silica-sand bunker + copper fill hatches + radiator louvers + sensor mast"""
    # Continuous base deckhouse spine
    spine_poly = [
        (-0.96, -3.55), (0.96, -3.55),
        (1.06, -1.50), (1.06, 0.55),
        (0.84, 1.98), (-0.84, 1.98),
        (-1.06, 0.55), (-1.06, -1.50),
    ]
    add_extruded_slab("Eagle_SuperstructureBase", spine_poly, 0.42, 1.02, mats["hull_primary"], bevel=0.05, taper_top=0.88)

    # 1. Forward Command Bridge (y = +0.55..+1.90)
    add_extruded_slab("Eagle_BridgeCrown", [(-0.74, 0.58), (0.74, 0.58), (0.58, 1.88), (-0.58, 1.88)],
                      1.00, 1.22, mats["hull_deck"], bevel=0.04, taper_top=0.86, z_slope_y=-0.06)
    add_box("Eagle_BridgeWindow", (1.22, 0.10, 0.13), (0.0, 1.88, 0.94), mats["glass"], bevel=0.01, rot=(0.24, 0, 0))
    add_box("Eagle_BridgeInteriorGlow", (1.00, 0.04, 0.05), (0.0, 1.80, 0.94), mats["thruster"])
    for mx in (-0.40, 0.0, 0.40):
        add_box(f"Eagle_BridgeMullion_{mx}", (0.06, 0.12, 0.18), (mx, 1.89, 0.94), mats["hull_dark"], bevel=0.008, rot=(0.24, 0, 0))

    # 2. Mid Reinforced Barbette (y = -0.55) sized for 5-star tactical heavy gunboat turret
    add_cyl("Eagle_TurretBarbette", 1.02, 1.10, 0.26, 24, (0.0, -0.55, 1.04), mats["hull_dark"], smooth=False)
    add_cyl("Eagle_TurretAzimuthRing", 1.04, 1.04, 0.055, 24, (0.0, -0.55, 1.18), mats["steel"], smooth=False)

    # Flush-angled 6-cell heavy VLS/missile launch bays with armored square cell hatches (zero protruding studs)
    for side in (-1, 1):
        add_box(f"Eagle_ShoulderVLS_{side}", (0.46, 1.38, 0.34), (side * 1.10, -0.50, 0.74),
                mats["hull_dark"], bevel=0.03, rot=(0, side * 0.24, 0))
        add_box(f"Eagle_ShoulderVLSStripe_{side}", (0.03, 1.30, 0.04), (side * 1.32, -0.50, 0.66),
                mats["crimson"], rot=(0, side * 0.24, 0))
        for ri in (-0.42, 0.0, 0.42):
            for ci in (-0.11, 0.11):
                cx = side * (1.12 + ci)
                cz = 0.905 - ci * 0.24
                add_box(f"Eagle_VLSTube_{side}_{ri}_{ci}", (0.15, 0.28, 0.030),
                        (cx, -0.50 + ri, cz), mats["hull_primary"], bevel=0.006, rot=(0, side * 0.24, 0))
                add_box(f"Eagle_VLSCap_{side}_{ri}_{ci}", (0.11, 0.22, 0.018),
                        (cx + side * 0.004, -0.50 + ri, cz + 0.012), mats["hull_dark"], bevel=0.004, rot=(0, side * 0.24, 0))
        # Recessed mechanical cooling louver strip on mid superstructure flank below VLS bay
        add_box(f"Eagle_SuperLouverBox_{side}", (0.08, 1.35, 0.12), (side * 1.04, -0.90, 0.76), mats["hull_dark"], bevel=0.015)
        for li in range(5):
            add_box(f"Eagle_SuperLouverSlat_{side}_{li}", (0.05, 0.18, 0.06),
                    (side * 1.07, -1.42 + li * 0.26, 0.76), mats["steel"], bevel=0.005)

    # 3. Aft Fluidized Silica-Sand Bunker (y = -3.45..-1.55) + compact aft CIWS pods
    add_extruded_slab("Eagle_SilicaBunkerTop", [(-0.76, -3.42), (0.76, -3.42), (0.82, -1.62), (-0.82, -1.62)],
                      1.00, 1.12, mats["hull_deck"], bevel=0.03, taper_top=0.90)
    for side in (-1, 1):
        # Twin heavy bolted copper silica-sand fill hatches
        add_cyl(f"Eagle_BunkerHatchRing_{side}", 0.20, 0.22, 0.06, 12, (side * 0.42, -2.05, 1.14), mats["hull_dark"], smooth=False)
        add_cyl(f"Eagle_BunkerHatchCap_{side}", 0.14, 0.14, 0.05, 12, (side * 0.42, -2.05, 1.18), mats["copper"], smooth=False)
        # Twin recessed dark louvered cooling radiator bays
        add_box(f"Eagle_BunkerRadiator_{side}", (0.44, 0.92, 0.08), (side * 0.44, -2.85, 1.11), mats["hull_dark"], bevel=0.015)
        for ri in range(5):
            add_box(f"Eagle_BunkerRadSlat_{side}_{ri}", (0.34, 0.06, 0.04),
                    (side * 0.44, -3.18 + ri * 0.165, 1.15), mats["steel"], bevel=0.004, rot=(0.24, 0, 0))
        # Detailed angular Remote Weapon Station (RWS/CIWS) pods on aft deck shoulders
        add_cyl(f"Eagle_CIWSBase_{side}", 0.22, 0.24, 0.09, 12, (side * 0.90, -3.20, 0.88), mats["hull_dark"], smooth=False)
        add_box(f"Eagle_CIWSTurret_{side}", (0.28, 0.38, 0.22), (side * 0.90, -3.20, 1.02), mats["hull_deck"], bevel=0.025)
        add_box(f"Eagle_CIWSAmmo_{side}", (0.12, 0.26, 0.16), (side * (0.90 + side * 0.16), -3.18, 1.02), mats["hull_primary"], bevel=0.015)
        add_box(f"Eagle_CIWSSensor_{side}", (0.10, 0.14, 0.12), (side * (0.90 - side * 0.14), -3.26, 1.04), mats["hull_dark"], bevel=0.01)
        for bx in (-0.05, 0.05):
            add_cyl(f"Eagle_CIWSBarrel_{side}_{bx}", 0.022, 0.018, 0.56, 10,
                    (side * 0.90 + bx, -3.52, 1.03), mats["steel"], rot=(math.pi * 0.5, 0, 0))
            add_hollow_cyl(f"Eagle_CIWSFlash_{side}_{bx}", 0.028, 0.016, 0.10, 8,
                           (side * 0.90 + bx, -3.82, 1.03), mats["hull_dark"], rot=(math.pi * 0.5, 0, 0))

    # 4. Detailed angled stealth naval sensor/comms mast on starboard aft deck
    add_box("Eagle_MastBase", (0.28, 0.56, 0.26), (0.48, -3.05, 1.24), mats["hull_dark"], bevel=0.025)
    add_extruded_slab("Eagle_MastTower", [(0.40, -3.28), (0.56, -3.28), (0.54, -2.86), (0.42, -2.86)],
                      1.34, 1.82, mats["hull_primary"], bevel=0.02, taper_top=0.76, z_slope_y=0.06)
    add_box("Eagle_MastRadarBarMain", (0.72, 0.10, 0.10), (0.48, -3.14, 1.76), mats["hull_deck"], bevel=0.015)
    add_box("Eagle_MastRadarGrid", (0.64, 0.04, 0.07), (0.48, -3.08, 1.76), mats["steel"])
    add_box("Eagle_MastRadarBarSub", (0.42, 0.08, 0.06), (0.48, -3.12, 1.62), mats["hull_dark"], bevel=0.01)
    add_cyl("Eagle_MastSatcom", 0.11, 0.09, 0.08, 12, (0.48, -2.96, 1.84), mats["hull_deck"], smooth=False)
    add_cyl("Eagle_MastStrobe", 0.042, 0.042, 0.06, 10, (0.48, -3.14, 1.85), mats["strobe"])
    for side in (-1, 1):
        add_cyl(f"Eagle_CommsWhip_{side}", 0.010, 0.004, 0.90, 8, (side * 0.56, -3.38, 1.44), mats["steel"], rot=(-0.18, 0, 0))


def build_main_cannon_turret(mats):
    """Assembly 3: Balanced 5-star Border Guard tactical heavy gunboat Twin-Barrel Sand-Cannon Battery."""
    ty, tz = -0.55, 1.30
    turret_poly = [
        (-0.94, ty - 1.14), (0.94, ty - 1.14),
        (1.06, ty - 0.24), (0.84, ty + 0.88),
        (-0.84, ty + 0.88), (-1.06, ty - 0.24),
    ]
    add_extruded_slab("Eagle_MainTurretBody", turret_poly, tz - 0.12, tz + 0.34, mats["hull_deck"], bevel=0.06, taper_top=0.84)
    add_box("Eagle_TurretRoofPlate", (1.24, 1.38, 0.08), (0.0, ty - 0.10, tz + 0.36), mats["hull_primary"], bevel=0.025)
    add_box("Eagle_TurretGoldTrim", (1.28, 0.10, 0.035), (0.0, ty + 0.46, tz + 0.37), mats["gold"])
    for side in (-1, 1):
        add_box(f"Eagle_TurretCheekCrimson_{side}", (0.12, 0.96, 0.15), (side * 0.95, ty - 0.30, tz + 0.14), mats["crimson"], bevel=0.02)

    # Armored aft capacitor bustle with twin copper drums & radiator fins
    add_box("Eagle_TurretBustle", (1.36, 0.44, 0.34), (0.0, ty - 1.22, tz + 0.12), mats["hull_dark"], bevel=0.03)
    for side in (-1, 1):
        add_cyl(f"Eagle_TurretCapacitor_{side}", 0.145, 0.145, 0.40, 14,
                (side * 0.42, ty - 1.30, tz + 0.14), mats["copper"], rot=(0.0, math.pi * 0.5, 0.0))
        for fi in range(3):
            add_box(f"Eagle_TurretBustleFin_{side}_{fi}", (0.04, 0.34, 0.24),
                    (side * (0.12 + fi * 0.08), ty - 1.36, tz + 0.14), mats["steel"], bevel=0.005)

    # Heavy elevation mantlet cradle + steel trunnion caps
    add_box("Eagle_GunMantlet", (1.06, 0.48, 0.44), (0.0, ty + 0.88, tz + 0.15), mats["hull_dark"], bevel=0.04)
    for side in (-1, 1):
        add_cyl(f"Eagle_TrunnionCap_{side}", 0.16, 0.16, 0.11, 14,
                (side * 0.58, ty + 0.88, tz + 0.15), mats["steel"], rot=(0.0, math.pi * 0.5, 0.0))

    # Balanced Twin 3.25 m Heavy Barrels (x = ±0.30 m, pitched +3.0° upward, ending cleanly at prow y ≈ +3.85 m)
    pitch = math.radians(3.0)
    b_oy, b_oz = ty + 0.90, tz + 0.16
    for side in (-1, 1):
        bx = side * 0.30
        def b_pos(d):
            return (bx, b_oy + d * math.cos(pitch), b_oz + d * math.sin(pitch))

        add_box(f"Eagle_RecoilCradle_{side}", (0.34, 0.90, 0.28), b_pos(0.42), mats["hull_primary"], bevel=0.025, rot=(pitch, 0, 0))
        for rx_off in (-0.10, 0.10):
            p_rec = b_pos(0.54)
            add_cyl(f"Eagle_Recuperator_{side}_{rx_off}", 0.048, 0.048, 1.08, 12,
                    (p_rec[0] + rx_off, p_rec[1], p_rec[2] - 0.15), mats["steel"], rot=(math.pi * 0.5 + pitch, 0, 0))

        # Continuous armored barrel & thermal shroud from mantlet into slotted open-bored muzzle brake
        add_cyl(f"Eagle_MainBarrel_{side}", 0.138, 0.124, 3.25, 18,
                b_pos(1.68), mats["steel"], rot=(math.pi * 0.5 + pitch, 0, 0))
        add_box(f"Eagle_BarrelJacketCont_{side}", (0.31, 2.38, 0.26), b_pos(1.62), mats["hull_dark"], bevel=0.025, rot=(pitch, 0, 0))
        add_box(f"Eagle_BarrelJacketMid_{side}", (0.28, 1.05, 0.29), b_pos(1.22), mats["hull_primary"], bevel=0.02, rot=(pitch, 0, 0))
        p_rail = b_pos(1.74)
        add_box(f"Eagle_BarrelRailGlow_{side}", (0.036, 2.26, 0.054),
                (p_rail[0] + side * 0.155, p_rail[1], p_rail[2]), mats["sand_amber"], rot=(pitch, 0, 0))

        for ci, c_dist in enumerate((0.86, 1.48, 2.10, 2.72)):
            add_cyl(f"Eagle_BarrelCoil_{side}_{ci}", 0.184, 0.184, 0.072, 18,
                    b_pos(c_dist), mats["copper"], rot=(math.pi * 0.5 + pitch, 0, 0))

        # True hollow open-bored multi-baffle muzzle brake (no solid cork plug!)
        add_box(f"Eagle_MuzzleBrake_{side}", (0.35, 0.52, 0.30), b_pos(3.38), mats["hull_dark"], bevel=0.03, rot=(pitch, 0, 0))
        add_box(f"Eagle_MuzzleBaffle_{side}", (0.38, 0.14, 0.22), b_pos(3.34), mats["steel"], bevel=0.012, rot=(pitch, 0, 0))
        add_hollow_cyl(f"Eagle_MuzzleBoreTube_{side}", 0.135, 0.102, 0.20, 16,
                       b_pos(3.60), mats["hull_dark"], rot=(math.pi * 0.5 + pitch, 0, 0), smooth=False)
        add_cyl(f"Eagle_MuzzleCore_{side}", 0.095, 0.095, 0.04, 16,
                b_pos(3.52), mats["sand_amber"], rot=(math.pi * 0.5 + pitch, 0, 0))

    # Coaxial autocannon + commander EO sight + smoke launchers
    add_cyl("Eagle_CoaxBarrel", 0.036, 0.030, 1.25, 10, (0.0, b_oy + 0.80, b_oz + 0.02), mats["steel"], rot=(math.pi * 0.5 + pitch, 0, 0))
    add_box("Eagle_TurretOptics", (0.24, 0.28, 0.18), (0.48, ty + 0.20, tz + 0.44), mats["hull_dark"], bevel=0.02)
    add_box("Eagle_TurretOpticLens", (0.15, 0.04, 0.085), (0.48, ty + 0.35, tz + 0.44), mats["tac_red"])
    for side in (-1, 1):
        for si in range(3):
            add_cyl(f"Eagle_SmokeTube_{side}_{si}", 0.034, 0.034, 0.18, 8,
                    (side * 1.02, ty + 0.14 - si * 0.14, tz + 0.12), mats["hull_dark"], rot=(0.55, side * -0.4, 0))


NACELLE_PIVOTS = []


def build_integrated_propulsion(mats):
    """Assembly 4: Twin articulated VTOL US-25M propulsion nacelles on heavy rotary trunnion pylons:
    - Fixed hull root fairing + forged-steel rotary trunnion axle (with coaxial copper sand-feed swivel)
    - Joined Eagle_NacellePivot_<R|L> with origin at rotary axle (side*2.18, -2.10, 0.04) so rotating +85 deg
      around local +X swings the aft twin ion nozzles straight down (-Z) for vertical hover/ascent."""
    for side in (-1, 1):
        px, py, pz = side * 2.18, -2.20, 0.04
        axle_y = -2.10
        # Fixed structural root fairing + rotary steel trunnion axle & bearing rings (stays on hull)
        add_box(f"Eagle_NacelleRootFairing_{side}", (0.58, 1.40, 0.50), (side * 1.44, axle_y, pz), mats["hull_dark"], bevel=0.04)
        add_cyl(f"Eagle_NacelleTrunnion_{side}", 0.28, 0.28, 0.56, 16,
                (side * 1.66, axle_y, pz), mats["steel"], rot=(0.0, math.pi * 0.5, 0.0))
        add_cyl(f"Eagle_TrunnionRing_{side}", 0.31, 0.31, 0.08, 16,
                (side * 1.78, axle_y, pz), mats["hull_dark"], rot=(0.0, math.pi * 0.5, 0.0))

        # Flanged copper sand-feed manifold routed cleanly into the coaxial rotary swivel port on the trunnion
        add_cyl(f"Eagle_FeedFlangeA_{side}", 0.08, 0.08, 0.08, 12, (side * 0.72, axle_y, 1.02), mats["steel"], rot=(0.0, math.pi * 0.5, 0.0))
        add_cyl(f"Eagle_FeedFlangeB_{side}", 0.09, 0.09, 0.08, 12, (side * 1.62, axle_y, pz + 0.28), mats["steel"])
        add_pipe(f"Eagle_FeedPipe_{side}",
                 [(side * 0.72, axle_y, 1.02),
                  (side * 1.22, axle_y, 1.02),
                  (side * 1.48, axle_y, 0.62),
                  (side * 1.62, axle_y, pz + 0.28)],
                 0.042, 8, mats["copper"])

        # Collect all moving nacelle parts to join into Eagle_NacellePivot_<R|L>
        parts = []
        nac_poly = [
            (px - side * 0.38, py - 1.85),
            (px + side * 0.44, py - 1.72),
            (px + side * 0.50, py + 0.90),
            (px + side * 0.30, py + 1.85),
            (px - side * 0.34, py + 1.80),
            (px - side * 0.40, py + 0.85),
        ]
        if side < 0:
            nac_poly = list(reversed(nac_poly))
        parts.append(add_extruded_slab(f"EN_Body_{side}", nac_poly, pz - 0.38, pz + 0.34, mats["hull_primary"], bevel=0.05, taper_top=0.88))
        parts.append(add_extruded_slab(f"EN_TopArmor_{side}", nac_poly, pz + 0.32, pz + 0.48, mats["hull_deck"], bevel=0.03, taper_top=0.86))

        # 1) Forward sloped louvered intake cowl
        parts.append(add_box(f"EN_Intake_{side}", (0.58, 0.38, 0.48), (px, py + 1.88, pz + 0.02), mats["hull_dark"], bevel=0.03, rot=(0.22, 0, 0)))
        for gi in range(3):
            parts.append(add_box(f"EN_IntakeSlit_{side}_{gi}", (0.44, 0.05, 0.07),
                                 (px, py + 2.06, pz - 0.08 + gi * 0.12), mats["steel"], bevel=0.005))

        # 1.5) Heavy bolted weathered crimson armor collar clamp + gold flange trim + armored blast-skirts
        parts.append(add_box(f"EN_Collar_{side}", (0.98, 0.30, 0.92), (px, py + 0.95, pz + 0.04), mats["crimson"], bevel=0.03))
        parts.append(add_box(f"EN_CollarTrim_{side}", (1.00, 0.06, 0.94), (px, py + 0.78, pz + 0.04), mats["gold"]))
        parts.append(add_box(f"EN_BlastSkirt_{side}", (0.14, 1.75, 0.30), (px + side * 0.46, py - 0.15, pz - 0.24), mats["hull_dark"], bevel=0.025))

        # 2) Mid recessed glowing amber fluidized silica-bed sight window
        wx_out = px + side * 0.48
        parts.append(add_box(f"EN_SilicaFrame_{side}", (0.08, 1.25, 0.22), (wx_out, py + 0.05, pz + 0.02), mats["hull_dark"], bevel=0.015))
        parts.append(add_box(f"EN_SilicaGlow_{side}", (0.04, 1.12, 0.12), (wx_out + side * 0.02, py + 0.05, pz + 0.02), mats["sand_amber"]))
        for bi in range(6):
            by = py - 0.40 + bi * 0.18
            parts.append(add_box(f"EN_SilicaBar_{side}_{bi}", (0.036, 0.030, 0.16),
                                 (wx_out + side * 0.032, by, pz + 0.02), mats["steel"], bevel=0.004))

        # 3) Open-mouthed hollow circular ion-thruster bells with copper coils
        nz_y = py - 1.84
        parts.append(add_box(f"EN_NozzleMount_{side}", (0.72, 0.26, 0.56), (px, nz_y + 0.24, pz + 0.02), mats["hull_dark"], bevel=0.03))
        for nx_off in (-0.21, 0.21):
            nx = px + nx_off
            parts.append(add_hollow_cyl(f"EN_NozzleBell_{side}_{nx_off}", 0.20, 0.15, 0.26, 24,
                                        (nx, nz_y - 0.14, pz + 0.02), mats["hull_dark"], rot=(math.pi * 0.5, 0, 0), smooth=True))
            parts.append(add_cyl(f"EN_NozzleBack_{side}_{nx_off}", 0.16, 0.16, 0.04, 24,
                                 (nx, nz_y - 0.03, pz + 0.02), mats["hull_dark"], rot=(math.pi * 0.5, 0, 0)))
            parts.append(add_cyl(f"EN_NozzleCore_{side}_{nx_off}", 0.135, 0.135, 0.04, 24,
                                 (nx, nz_y - 0.06, pz + 0.02), mats["thruster"], rot=(math.pi * 0.5, 0, 0)))
            for ci, cy in enumerate((nz_y - 0.05, nz_y - 0.13)):
                parts.append(add_cyl(f"EN_CopperCoil_{side}_{nx_off}_{ci}", 0.215, 0.215, 0.032, 24,
                                     (nx, cy, pz + 0.02), mats["copper"], rot=(math.pi * 0.5, 0, 0)))

        nav_mat = mats["nav_red"] if side < 0 else mats["nav_green"]
        parts.append(add_box(f"EN_NavLight_{side}", (0.05, 0.09, 0.05), (px + side * 0.30, py + 1.76, pz + 0.34), nav_mat))

        bpy.ops.object.select_all(action='DESELECT')
        for o in parts:
            o.select_set(True)
        bpy.context.view_layer.objects.active = parts[0]
        bpy.ops.object.join()
        piv = bpy.context.view_layer.objects.active
        piv.name = f"Eagle_NacellePivot_{'R' if side > 0 else 'L'}"
        piv.data.name = piv.name
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
        bpy.context.scene.cursor.location = (px, axle_y, pz)
        bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
        piv.select_set(False)
        NACELLE_PIVOTS.append((piv, side, px, axle_y, pz))


GEAR_LEGS = []


def build_retractable_landing_gear(mats):
    """Assembly 5: Flush retractable 4-leg hydraulic landing gear.
    Preserves exact mesh names Eagle_GearLeg_{R|L}_{F|R} and hinge-centered origins for SandCraftLandingGear.cs."""
    for side in (-1, 1):
        for ly, tag in ((2.00, "F"), (-2.25, "R")):
            hx, hz = side * 1.24, -0.32
            bay_x = side * (0.86 if tag == "F" else 1.00)
            add_box(f"Eagle_GearBay_{side}_{tag}", (0.42, 0.66, 0.22), (bay_x, ly, -0.36), mats["hull_dark"], bevel=0.02)
            parts = []
            parts.append(add_cyl(f"GL_Knuckle_{side}_{tag}", 0.12, 0.12, 0.36, 12, (hx, ly, hz), mats["steel"], rot=(math.pi / 2, 0, 0)))
            parts.append(add_box(f"GL_UpperArmor_{side}_{tag}", (0.22, 0.30, 0.48), (hx + side * 0.04, ly, hz - 0.25), mats["hull_primary"], bevel=0.025))
            parts.append(add_box(f"GL_ShinGuard_{side}_{tag}", (0.10, 0.26, 0.50), (hx + side * 0.13, ly, hz - 0.44), mats["hull_deck"], bevel=0.015))
            parts.append(add_cyl(f"GL_Piston_{side}_{tag}", 0.085, 0.080, 0.44, 10, (hx + side * 0.05, ly, hz - 0.64), mats["steel"]))
            parts.append(add_pipe(f"GL_Brace_{side}_{tag}", [(hx - side * 0.26, ly, hz + 0.04), (hx + side * 0.04, ly, hz - 0.48)], 0.048, 6, mats["hull_dark"]))
            parts.append(add_pipe(f"GL_Ram_{side}_{tag}", [(hx - side * 0.22, ly + 0.11, hz + 0.08), (hx + side * 0.06, ly + 0.11, hz - 0.40)], 0.032, 6, mats["copper"]))
            parts.append(add_box(f"GL_FootPad_{side}_{tag}", (0.46, 0.58, 0.11), (hx + side * 0.05, ly, hz - 0.88), mats["hull_dark"], bevel=0.025))
            for cy_off in (-0.26, 0.26):
                parts.append(add_box(f"GL_ToeClaw_{side}_{tag}_{cy_off}", (0.34, 0.12, 0.07),
                                     (hx + side * 0.05, ly + cy_off, hz - 0.91), mats["steel"], bevel=0.012))
            bpy.ops.object.select_all(action='DESELECT')
            for o in parts:
                o.select_set(True)
            bpy.context.view_layer.objects.active = parts[0]
            bpy.ops.object.join()
            leg = bpy.context.view_layer.objects.active
            leg.name = f"Eagle_GearLeg_{'R' if side > 0 else 'L'}_{tag}"
            leg.data.name = leg.name
            bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
            bpy.context.scene.cursor.location = (hx, ly, hz)
            bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
            leg.select_set(False)
            GEAR_LEGS.append((leg, side))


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
                uv_layer[li].uv = (u * 0.55, v * 0.55)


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
    print(f"EAGLE_FBX_EXPORT_OK meshes={len(meshes)} tris={tris} path={FBX_OUT}", flush=True)


def render_qa_shots(scene):
    os.makedirs(QA_DIR, exist_ok=True)
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    scene.cycles.samples = 36
    scene.cycles.use_denoising = True
    scene.cycles.max_bounces = 3
    scene.cycles.volume_bounces = 2
    scene.cycles.volume_step_rate = 0.5
    scene.cycles.volume_max_steps = 256
    try:
        scene.view_settings.view_transform = 'AgX'
        scene.view_settings.look = 'AgX - Medium High Contrast'
    except Exception:
        scene.view_settings.view_transform = 'Filmic'
    scene.render.resolution_x = 1280
    scene.render.resolution_y = 720
    scene.render.image_settings.file_format = 'PNG'

    world = bpy.data.worlds.new("QAWorld")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    sky_tex = world.node_tree.nodes.new("ShaderNodeTexSky")
    try:
        sky_tex.sky_type = 'MULTIPLE_SCATTERING'
    except Exception:
        sky_tex.sky_type = 'NISHITA'
    sky_tex.sun_disc = True
    sky_tex.sun_elevation = math.radians(28.0)
    sky_tex.sun_rotation = math.radians(42.0)
    sky_tex.air_density = 1.2
    if hasattr(sky_tex, "aerosol_density"):
        sky_tex.aerosol_density = 1.4
    elif hasattr(sky_tex, "dust_density"):
        sky_tex.dust_density = 1.4
    if hasattr(sky_tex, "ozone_density"):
        sky_tex.ozone_density = 1.0

    # Dramatic raking military studio key sun + cool rim light
    sun_data = bpy.data.lights.new("QASun", type='SUN')
    sun_data.angle = math.radians(4.5)
    sun = bpy.data.objects.new("QASun", sun_data)
    bpy.context.collection.objects.link(sun)

    rim_data = bpy.data.lights.new("QARimSun", type='SUN')
    rim_data.color = (0.76, 0.86, 1.0)
    rim_data.energy = 1.6
    rim_sun = bpy.data.objects.new("QARimSun", rim_data)
    rim_sun.rotation_euler = (-0.55, -0.45, 2.35)
    bpy.context.collection.objects.link(rim_sun)

    cam_data = bpy.data.cameras.new("QACam")
    cam_data.lens = 38.0
    cam = bpy.data.objects.new("QACam", cam_data)
    bpy.context.collection.objects.link(cam)
    scene.camera = cam

    def look_at(pos, target):
        cam.location = Vector(pos)
        cam.rotation_euler = (Vector(target) - cam.location).to_track_quat('-Z', 'Y').to_euler()

    s_lights = []
    for sx in (-0.42, 0.42):
        sd = bpy.data.lights.new(f"NL_Prow_{sx}", type='SPOT')
        sd.color = (1.0, 0.96, 0.84)
        sd.energy = 0.0
        sd.spot_size = math.radians(36.0)
        sd.spot_blend = 0.35
        so = bpy.data.objects.new(f"NL_Prow_{sx}", sd)
        so.location = (sx, 4.18, 0.14)
        so.rotation_euler = (math.radians(82), 0, 0)
        bpy.context.collection.objects.link(so)
        s_lights.append((sd, 340.0))

    shots = [
        ("e01_front34.png", (7.2, 8.2, 3.0), (0.0, 0.1, 0.32), (0.50, 0.56, 0.64), 0.62, 3.8, (0.68, 0.38, -0.78)),
        ("e02_rear34.png", (-7.2, -8.0, 3.0), (0.0, -0.4, 0.32), (0.50, 0.56, 0.64), 0.62, 3.8, (0.68, 0.38, -0.78)),
        ("e03_weapons_pod_closeup.png", (5.2, 2.0, 1.3), (1.6, -0.4, 0.30), (0.50, 0.56, 0.64), 0.62, 3.6, (0.7, 0.4, -0.7)),
        ("e04_cockpit_turret_closeup.png", (3.6, 5.0, 1.9), (0.0, 0.9, 0.95), (0.50, 0.56, 0.64), 0.62, 3.6, (0.7, 0.4, -0.7)),
        ("e05_night_lockon.png", (7.0, 7.6, 2.6), (0.0, 0.2, 0.28), (0.03, 0.04, 0.08), 0.16, 0.24, (0.3, 0.85, -0.35)),
        ("e06_underside.png", (6.5, 4.5, -3.4), (0.0, 0.0, -0.4), (0.50, 0.56, 0.64), 0.64, 3.6, (0.65, 0.35, 0.8)),
        ("e07_profile.png", (10.8, 0.2, -0.1), (0.0, 0.0, 0.05), (0.50, 0.56, 0.64), 0.62, 3.8, (0.68, 0.38, -0.78)),
        ("e08_gear_up.png", (8.8, 4.5, -1.4), (0.0, 0.0, -0.1), (0.50, 0.56, 0.64), 0.62, 3.6, (0.65, 0.35, -0.8)),
        ("e09_vtol_ascent.png", (9.2, 6.2, 1.4), (0.0, -0.4, 0.1), (0.26, 0.32, 0.40), 0.42, 3.6, (0.68, 0.38, -0.78)),
        ("e10_weapons_firing.png", (8.8, 8.2, 2.35), (0.2, 2.2, 0.85), (0.06, 0.09, 0.15), 0.28, 1.4, (0.62, 0.42, -0.68)),
        ("e11_daylight_vtol.png", (9.2, 6.2, 1.4), (0.0, -0.4, 0.1), (0.5, 0.6, 0.8), 1.0, 0.0, (0, 0, 0)),
        ("e12_daylight_weapons.png", (8.8, 8.2, 2.35), (0.2, 2.2, 0.85), (0.5, 0.6, 0.8), 1.0, 0.0, (0, 0, 0)),
    ]

    import random

    def make_vol_mach_plume_mat(name):
        """True 3D volumetric supersonic Mach-diamond thruster plume (NO surface shader)."""
        mat = bpy.data.materials.new(name)
        mat.use_nodes = True
        nt = mat.node_tree
        nt.nodes.clear()
        out = nt.nodes.new("ShaderNodeOutputMaterial")
        vol = nt.nodes.new("ShaderNodeVolumePrincipled")
        vol.inputs["Color"].default_value = (0.15, 0.45, 0.90, 1.0)
        vol.inputs["Anisotropy"].default_value = 0.35

        tc = nt.nodes.new("ShaderNodeTexCoord")
        # Map Generated [0,1]^3 -> centered [-1, 1] for X/Y, and t=[0,1] for Z
        sep = nt.nodes.new("ShaderNodeSeparateXYZ")
        nt.links.new(tc.outputs["Generated"], sep.inputs["Vector"])

        # Radial distance r = sqrt((gx-0.5)^2 + (gy-0.5)^2) * 2.0  (0 at axis, 1 at box face)
        sub_x = nt.nodes.new("ShaderNodeMath")
        sub_x.operation = 'SUBTRACT'
        sub_x.inputs[1].default_value = 0.5
        nt.links.new(sep.outputs["X"], sub_x.inputs[0])

        sub_y = nt.nodes.new("ShaderNodeMath")
        sub_y.operation = 'SUBTRACT'
        sub_y.inputs[1].default_value = 0.5
        nt.links.new(sep.outputs["Y"], sub_y.inputs[0])

        mul_x2 = nt.nodes.new("ShaderNodeMath")
        mul_x2.operation = 'MULTIPLY'
        nt.links.new(sub_x.outputs["Value"], mul_x2.inputs[0])
        nt.links.new(sub_x.outputs["Value"], mul_x2.inputs[1])

        mul_y2 = nt.nodes.new("ShaderNodeMath")
        mul_y2.operation = 'MULTIPLY'
        nt.links.new(sub_y.outputs["Value"], mul_y2.inputs[0])
        nt.links.new(sub_y.outputs["Value"], mul_y2.inputs[1])

        add_r2 = nt.nodes.new("ShaderNodeMath")
        add_r2.operation = 'ADD'
        nt.links.new(mul_x2.outputs["Value"], add_r2.inputs[0])
        nt.links.new(mul_y2.outputs["Value"], add_r2.inputs[1])

        sqrt_r = nt.nodes.new("ShaderNodeMath")
        sqrt_r.operation = 'SQRT'
        nt.links.new(add_r2.outputs["Value"], sqrt_r.inputs[0])

        r_norm = nt.nodes.new("ShaderNodeMath")
        r_norm.operation = 'MULTIPLY'
        r_norm.inputs[1].default_value = 2.0
        nt.links.new(sqrt_r.outputs["Value"], r_norm.inputs[0])

        # 3D stretched Noise for turbulent plume edge & tail breakup
        mp = nt.nodes.new("ShaderNodeMapping")
        mp.inputs["Scale"].default_value = (2.4, 2.4, 0.75)
        nt.links.new(tc.outputs["Generated"], mp.inputs["Vector"])

        noise = nt.nodes.new("ShaderNodeTexNoise")
        noise.inputs["Scale"].default_value = 6.5
        noise.inputs["Detail"].default_value = 9.0
        noise.inputs["Roughness"].default_value = 0.65
        noise.inputs["Distortion"].default_value = 1.15
        nt.links.new(mp.outputs["Vector"], noise.inputs["Vector"])

        # Smooth monotonic axial decay from nozzle lip (t=0 -> 1.0) to downstream (t=1 -> 0.0)
        one_minus_t = nt.nodes.new("ShaderNodeMath")
        one_minus_t.operation = 'SUBTRACT'
        one_minus_t.inputs[0].default_value = 1.0
        one_minus_t.use_clamp = True
        nt.links.new(sep.outputs["Z"], one_minus_t.inputs[1])

        shear_axial = nt.nodes.new("ShaderNodeMath")
        shear_axial.operation = 'POWER'
        shear_axial.inputs[1].default_value = 2.4
        nt.links.new(one_minus_t.outputs["Value"], shear_axial.inputs[0])

        mach_axial = nt.nodes.new("ShaderNodeMath")
        mach_axial.operation = 'POWER'
        mach_axial.inputs[1].default_value = 2.2
        nt.links.new(one_minus_t.outputs["Value"], mach_axial.inputs[0])

        # 4-5 closely-spaced shock diamonds starting at peak right at nozzle exit: pow(abs(cos(6*pi*t)), 4)
        t_mul = nt.nodes.new("ShaderNodeMath")
        t_mul.operation = 'MULTIPLY'
        t_mul.inputs[1].default_value = 18.85  # 6 * pi
        nt.links.new(sep.outputs["Z"], t_mul.inputs[0])

        t_cos = nt.nodes.new("ShaderNodeMath")
        t_cos.operation = 'COSINE'
        nt.links.new(t_mul.outputs["Value"], t_cos.inputs[0])

        cos_abs = nt.nodes.new("ShaderNodeMath")
        cos_abs.operation = 'ABSOLUTE'
        nt.links.new(t_cos.outputs["Value"], cos_abs.inputs[0])

        mach_pow = nt.nodes.new("ShaderNodeMath")
        mach_pow.operation = 'POWER'
        mach_pow.inputs[1].default_value = 4.0
        nt.links.new(cos_abs.outputs["Value"], mach_pow.inputs[0])

        # Slightly expanding turbulent outer shear layer: r_shear = r_norm - 0.14*t + (noise - 0.45)*0.46
        n_shift = nt.nodes.new("ShaderNodeMath")
        n_shift.operation = 'SUBTRACT'
        n_shift.inputs[1].default_value = 0.45
        nt.links.new(noise.outputs["Fac"], n_shift.inputs[0])

        n_scale = nt.nodes.new("ShaderNodeMath")
        n_scale.operation = 'MULTIPLY'
        n_scale.inputs[1].default_value = 0.46
        nt.links.new(n_shift.outputs["Value"], n_scale.inputs[0])

        t_expand = nt.nodes.new("ShaderNodeMath")
        t_expand.operation = 'MULTIPLY'
        t_expand.inputs[1].default_value = -0.14
        nt.links.new(sep.outputs["Z"], t_expand.inputs[0])

        r_plus_n = nt.nodes.new("ShaderNodeMath")
        r_plus_n.operation = 'ADD'
        nt.links.new(r_norm.outputs["Value"], r_plus_n.inputs[0])
        nt.links.new(n_scale.outputs["Value"], r_plus_n.inputs[1])

        r_shear = nt.nodes.new("ShaderNodeMath")
        r_shear.operation = 'ADD'
        nt.links.new(r_plus_n.outputs["Value"], r_shear.inputs[0])
        nt.links.new(t_expand.outputs["Value"], r_shear.inputs[1])

        plume_ramp = nt.nodes.new("ShaderNodeValToRGB")
        pr = plume_ramp.color_ramp
        pr.elements[0].position = 0.10
        pr.elements[0].color = (1.0, 1.0, 1.0, 1.0)
        pr.elements[1].position = 0.72
        pr.elements[1].color = (0.0, 0.0, 0.0, 1.0)
        nt.links.new(r_shear.outputs["Value"], plume_ramp.inputs["Fac"])

        shear_mask = nt.nodes.new("ShaderNodeMath")
        shear_mask.operation = 'MULTIPLY'
        nt.links.new(plume_ramp.outputs["Color"], shear_mask.inputs[0])
        nt.links.new(shear_axial.outputs["Value"], shear_mask.inputs[1])

        # Tight tapering Mach core: r_core = r_norm + 0.35*t
        t_core_taper = nt.nodes.new("ShaderNodeMath")
        t_core_taper.operation = 'MULTIPLY'
        t_core_taper.inputs[1].default_value = 0.35
        nt.links.new(sep.outputs["Z"], t_core_taper.inputs[0])

        r_core = nt.nodes.new("ShaderNodeMath")
        r_core.operation = 'ADD'
        nt.links.new(r_norm.outputs["Value"], r_core.inputs[0])
        nt.links.new(t_core_taper.outputs["Value"], r_core.inputs[1])

        core_ramp = nt.nodes.new("ShaderNodeValToRGB")
        cr_core = core_ramp.color_ramp
        cr_core.elements[0].position = 0.0
        cr_core.elements[0].color = (1.0, 1.0, 1.0, 1.0)
        cr_core.elements[1].position = 0.34
        cr_core.elements[1].color = (0.0, 0.0, 0.0, 1.0)
        nt.links.new(r_core.outputs["Value"], core_ramp.inputs["Fac"])

        mach_core = nt.nodes.new("ShaderNodeMath")
        mach_core.operation = 'MULTIPLY'
        nt.links.new(core_ramp.outputs["Color"], mach_core.inputs[0])
        nt.links.new(mach_pow.outputs["Value"], mach_core.inputs[1])

        mach_final = nt.nodes.new("ShaderNodeMath")
        mach_final.operation = 'MULTIPLY'
        nt.links.new(mach_core.outputs["Value"], mach_final.inputs[0])
        nt.links.new(mach_axial.outputs["Value"], mach_final.inputs[1])

        # Density = 1.6 * shear_mask (translucent ionized plume)
        dens_mul = nt.nodes.new("ShaderNodeMath")
        dens_mul.operation = 'MULTIPLY'
        dens_mul.inputs[1].default_value = 1.6
        nt.links.new(shear_mask.outputs["Value"], dens_mul.inputs[0])
        nt.links.new(dens_mul.outputs["Value"], vol.inputs["Density"])

        # Emission Strength = 12.0 * shear_mask + 68.0 * mach_final
        e_base = nt.nodes.new("ShaderNodeMath")
        e_base.operation = 'MULTIPLY'
        e_base.inputs[1].default_value = 12.0
        nt.links.new(shear_mask.outputs["Value"], e_base.inputs[0])

        e_mach = nt.nodes.new("ShaderNodeMath")
        e_mach.operation = 'MULTIPLY'
        e_mach.inputs[1].default_value = 68.0
        nt.links.new(mach_final.outputs["Value"], e_mach.inputs[0])

        e_sum = nt.nodes.new("ShaderNodeMath")
        e_sum.operation = 'ADD'
        nt.links.new(e_base.outputs["Value"], e_sum.inputs[0])
        nt.links.new(e_mach.outputs["Value"], e_sum.inputs[1])
        nt.links.new(e_sum.outputs["Value"], vol.inputs["Emission Strength"])

        # Emission Color ramp: deep indigo-blue shear -> electric cyan -> white-blue core
        e_norm = nt.nodes.new("ShaderNodeMath")
        e_norm.operation = 'DIVIDE'
        e_norm.inputs[1].default_value = 42.0
        e_norm.use_clamp = True
        nt.links.new(e_sum.outputs["Value"], e_norm.inputs[0])

        col_ramp = nt.nodes.new("ShaderNodeValToRGB")
        col_r = col_ramp.color_ramp
        col_r.elements[0].position = 0.0
        col_r.elements[0].color = (0.08, 0.22, 0.95, 1.0)
        col_r.elements[1].position = 0.72
        col_r.elements[1].color = (0.95, 0.98, 1.0, 1.0)
        ce1 = col_r.elements.new(0.28)
        ce1.color = (0.22, 0.72, 1.0, 1.0)
        nt.links.new(e_norm.outputs["Value"], col_ramp.inputs["Fac"])
        nt.links.new(col_ramp.outputs["Color"], vol.inputs["Emission Color"])

        nt.links.new(vol.outputs["Volume"], out.inputs["Volume"])
        return mat

    def make_vol_fireball_mat(name, fire_strength=32.0, smoke_density=3.5):
        """True 3D volumetric turbulent fireball + gunsmoke (Dahlgren railgun / rocket core)."""
        mat = bpy.data.materials.new(name)
        mat.use_nodes = True
        nt = mat.node_tree
        nt.nodes.clear()
        out = nt.nodes.new("ShaderNodeOutputMaterial")
        vol = nt.nodes.new("ShaderNodeVolumePrincipled")
        vol.inputs["Color"].default_value = (0.14, 0.14, 0.16, 1.0)
        vol.inputs["Anisotropy"].default_value = 0.25

        tc = nt.nodes.new("ShaderNodeTexCoord")
        # Spherical distance from (0.5, 0.5, 0.5) in Generated space -> [0, 1]
        sub_c = nt.nodes.new("ShaderNodeVectorMath")
        sub_c.operation = 'SUBTRACT'
        sub_c.inputs[1].default_value = (0.5, 0.5, 0.5)
        nt.links.new(tc.outputs["Generated"], sub_c.inputs[0])

        len_c = nt.nodes.new("ShaderNodeVectorMath")
        len_c.operation = 'LENGTH'
        nt.links.new(sub_c.outputs["Vector"], len_c.inputs[0])

        r_sph = nt.nodes.new("ShaderNodeMath")
        r_sph.operation = 'MULTIPLY'
        r_sph.inputs[1].default_value = 2.0
        nt.links.new(len_c.outputs["Value"], r_sph.inputs[0])

        # 3D Noise + Voronoi turbulence (sharpened for crisp jagged plasma tendrils)
        noise = nt.nodes.new("ShaderNodeTexNoise")
        noise.inputs["Scale"].default_value = 6.5
        noise.inputs["Detail"].default_value = 10.0
        noise.inputs["Roughness"].default_value = 0.68
        noise.inputs["Distortion"].default_value = 1.15
        nt.links.new(tc.outputs["Generated"], noise.inputs["Vector"])

        vor = nt.nodes.new("ShaderNodeTexVoronoi")
        vor.feature = 'F1'
        vor.inputs["Scale"].default_value = 6.0
        nt.links.new(tc.outputs["Generated"], vor.inputs["Vector"])

        turb_mix = nt.nodes.new("ShaderNodeMath")
        turb_mix.operation = 'MULTIPLY'
        nt.links.new(noise.outputs["Fac"], turb_mix.inputs[0])
        nt.links.new(vor.outputs["Distance"], turb_mix.inputs[1])

        # field = clamp(1.0 - r_sph - turb_mix*0.55 + 0.15, 0, 1)
        inv_r = nt.nodes.new("ShaderNodeMath")
        inv_r.operation = 'SUBTRACT'
        inv_r.inputs[0].default_value = 1.05
        nt.links.new(r_sph.outputs["Value"], inv_r.inputs[1])

        t_sc = nt.nodes.new("ShaderNodeMath")
        t_sc.operation = 'MULTIPLY'
        t_sc.inputs[1].default_value = 0.72
        nt.links.new(turb_mix.outputs["Value"], t_sc.inputs[0])

        field = nt.nodes.new("ShaderNodeMath")
        field.operation = 'SUBTRACT'
        field.use_clamp = True
        nt.links.new(inv_r.outputs["Value"], field.inputs[0])
        nt.links.new(t_sc.outputs["Value"], field.inputs[1])

        # Smoke density ramp
        d_ramp = nt.nodes.new("ShaderNodeValToRGB")
        dr = d_ramp.color_ramp
        dr.elements[0].position = 0.08
        dr.elements[0].color = (0.0, 0.0, 0.0, 1.0)
        dr.elements[1].position = 0.45
        dr.elements[1].color = (1.0, 1.0, 1.0, 1.0)
        nt.links.new(field.outputs["Value"], d_ramp.inputs["Fac"])

        d_mul = nt.nodes.new("ShaderNodeMath")
        d_mul.operation = 'MULTIPLY'
        d_mul.inputs[1].default_value = smoke_density
        nt.links.new(d_ramp.outputs["Color"], d_mul.inputs[0])
        nt.links.new(d_mul.outputs["Value"], vol.inputs["Density"])

        # Fire emission mask (sharpened hot core)
        f_ramp = nt.nodes.new("ShaderNodeValToRGB")
        fr = f_ramp.color_ramp
        fr.elements[0].position = 0.26
        fr.elements[0].color = (0.0, 0.0, 0.0, 1.0)
        fr.elements[1].position = 0.62
        fr.elements[1].color = (1.0, 1.0, 1.0, 1.0)
        nt.links.new(field.outputs["Value"], f_ramp.inputs["Fac"])

        f_mul = nt.nodes.new("ShaderNodeMath")
        f_mul.operation = 'MULTIPLY'
        f_mul.inputs[1].default_value = fire_strength
        nt.links.new(f_ramp.outputs["Color"], f_mul.inputs[0])
        nt.links.new(f_mul.outputs["Value"], vol.inputs["Emission Strength"])

        # Fire color: dark orange -> bright amber -> incandescent yellow-white
        c_ramp = nt.nodes.new("ShaderNodeValToRGB")
        cr_f = c_ramp.color_ramp
        cr_f.elements[0].position = 0.22
        cr_f.elements[0].color = (0.85, 0.16, 0.01, 1.0)
        cr_f.elements[1].position = 0.72
        cr_f.elements[1].color = (1.0, 0.92, 0.72, 1.0)
        cf1 = cr_f.elements.new(0.45)
        cf1.color = (1.0, 0.44, 0.04, 1.0)
        nt.links.new(field.outputs["Value"], c_ramp.inputs["Fac"])
        nt.links.new(c_ramp.outputs["Color"], vol.inputs["Emission Color"])

        nt.links.new(vol.outputs["Volume"], out.inputs["Volume"])
        return mat

    def make_vol_smoke_mat(name, density=6.5, base_col=(0.86, 0.84, 0.80), glow_strength=0.0):
        """True 3D volumetric billowing Al2O3 / gunsmoke cloud."""
        mat = bpy.data.materials.new(name)
        mat.use_nodes = True
        nt = mat.node_tree
        nt.nodes.clear()
        out = nt.nodes.new("ShaderNodeOutputMaterial")
        vol = nt.nodes.new("ShaderNodeVolumePrincipled")
        vol.inputs["Color"].default_value = (*base_col, 1.0)
        vol.inputs["Anisotropy"].default_value = 0.35
        vol.inputs["Emission Color"].default_value = (1.0, 0.45, 0.10, 1.0)
        vol.inputs["Emission Strength"].default_value = glow_strength

        tc = nt.nodes.new("ShaderNodeTexCoord")
        sub_c = nt.nodes.new("ShaderNodeVectorMath")
        sub_c.operation = 'SUBTRACT'
        sub_c.inputs[1].default_value = (0.5, 0.5, 0.5)
        nt.links.new(tc.outputs["Generated"], sub_c.inputs[0])

        len_c = nt.nodes.new("ShaderNodeVectorMath")
        len_c.operation = 'LENGTH'
        nt.links.new(sub_c.outputs["Vector"], len_c.inputs[0])

        r_sph = nt.nodes.new("ShaderNodeMath")
        r_sph.operation = 'MULTIPLY'
        r_sph.inputs[1].default_value = 2.0
        nt.links.new(len_c.outputs["Value"], r_sph.inputs[0])

        noise = nt.nodes.new("ShaderNodeTexNoise")
        noise.inputs["Scale"].default_value = 3.2
        noise.inputs["Detail"].default_value = 8.0
        noise.inputs["Roughness"].default_value = 0.62
        noise.inputs["Distortion"].default_value = 0.55
        nt.links.new(tc.outputs["Generated"], noise.inputs["Vector"])

        inv_r = nt.nodes.new("ShaderNodeMath")
        inv_r.operation = 'SUBTRACT'
        inv_r.inputs[0].default_value = 1.0
        nt.links.new(r_sph.outputs["Value"], inv_r.inputs[1])

        n_mul = nt.nodes.new("ShaderNodeMath")
        n_mul.operation = 'MULTIPLY'
        n_mul.inputs[1].default_value = 0.55
        nt.links.new(noise.outputs["Fac"], n_mul.inputs[0])

        field = nt.nodes.new("ShaderNodeMath")
        field.operation = 'SUBTRACT'
        field.use_clamp = True
        nt.links.new(inv_r.outputs["Value"], field.inputs[0])
        nt.links.new(n_mul.outputs["Value"], field.inputs[1])

        s_ramp = nt.nodes.new("ShaderNodeValToRGB")
        sr = s_ramp.color_ramp
        sr.elements[0].position = 0.04
        sr.elements[0].color = (0.0, 0.0, 0.0, 1.0)
        sr.elements[1].position = 0.42
        sr.elements[1].color = (1.0, 1.0, 1.0, 1.0)
        nt.links.new(field.outputs["Value"], s_ramp.inputs["Fac"])

        d_mul = nt.nodes.new("ShaderNodeMath")
        d_mul.operation = 'MULTIPLY'
        d_mul.inputs[1].default_value = density
        nt.links.new(s_ramp.outputs["Color"], d_mul.inputs[0])
        nt.links.new(d_mul.outputs["Value"], vol.inputs["Density"])

        nt.links.new(vol.outputs["Volume"], out.inputs["Volume"])
        return mat

    # Temporary Blender-only VFX (created AFTER FBX export so FBX stays clean)
    vol_plume_mat = make_vol_mach_plume_mat("QA_VolMachPlume")
    vtol_plumes = []
    vtol_lights = []
    for (piv, pside, px, axle_y, pz) in NACELLE_PIVOTS:
        for nx_off in (-0.21, 0.21):
            pl_box = add_box(f"QA_VolPlume_{pside}_{nx_off}", (0.76, 0.76, 2.15),
                             (nx_off, -3.02, 0.02), vol_plume_mat, rot=(math.pi * 0.5, 0, 0))
            pl_box.parent = piv
            pl_box.hide_render = True
            vtol_plumes.append(pl_box)
        ld = bpy.data.lights.new(f"QA_VtolLight_{pside}", 'POINT')
        ld.color = (0.24, 0.86, 1.0)
        ld.energy = 0.0
        lo = bpy.data.objects.new(f"QA_VtolLight_{pside}", ld)
        lo.location = (0.0, -2.65, 0.02)
        lo.parent = piv
        bpy.context.collection.objects.link(lo)
        vtol_lights.append(ld)

    # Hardcore weapon firing VFX for e10_weapons_firing.png
    vol_fire_main = make_vol_fireball_mat("QA_VolFireMain", fire_strength=36.0, smoke_density=3.6)
    vol_fire_vls = make_vol_fireball_mat("QA_VolFireVLS", fire_strength=44.0, smoke_density=2.2)
    vol_fire_30mm = make_vol_fireball_mat("QA_VolFire30mm", fire_strength=36.0, smoke_density=2.6)
    vol_smoke_vls = make_vol_smoke_mat("QA_VolSmokeVLS", density=8.5, base_col=(0.88, 0.90, 0.92), glow_strength=0.0)
    vol_smoke_gun = make_vol_smoke_mat("QA_VolSmokeGun", density=3.2, base_col=(0.30, 0.30, 0.32), glow_strength=0.0)

    spark_mat = make_emissive_or_simple_mat("QA_SlagSpark", (1.0, 0.72, 0.28), metallic=0.0, roughness=0.2,
                                            emission=(1.0, 0.65, 0.20), emission_strength=18.0)
    tracer_mat = make_emissive_or_simple_mat("QA_TracerBolt", (1.0, 0.78, 0.38), metallic=0.0, roughness=0.2,
                                             emission=(1.0, 0.68, 0.24), emission_strength=16.0)
    wake_mat = make_emissive_or_simple_mat("QA_SabotWake", (0.55, 0.88, 1.0), metallic=0.0, roughness=0.2,
                                           emission=(0.40, 0.82, 1.0), emission_strength=6.5, alpha=0.35)
    sabot_mat = make_emissive_or_simple_mat("QA_TungstenSabot", (0.52, 0.55, 0.60), metallic=0.88, roughness=0.22)
    msl_radome_mat = make_emissive_or_simple_mat("QA_MslRadome", (0.90, 0.90, 0.88), metallic=0.05, roughness=0.32)
    msl_body_mat = make_emissive_or_simple_mat("QA_MslBody", (0.42, 0.45, 0.48), metallic=0.35, roughness=0.40)
    msl_dark_mat = make_emissive_or_simple_mat("QA_MslDark", (0.14, 0.15, 0.17), metallic=0.60, roughness=0.38)
    msl_yellow_mat = make_emissive_or_simple_mat("QA_MslYellow", (0.88, 0.68, 0.12), metallic=0.1, roughness=0.45)
    msl_brown_mat = make_emissive_or_simple_mat("QA_MslBrown", (0.45, 0.22, 0.12), metallic=0.1, roughness=0.50)

    weapon_fx_objs = []
    weapon_lights = []

    # 1. Twin 3.25m Electromagnetic Railgun (exact barrel-axis alignment)
    pitch_rad = math.radians(3.0)
    b_oy, b_oz = 0.35, 1.46
    align_rot = (-math.pi * 0.5 + pitch_rad, 0, 0)

    def m_pos(side, d):
        return (side * 0.30, b_oy + d * math.cos(pitch_rad), b_oz + d * math.sin(pitch_rad))

    rng = random.Random(42)
    for side in (-1, 1):
        # Sharpened volumetric plasma armature fireball erupting from muzzle (d=3.64)
        fb = add_box(f"QA_RailFireball_{side}", (0.95, 0.95, 2.05), m_pos(side, 4.45), vol_fire_main, rot=align_rot)
        weapon_fx_objs.append(fb)
        # Wider outer dark-gray blast smoke cloud for heavy-caliber overpressure weight
        bs = add_box(f"QA_RailBlastSmoke_{side}", (1.35, 1.35, 0.90), m_pos(side, 4.15), vol_smoke_gun, rot=align_rot)
        weapon_fx_objs.append(bs)
        # Staggered heavy-caliber ballistic cannon shell (r=0.052m) pointing cleanly forward (+Z)
        d_shell = 5.45 if side > 0 else 6.25
        dart_body = add_cyl(f"QA_SabotBody_{side}", 0.052, 0.052, 0.46, 14, m_pos(side, d_shell), sabot_mat, rot=align_rot)
        weapon_fx_objs.append(dart_body)
        dart_band = add_cyl(f"QA_SabotBand_{side}", 0.055, 0.055, 0.06, 14, m_pos(side, d_shell - 0.14), msl_yellow_mat, rot=align_rot)
        weapon_fx_objs.append(dart_band)
        # Note: r1=0.052 (base) -> r2=0.004 (sharp forward tip along +Z)
        dart_tip = add_cyl(f"QA_SabotTip_{side}", 0.052, 0.004, 0.34, 14, m_pos(side, d_shell + 0.40), sabot_mat, rot=align_rot)
        weapon_fx_objs.append(dart_tip)
        for f_ang in (0.0, math.pi * 0.5):
            fin = add_box(f"QA_SabotFin_{side}_{f_ang}", (0.16, 0.010, 0.15), m_pos(side, d_shell - 0.18), sabot_mat,
                          rot=(align_rot[0], align_rot[1], f_ang))
            weapon_fx_objs.append(fin)
        # Soft volumetric incandescent base glow/smoke wisp (zero hard cone edges)
        base_vol = add_box(f"QA_SabotBaseVol_{side}", (0.24, 0.24, 0.55), m_pos(side, d_shell - 0.42), vol_fire_30mm, rot=align_rot)
        weapon_fx_objs.append(base_vol)
        # 22 fine ember sparks fanning forward in a narrow cone from muzzle
        for si in range(22):
            sd_dist = rng.uniform(3.72, 5.20)
            p_sp = m_pos(side, sd_dist)
            sp_spread = 0.04 + (sd_dist - 3.72) * 0.16
            sp_loc = (p_sp[0] + rng.uniform(-sp_spread, sp_spread),
                      p_sp[1],
                      p_sp[2] + rng.uniform(-sp_spread * 0.75, sp_spread * 0.75))
            sp_rot = (align_rot[0] + rng.uniform(-0.14, 0.14),
                      rng.uniform(-0.14, 0.14),
                      rng.uniform(-0.14, 0.14))
            sp_len = rng.uniform(0.10, 0.24)
            sp = add_box(f"QA_Spark_{side}_{si}", (0.0028, 0.0028, sp_len), sp_loc, spark_mat, rot=sp_rot)
            weapon_fx_objs.append(sp)
        # Warm amber muzzle point light
        wl = bpy.data.lights.new(f"QA_MainFlashLight_{side}", 'POINT')
        wl.color = (1.0, 0.52, 0.14)
        wl.energy = 0.0
        wlo = bpy.data.objects.new(f"QA_MainFlashLight_{side}", wl)
        wlo.location = m_pos(side, 4.25)
        bpy.context.collection.objects.link(wlo)
        weapon_lights.append((wl, 480.0))

    # 2. Hardcore Naval Mk 41 VLS Hot-Launch (starboard slanted bay (1.31, -0.50, 0.914))
    hatch = add_box("QA_VlsOpenHatch", (0.22, 0.22, 0.025), (1.42, -0.50, 1.02), msl_dark_mat,
                    rot=(0.0, math.radians(-82.0), 0.0))
    weapon_fx_objs.append(hatch)
    vls_cell_light = bpy.data.lights.new("QA_VlsCellLight", 'POINT')
    vls_cell_light.color = (1.0, 0.42, 0.08)
    vls_cell_light.energy = 0.0
    vls_lo = bpy.data.objects.new("QA_VlsCellLight", vls_cell_light)
    vls_lo.location = (1.31, -0.50, 1.15)
    bpy.context.collection.objects.link(vls_lo)
    weapon_lights.append((vls_cell_light, 260.0))

    # Detailed tactical missile launching outward & forward along the slanted VLS bay
    msl_rot = (math.radians(-28.0), math.radians(24.0), 0.0)
    msl_pivot = bpy.data.objects.new("QA_VlsMissilePivot", None)
    msl_pivot.location = (1.82, 0.15, 2.28)
    msl_pivot.rotation_euler = msl_rot
    bpy.context.collection.objects.link(msl_pivot)
    weapon_fx_objs.append(msl_pivot)

    msl_parts = [
        add_cyl("QA_MslBody", 0.072, 0.072, 0.92, 16, (0, 0, -0.04), msl_body_mat),
        add_cyl("QA_MslSeeker", 0.073, 0.068, 0.12, 16, (0, 0, 0.48), msl_dark_mat),
        add_cyl("QA_MslNose", 0.068, 0.004, 0.28, 16, (0, 0, 0.68), msl_radome_mat),
        add_cyl("QA_MslWarheadBand", 0.074, 0.074, 0.045, 16, (0, 0, 0.24), msl_yellow_mat),
        add_cyl("QA_MslMotorBand", 0.074, 0.074, 0.045, 16, (0, 0, -0.22), msl_brown_mat),
        add_cyl("QA_MslNozzle", 0.056, 0.042, 0.08, 14, (0, 0, -0.54), msl_dark_mat),
    ]
    for f_ang in (0.0, math.pi * 0.5):
        msl_parts.append(add_box(f"QA_MslTailFin_{f_ang}", (0.28, 0.012, 0.16), (0, 0, -0.40), msl_dark_mat, rot=(0, 0, f_ang)))
        msl_parts.append(add_box(f"QA_MslStrake_{f_ang}", (0.20, 0.010, 0.36), (0, 0, -0.02), msl_body_mat, rot=(0, 0, f_ang)))
    for mp_obj in msl_parts:
        mp_obj.parent = msl_pivot
        weapon_fx_objs.append(mp_obj)

    # Rocket motor core + point light physically illuminating cold white/gray billowing Al2O3 smoke
    vls_core = add_box("QA_VlsRocketCore", (0.28, 0.28, 0.62), (1.58, -0.14, 1.66), vol_fire_vls, rot=msl_rot)
    weapon_fx_objs.append(vls_core)
    vls_core_light = bpy.data.lights.new("QA_VlsCoreLight", 'POINT')
    vls_core_light.color = (1.0, 0.56, 0.14)
    vls_core_light.energy = 0.0
    vls_clo = bpy.data.objects.new("QA_VlsCoreLight", vls_core_light)
    vls_clo.location = (1.54, -0.18, 1.58)
    bpy.context.collection.objects.link(vls_clo)
    weapon_lights.append((vls_core_light, 380.0))

    smoke_blobs = [
        ((1.52, -0.22, 1.48), (0.46, 0.46, 0.52)),
        ((1.46, -0.30, 1.32), (0.62, 0.62, 0.58)),
        ((1.39, -0.40, 1.14), (0.76, 0.76, 0.64)),
        ((1.31, -0.50, 0.94), (0.90, 0.90, 0.60)),
        ((1.56, -0.52, 0.92), (0.82, 0.82, 0.54)),
        ((1.08, -0.50, 0.96), (0.72, 0.72, 0.50)),
        ((1.32, -0.80, 0.95), (0.84, 0.84, 0.54)),
    ]
    for bi, (bloc, bsz) in enumerate(smoke_blobs):
        sb = add_box(f"QA_VlsSmokeBlob_{bi}", bsz, bloc, vol_smoke_vls)
        weapon_fx_objs.append(sb)

    # 3. Staggered Chin 30mm Twin Heavy Autocannon (real metallic pointed shells + recessed tracer base + soft smoke wisp)
    chin_fb = add_box("QA_ChinVolFlash", (0.34, 0.34, 0.62), (0.16, 4.96, -0.74), vol_fire_30mm, rot=(-math.pi * 0.5, 0, 0))
    weapon_fx_objs.append(chin_fb)
    chin_sm_r = add_box("QA_ChinGunsmokeR", (0.42, 0.42, 0.45), (0.16, 4.82, -0.74), vol_smoke_gun, rot=(-math.pi * 0.5, 0, 0))
    weapon_fx_objs.append(chin_sm_r)

    def spawn_30mm_shell(tag, sx, sy, sz):
        sh_rot = (-math.pi * 0.5, 0, 0)
        sh_body = add_cyl(f"QA_30mmBody_{tag}", 0.022, 0.022, 0.16, 12, (sx, sy, sz), sabot_mat, rot=sh_rot)
        sh_band = add_cyl(f"QA_30mmBand_{tag}", 0.024, 0.024, 0.025, 12, (sx, sy - 0.04, sz), msl_yellow_mat, rot=sh_rot)
        sh_tip = add_cyl(f"QA_30mmTip_{tag}", 0.022, 0.003, 0.11, 12, (sx, sy + 0.135, sz), sabot_mat, rot=sh_rot)
        sh_base = add_cyl(f"QA_30mmTracerBase_{tag}", 0.015, 0.015, 0.045, 10, (sx, sy - 0.095, sz), tracer_mat, rot=sh_rot)
        sh_wisp = add_box(f"QA_30mmSmokeWisp_{tag}", (0.14, 0.14, 0.45), (sx, sy - 0.28, sz), vol_smoke_gun, rot=sh_rot)
        weapon_fx_objs.extend([sh_body, sh_band, sh_tip, sh_base, sh_wisp])

    spawn_30mm_shell("R1", 0.16, 5.45, -0.74)
    spawn_30mm_shell("R2", 0.16, 6.85, -0.74)
    for ci in range(6):
        csp = add_box(f"QA_ChinSpark_{ci}", (0.0025, 0.0025, rng.uniform(0.08, 0.18)),
                      (0.16 + rng.uniform(-0.08, 0.08), rng.uniform(4.76, 5.35), -0.74 + rng.uniform(-0.07, 0.07)),
                      spark_mat, rot=(-math.pi * 0.5 + rng.uniform(-0.12, 0.12), rng.uniform(-0.12, 0.12), 0))
        weapon_fx_objs.append(csp)
    # Port barrel (-0.16): lingering gunsmoke + staggered 30mm shell at y=6.15
    chin_sm_l = add_box("QA_ChinGunsmokeL", (0.38, 0.38, 0.54), (-0.16, 4.90, -0.74), vol_smoke_gun, rot=(-math.pi * 0.5, 0, 0))
    weapon_fx_objs.append(chin_sm_l)
    spawn_30mm_shell("L1", -0.16, 6.15, -0.74)

    only_shots = set(s.strip() for s in os.environ.get("EAGLE_ONLY_SHOTS", "").split(",") if s.strip())
    for (fname, pos, tgt, sky_col, sky_str, sun_str, sun_rot) in shots:
        if only_shots and fname not in only_shots:
            continue
        is_night = (fname == "e05_night_lockon.png")
        is_daylight = fname in ("e11_daylight_vtol.png", "e12_daylight_weapons.png")
        is_vtol = fname in ("e09_vtol_ascent.png", "e11_daylight_vtol.png")
        is_weapons = fname in ("e10_weapons_firing.png", "e12_daylight_weapons.png")
        for (leg, lside) in GEAR_LEGS:
            leg.rotation_euler = (0.0, lside * math.radians(82.0) if fname in ("e08_gear_up.png", "e09_vtol_ascent.png", "e10_weapons_firing.png", "e11_daylight_vtol.png", "e12_daylight_weapons.png") else 0.0, 0.0)
        for (piv, pside, px, axle_y, pz) in NACELLE_PIVOTS:
            piv.rotation_euler = (math.radians(85.0) if is_vtol else 0.0, 0.0, 0.0)
        for pl in vtol_plumes:
            pl.hide_render = not is_vtol
        for ld in vtol_lights:
            ld.energy = 180.0 if is_vtol else 0.0
        for wo in weapon_fx_objs:
            wo.hide_render = not is_weapons
        for (wl, we) in weapon_lights:
            wl.energy = we if is_weapons else 0.0
        for (ld, e) in s_lights:
            ld.energy = e if (is_night or is_weapons) else 0.0

        for lnk in list(world.node_tree.links):
            if lnk.to_node == bg and lnk.to_socket == bg.inputs["Color"]:
                world.node_tree.links.remove(lnk)
        if is_daylight:
            world.node_tree.links.new(sky_tex.outputs["Color"], bg.inputs["Color"])
            bg.inputs["Strength"].default_value = 0.045
            sun_data.energy = 0.0
            rim_data.energy = 0.0
        else:
            bg.inputs["Color"].default_value = (*sky_col, 1.0)
            bg.inputs["Strength"].default_value = sky_str
            sun_data.energy = sun_str
            sun.rotation_euler = sun_rot
            rim_data.energy = 0.2 if is_night else 1.6
        look_at(pos, tgt)
        scene.render.filepath = os.path.join(QA_DIR, fname)
        bpy.ops.render.render(write_still=True)


def main():
    scene = reset_scene()
    mats = build_materials()
    build_monolithic_hull(mats)
    build_superstructure_and_bridge(mats)
    build_main_cannon_turret(mats)
    build_integrated_propulsion(mats)
    build_retractable_landing_gear(mats)
    bpy.context.view_layer.update()
    generate_box_uvs()
    export_fbx()
    render_qa_shots(scene)


if __name__ == "__main__":
    main()
