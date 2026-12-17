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
from part3_chollima_cockpit_dash import (
    Canvas2D,
    make_textured_screen_mat,
    add_uv_plane,
    build_part3_cockpit_dash,
    build_pivoted_mesh,
)
from part4_chollima_cockpit_props import build_part4_cockpit_props, add_lathed_vessel, add_tapered_loft

PREVIEW_DIR = r"C:\Users\Oe_Lee\.gemini\antigravity\brain\7ceaf691-8463-46c6-9bc6-6809dfe206be\sand_craft_part5"
os.makedirs(PREVIEW_DIR, exist_ok=True)


def add_plump_pillow(name, size_xyz, center, col, mat, rot=(0, 0, 0)):
    """Create a smooth Subsurf plump cushion/pillow (zero boxy beveled edges)."""
    sx, sy, sz = size_xyz
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.subdivide_edges(bm, edges=list(bm.edges), cuts=2, use_grid_fill=True)
    for v in bm.verts:
        # Pinch waist slightly toward edges for realistic cushion puff
        fx = abs(v.co.x) * 2.0
        fy = abs(v.co.y) * 2.0
        puff = max(0.38, 1.0 - 0.35 * (fx * fx + fy * fy))
        v.co.x *= sx
        v.co.y *= sy
        v.co.z *= sz * puff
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
    mod = obj.modifiers.new("Subsurf", 'SUBSURF')
    mod.levels = 1
    mod.render_levels = 1
    return obj


def generate_cabin_textures():
    """Generate procedural TV sunset anime screen, wall poster, 0721 spec plaque & calligraphy scroll."""
    # 1. Cabin Door TV Screen (256x160)
    c_tv = Canvas2D(256, 160, (0.14, 0.24, 0.50, 1.0))
    for y in range(160):
        t = y / 159.0
        r = 0.16 + 0.72 * (1.0 - t) ** 1.4
        g = 0.22 + 0.42 * (1.0 - t) ** 1.6
        b = 0.48 + 0.24 * t
        c_tv.fill_rect(0, y, 256, y + 1, (r, g, b, 1.0))
    c_tv.fill_circle(198, 92, 26, (1.0, 0.78, 0.42, 0.85))
    c_tv.fill_rect(0, 0, 256, 38, (0.10, 0.12, 0.20, 1.0))
    c_tv.fill_circle(92, 74, 24, (0.16, 0.20, 0.34, 1.0))
    c_tv.fill_rect(64, 34, 120, 62, (0.18, 0.24, 0.40, 1.0))
    c_tv.fill_circle(92, 76, 16, (0.94, 0.76, 0.64, 1.0))
    c_tv.fill_rect(76, 80, 108, 98, (0.14, 0.18, 0.32, 1.0))
    c_tv.fill_rect(54, 14, 202, 24, (0.96, 0.94, 0.88, 0.92))
    c_tv.apply_crt_scanlines(step=3, scan_dark=0.18)

    # 2. Wall Poster (256x320)
    c_pst = Canvas2D(256, 320, (0.86, 0.34, 0.48, 1.0))
    c_pst.fill_rect(10, 10, 246, 310, (0.95, 0.88, 0.76, 1.0))
    c_pst.fill_rect(18, 18, 238, 256, (0.24, 0.18, 0.42, 1.0))
    c_pst.fill_circle(128, 152, 78, (0.96, 0.56, 0.68, 1.0))
    c_pst.fill_circle(128, 198, 28, (0.96, 0.80, 0.68, 1.0))
    c_pst.fill_rect(96, 98, 160, 176, (0.92, 0.36, 0.52, 1.0))
    c_pst.fill_circle(128, 196, 34, (0.22, 0.14, 0.18, 1.0))
    c_pst.fill_circle(128, 188, 22, (0.96, 0.80, 0.68, 1.0))
    c_pst.fill_rect(24, 266, 232, 304, (0.92, 0.24, 0.36, 1.0))
    c_pst.fill_rect(36, 276, 220, 294, (1.0, 0.92, 0.42, 1.0))

    # 3. 0721 Spec Plaque (256x192) — dark crimson-mahogany plaque with gold frame, star & text lines
    c_plq = Canvas2D(256, 192, (0.34, 0.06, 0.06, 1.0))
    gold_col = (0.88, 0.70, 0.24, 1.0)
    c_plq.fill_rect(8, 8, 248, 184, (0.42, 0.08, 0.07, 1.0))
    c_plq.draw_line(14, 14, 242, 14, 4.0, gold_col)
    c_plq.draw_line(14, 178, 242, 178, 4.0, gold_col)
    c_plq.draw_line(14, 14, 14, 178, 4.0, gold_col)
    c_plq.draw_line(242, 14, 242, 178, 4.0, gold_col)
    c_plq.fill_circle(128, 146, 18, gold_col)
    for ry in (104, 72, 42):
        c_plq.fill_rect(36, ry, 220, ry + 10, gold_col)

    # 4. Vertical Calligraphy Scroll (128x320)
    c_scr = Canvas2D(128, 320, (0.86, 0.80, 0.68, 1.0))
    ink = (0.14, 0.12, 0.10, 1.0)
    c_scr.draw_line(10, 10, 118, 10, 4.0, (0.36, 0.22, 0.12, 1.0))
    c_scr.draw_line(10, 310, 118, 310, 4.0, (0.36, 0.22, 0.12, 1.0))
    for cy in (250, 200, 150, 100):
        c_scr.draw_line(36, cy + 12, 92, cy + 8, 6.0, ink)
        c_scr.draw_line(64, cy + 20, 64, cy - 14, 6.0, ink)
        c_scr.draw_line(42, cy - 4, 86, cy - 8, 5.0, ink)
    c_scr.fill_rect(42, 34, 64, 56, (0.76, 0.16, 0.14, 1.0))

    return {
        "cabin_tv": make_textured_screen_mat("Mat_CabinTV", c_tv.to_blender_image("Tex_Cabin_TV"), 1.25),
        "cabin_poster": make_textured_screen_mat("Mat_CabinPoster", c_pst.to_blender_image("Tex_Cabin_Poster"), 0.06, roughness=0.55),
        "cabin_plaque": make_textured_screen_mat("Mat_CabinSpecPlaque", c_plq.to_blender_image("Tex_Cabin_SpecPlaque"), 0.04, roughness=0.38),
        "cabin_scroll": make_textured_screen_mat("Mat_CabinScroll", c_scr.to_blender_image("Tex_Cabin_Scroll"), 0.02, roughness=0.72),
    }


def build_part5_living_cabin(mats):
    """
    Build the 0721 Rear Living Cabin strictly inside the fuselage envelope
    (|x| <= 1.38, y = -3.65 .. +0.66, z = 0.66 .. 2.78), referencing cabin_interior.png.
    """
    mats.update(generate_cabin_textures())
    if "cabin_plaid" not in mats:
        mats["cabin_plaid"] = make_mat("cabin_plaid", (0.76, 0.58, 0.54), metallic=0.0, roughness=0.88, ao_strength=0.35)
    if "bottle_green" not in mats:
        mats["bottle_green"] = make_mat("bottle_green", (0.04, 0.20, 0.08), metallic=0.04, roughness=0.14, coat=0.8)
    if "luggage_red" not in mats:
        mats["luggage_red"] = make_mat("luggage_red", (0.64, 0.14, 0.18), metallic=0.08, roughness=0.45)
    if "luggage_navy" not in mats:
        mats["luggage_navy"] = make_mat("luggage_navy", (0.12, 0.18, 0.36), metallic=0.05, roughness=0.52)
    if "ceramic_white" not in mats:
        mats["ceramic_white"] = make_mat("ceramic_white", (0.88, 0.88, 0.85), metallic=0.0, roughness=0.22)
    if "fabric_warm" not in mats:
        mats["fabric_warm"] = make_mat("fabric_warm", (0.82, 0.74, 0.64), metallic=0.0, roughness=0.86)
    if "seat_olive" not in mats:
        mats["seat_olive"] = make_mat("seat_olive", (0.16, 0.22, 0.13), metallic=0.0, roughness=0.82)
    if "seat_crimson" not in mats:
        mats["seat_crimson"] = make_mat("seat_crimson", (0.48, 0.08, 0.08), metallic=0.05, roughness=0.65)
    if "guard_yellow" not in mats:
        mats["guard_yellow"] = make_mat("guard_yellow", (0.84, 0.66, 0.14), metallic=0.06, roughness=0.38)
    if "glow_cabin_warm" not in mats:
        mats["glow_cabin_warm"] = make_mat(
            "glow_cabin_warm", (1.0, 0.88, 0.66), metallic=0.0, roughness=0.18,
            emission=(1.0, 0.86, 0.62), emission_strength=2.8
        )

    col = bpy.data.collections.new("WF_Chollima_Part5_LivingCabin")
    bpy.context.scene.collection.children.link(col)

    # 1. Forward Partition Bulkhead (y = +0.62, sealed flush to |x| <= 1.56 lower / |x| <= 1.42 upper hull walls)
    for tag_b, sx in [("L", -1.0), ("R", 1.0)]:
        add_beveled_box(f"Cabin_Bulkhead{tag_b}_Main", (1.16, 0.06, 1.72), (sx * 0.98, 0.62, 1.52), col, mats["hull_interior"], bevel_width=0.008)
        add_beveled_box(f"Cabin_Bulkhead{tag_b}_Top", (0.98, 0.06, 0.42), (sx * 0.88, 0.62, 2.54), col, mats["hull_interior"], bevel_width=0.008)
    add_beveled_box("Cabin_BulkheadHeader", (0.86, 0.06, 0.36), (0.0, 0.62, 2.53), col, mats["hull_interior"], bevel_width=0.008)
    for sx in (-0.40, 0.40):
        add_beveled_box(f"Cabin_DoorPost_{sx:.2f}", (0.04, 0.08, 1.72), (sx, 0.62, 1.52), col, mats["dark_metal"], bevel_width=0.008)
    add_beveled_box("Cabin_DoorTrack", (1.10, 0.06, 0.045), (0.0, 0.58, 2.38), col, mats["dark_metal"], bevel_width=0.008)

    # Interactive Sliding Door (`Ctrl_CabinSlideDoor`) with true open upper cutout, perimeter frame, handle & glowing TV
    door_parts = [
        add_beveled_box("_tmp_dl", (0.76, 0.04, 0.84), (0.0, 0.59, 1.08), col, mats["hull_interior"], bevel_width=0.008),
        add_beveled_box("_tmp_duL", (0.14, 0.04, 0.86), (-0.31, 0.59, 1.93), col, mats["hull_interior"], bevel_width=0.008),
        add_beveled_box("_tmp_duR", (0.14, 0.04, 0.86), (0.31, 0.59, 1.93), col, mats["hull_interior"], bevel_width=0.008),
        add_beveled_box("_tmp_duT", (0.76, 0.04, 0.22), (0.0, 0.59, 2.25), col, mats["hull_interior"], bevel_width=0.008),
    ]
    slide_door = build_pivoted_mesh("Ctrl_CabinSlideDoor", (0.0, 0.59, 2.38), door_parts, col, mats["hull_interior"])

    def parent_to_door(obj):
        wloc = obj.location.copy()
        if wloc.length < 1e-6 and obj.type == 'MESH':
            for v in obj.data.vertices:
                v.co -= slide_door.location
            obj.data.update()
            obj.parent = slide_door
            obj.location = (0, 0, 0)
        else:
            obj.parent = slide_door
            obj.location = wloc - slide_door.location

    # Open 4-bar window frame (NO solid slab blocking the glass!) + transparent Cabin_DoorGlass
    for wx in (-0.23, 0.23):
        parent_to_door(add_beveled_box(f"Cabin_DoorWinSide_{wx:.2f}", (0.036, 0.052, 0.64), (wx, 0.59, 1.82), col, mats["dark_metal"], bevel_width=0.006))
    for wz in (1.52, 2.12):
        parent_to_door(add_beveled_box(f"Cabin_DoorWinBar_{wz:.2f}", (0.50, 0.052, 0.036), (0.0, 0.59, wz), col, mats["dark_metal"], bevel_width=0.006))
    parent_to_door(add_beveled_box("Cabin_DoorGlass", (0.42, 0.014, 0.56), (0.0, 0.59, 1.82), col, mats["glass_canopy"], bevel_width=0.002))
    parent_to_door(add_beveled_box("Cabin_DoorHandle", (0.03, 0.05, 0.18), (0.28, 0.55, 1.38), col, mats["steel_bright"], bevel_width=0.006))
    parent_to_door(add_beveled_box("Cabin_DoorTVFrame", (0.52, 0.04, 0.34), (0.0, 0.555, 1.18), col, mats["dark_metal"], bevel_width=0.010))
    parent_to_door(add_uv_plane("Cabin_DoorTVScreen", 0.46, 0.28, (0.0, 0.532, 1.18), col, mats["cabin_tv"]))

    # Header Gold Plaque + Sculpted Mini Winged Crest
    add_beveled_box("Cabin_DoorPlaque", (0.42, 0.02, 0.09), (0.0, 0.58, 2.46), col, mats["wood_warm"], bevel_width=0.005)
    add_beveled_box("Cabin_DoorPlaqueTrim", (0.38, 0.022, 0.06), (0.0, 0.578, 2.46), col, mats["trim_gold"], bevel_width=0.003)
    add_tapered_loft("Cabin_HeaderCrest", [
        ((-0.07, 0.57, 2.54), 0.008, 0.014),
        ((-0.02, 0.56, 2.56), 0.012, 0.020),
        ((0.03, 0.56, 2.58), 0.010, 0.016),
        ((0.08, 0.57, 2.54), 0.006, 0.010),
    ], col, mats["trim_gold"], segs=8, subsurf=1)

    # Left bulkhead: textured calligraphy scroll + framed anime poster
    add_beveled_box("Cabin_ScrollFrame", (0.24, 0.02, 0.66), (-1.14, 0.58, 1.86), col, mats["wood_warm"], bevel_width=0.004)
    add_uv_plane("Cabin_ScrollBanner", 0.21, 0.62, (-1.14, 0.568, 1.86), col, mats["cabin_scroll"])
    add_beveled_box("Cabin_PosterFrame", (0.48, 0.02, 0.62), (-0.72, 0.58, 1.78), col, mats["wood_warm"], bevel_width=0.005)
    add_uv_plane("Cabin_WallPoster", 0.44, 0.58, (-0.72, 0.568, 1.78), col, mats["cabin_poster"])

    # Right bulkhead: textured crimson-gold 0721 spec plaque, safety card & folded wall jump-seat
    add_beveled_box("Cabin_SpecPlaqueFrame", (0.44, 0.02, 0.32), (0.76, 0.58, 2.08), col, mats["wood_warm"], bevel_width=0.005)
    add_uv_plane("Cabin_SpecPlaque", 0.40, 0.29, (0.76, 0.568, 2.08), col, mats["cabin_plaque"])
    add_beveled_box("Cabin_SafetyCard", (0.34, 0.015, 0.14), (0.76, 0.58, 1.76), col, mats["fabric_warm"], bevel_width=0.004)
    add_beveled_box("Cabin_FoldSeat", (0.40, 0.10, 0.34), (0.76, 0.54, 1.32), col, mats["dark_metal"], bevel_width=0.012)

    # 2. Left Lounge Sofa, Plump Subsurf Pillows, Plushie Mascot, Wall Shelf & Luggage Rack
    add_beveled_box("Cabin_SofaBase", (0.78, 2.76, 0.24), (-0.93, -1.05, 0.78), col, mats["wood_warm"], bevel_width=0.02)
    add_beveled_box("Cabin_SofaSeat", (0.76, 2.72, 0.15), (-0.92, -1.05, 0.96), col, mats["cabin_plaid"], bevel_width=0.04, bevel_segs=3)
    add_beveled_box("Cabin_SofaBack", (0.16, 2.72, 0.46), (-1.26, -1.05, 1.22), col, mats["cabin_plaid"], bevel_width=0.045, bevel_segs=3, rot=(0, math.radians(-10), 0))
    for py, rot_y in [(-0.25, -22), (-0.92, -16)]:
        add_plump_pillow(f"Cabin_SofaPillow_{py:.2f}", (0.13, 0.34, 0.24), (-1.10, py, 1.15), col, mats["cabin_plaid"], rot=(0, math.radians(rot_y), 0))

    # Cute sofa plushie mascot nestled visibly on left sofa with ears & ribbon
    px_m, py_m = -0.98, -1.24
    add_uv_sphere("Cabin_PlushieBody", 0.078, (px_m, py_m, 1.10), col, mats["ceramic_white"], segs=14, rings=10)
    add_uv_sphere("Cabin_PlushieHead", 0.088, (px_m, py_m, 1.22), col, mats["ceramic_white"], segs=14, rings=10)
    for ey in (-0.048, 0.048):
        add_uv_sphere(f"Cabin_PlushieEar_{ey:.3f}", 0.026, (px_m, py_m + ey, 1.30), col, mats["ceramic_white"], segs=10, rings=8)
    add_uv_sphere("Cabin_PlushieBow", 0.024, (px_m + 0.055, py_m + 0.035, 1.27), col, mats["seat_crimson"], segs=10, rings=8)

    # Left wall shelf, dark-framed warm-tinted photos & articulated brass reading lamp
    add_beveled_box("Cabin_WallShelf", (0.16, 2.60, 0.04), (-1.30, -1.05, 1.50), col, mats["wood_warm"], bevel_width=0.008)
    for fi in range(4):
        fy = -0.35 - fi * 0.28
        p_mat = ["cabin_poster", "cabin_tv", "fabric_warm", "cabin_scroll"][fi % 4]
        add_beveled_box(f"Cabin_PhotoFrame_{fi}", (0.02, 0.17, 0.21), (-1.36, fy, 1.66), col, mats["dark_metal"], bevel_width=0.004)
        add_beveled_box(f"Cabin_WallPhoto_{fi}", (0.015, 0.13, 0.17), (-1.348, fy, 1.66), col, mats[p_mat], bevel_width=0.002)

    add_beveled_box("Cabin_LampBase", (0.06, 0.08, 0.10), (-1.34, -1.78, 1.72), col, mats["trim_gold"], bevel_width=0.008)
    add_pipe("Cabin_ReadingLampArm", [(-1.32, -1.78, 1.72), (-1.18, -1.78, 1.80), (-1.08, -1.78, 1.74)], 0.010, col, mats["trim_gold"], segs=8)
    add_cylinder("Cabin_ReadingLampShade", 0.075, 0.11, (-1.06, -1.78, 1.69), col, mats["trim_gold"], segs=18, radius2=0.032, rot=(0, math.radians(-22), 0))
    add_uv_sphere("Cabin_ReadingLampBulb", 0.036, (-1.04, -1.78, 1.65), col, mats["glow_cabin_warm"], segs=12, rings=8)

    # Overhead Left Luggage Rack & 4 Suitcases
    add_beveled_box("Cabin_LuggageRack", (0.48, 2.65, 0.04), (-1.05, -1.05, 2.14), col, mats["dark_metal"], bevel_width=0.01)
    add_beveled_box("Cabin_RackUnderLED", (0.04, 2.50, 0.02), (-0.84, -1.05, 2.115), col, mats["glow_cabin_warm"], bevel_width=0.004)
    luggage_specs = [
        ("Luggage_RedTrunk", -2.05, (0.34, 0.44, 0.30), "luggage_red"),
        ("Luggage_BlackCase", -1.55, (0.32, 0.42, 0.32), "dark_metal"),
        ("Luggage_SilverCase", -1.05, (0.30, 0.40, 0.30), "steel_bright"),
        ("Luggage_NavyBag", -0.52, (0.32, 0.44, 0.26), "luggage_navy"),
    ]
    for l_name, ly, l_sz, l_mat in luggage_specs:
        add_beveled_box(l_name, l_sz, (-1.06, ly, 2.16 + l_sz[2] * 0.5), col, mats[l_mat], bevel_width=0.025, bevel_segs=2)
        add_beveled_box(f"{l_name}_Handle", (0.04, 0.12, 0.03), (-0.98, ly, 2.16 + l_sz[2] + 0.015), col, mats["trim_gold"], bevel_width=0.005)

    # 3. Upgraded Joinery Mahogany Low Coffee Table (molded rim, 3-plank top, tapered legs, rich hero props)
    tz = 1.07
    # Molded perimeter rim + 3 distinct chamfered tabletop planks + apron rails + slatted lower shelf
    for sx in (-0.36, 0.36):
        add_beveled_box(f"Cabin_TableRimSide_{sx:.2f}", (0.055, 1.32, 0.055), (sx, -1.28, tz), col, mats["wood_warm"], bevel_width=0.010)
    for sy in (-1.92, -0.64):
        add_beveled_box(f"Cabin_TableRimEnd_{sy:.2f}", (0.78, 0.055, 0.055), (0.0, sy, tz), col, mats["wood_warm"], bevel_width=0.010)
    for pi, px in enumerate((-0.22, 0.0, 0.22)):
        add_beveled_box(f"Cabin_TablePlank_{pi}", (0.215, 1.23, 0.036), (px, -1.28, tz - 0.002), col, mats["wood_warm"], bevel_width=0.008)
    for sx in (-0.33, 0.33):
        add_beveled_box(f"Cabin_TableApronSide_{sx:.2f}", (0.03, 1.18, 0.055), (sx, -1.28, tz - 0.055), col, mats["wood_warm"], bevel_width=0.005)
    for si in range(5):
        sx = -0.24 + si * 0.12
        add_beveled_box(f"Cabin_TableShelfSlat_{si}", (0.075, 1.14, 0.022), (sx, -1.28, 0.78), col, mats["wood_warm"], bevel_width=0.005)
    for tx in (-0.31, 0.31):
        for ty in (-1.84, -0.72):
            add_cylinder(f"Cabin_TableLeg_{tx:.2f}_{ty:.2f}", 0.032, 0.38, (tx, ty, 0.85), col, mats["wood_warm"], segs=12, radius2=0.022)
            add_cylinder(f"Cabin_TableBrassFoot_{tx:.2f}_{ty:.2f}", 0.024, 0.035, (tx, ty, 0.678), col, mats["trim_gold"], segs=12)

    # Hero Props on Table:
    # (a) Green glass bottle + wooden coaster + clear glass tumbler
    bottle_profile = [(0.036, 0.0), (0.038, 0.015), (0.038, 0.145), (0.022, 0.195), (0.015, 0.245), (0.018, 0.255), (0.013, 0.260)]
    add_lathed_vessel("Cabin_GreenBottle", bottle_profile, (0.14, -0.92, tz + 0.016), col, mats["bottle_green"], segs=20)
    add_cylinder("Cabin_BottleLabel", 0.039, 0.070, (0.14, -0.92, tz + 0.095), col, mats["fabric_warm"], segs=20)
    add_cylinder("Cabin_CupCoaster", 0.040, 0.008, (0.26, -0.96, tz + 0.020), col, mats["wood_warm"], segs=16)
    add_cylinder("Cabin_GlassCup", 0.027, 0.065, (0.26, -0.96, tz + 0.056), col, mats["glass_canopy"], segs=18)

    # (b) Complete ceramic teapot (spout + C-handle + lid knob) & teacup on wooden tea tray
    add_beveled_box("Cabin_TeaTray", (0.24, 0.28, 0.016), (-0.16, -1.04, tz + 0.024), col, mats["wood_warm"], bevel_width=0.005)
    pot_profile = [(0.034, 0.0), (0.054, 0.028), (0.052, 0.062), (0.030, 0.084), (0.034, 0.092), (0.010, 0.104)]
    add_lathed_vessel("Cabin_Teapot", pot_profile, (-0.16, -0.98, tz + 0.032), col, mats["ceramic_white"], segs=18)
    add_uv_sphere("Cabin_TeapotKnob", 0.010, (-0.16, -0.98, tz + 0.140), col, mats["ceramic_white"], segs=10, rings=8)
    add_pipe("Cabin_TeapotSpout", [(-0.115, -0.98, tz + 0.065), (-0.088, -0.98, tz + 0.085), (-0.075, -0.98, tz + 0.110)], 0.008, col, mats["ceramic_white"], segs=8)
    add_pipe("Cabin_TeapotHandle", [(-0.205, -0.98, tz + 0.105), (-0.238, -0.98, tz + 0.085), (-0.205, -0.98, tz + 0.055)], 0.006, col, mats["ceramic_white"], segs=8)
    add_cylinder("Cabin_Teacup", 0.024, 0.036, (-0.16, -1.11, tz + 0.050), col, mats["ceramic_white"], segs=16, radius2=0.018)

    # (c) Ceramic snack bowl filled with colorful tangerines & open field notebook with brass pen
    bowl_profile = [(0.036, 0.0), (0.064, 0.028), (0.070, 0.044), (0.064, 0.044), (0.036, 0.008)]
    add_lathed_vessel("Cabin_SnackBowl", bowl_profile, (-0.12, -1.46, tz + 0.016), col, mats["ceramic_white"], segs=18)
    for ox, oy, oz, om in [(-0.14, -1.45, tz + 0.044, "guard_yellow"), (-0.10, -1.47, tz + 0.044, "seat_crimson"), (-0.12, -1.44, tz + 0.060, "guard_yellow"), (-0.11, -1.49, tz + 0.055, "paint_red_metal")]:
        add_uv_sphere(f"Cabin_SnackFruit_{ox:.2f}_{oy:.2f}", 0.018, (ox, oy, oz), col, mats[om], segs=10, rings=8)
    add_beveled_box("Cabin_OpenBookCover", (0.22, 0.16, 0.010), (0.14, -1.44, tz + 0.021), col, mats["luggage_navy"], bevel_width=0.003, rot=(0, 0, math.radians(14)))
    add_beveled_box("Cabin_OpenBookPages", (0.20, 0.14, 0.014), (0.14, -1.44, tz + 0.028), col, mats["fabric_warm"], bevel_width=0.003, rot=(0, 0, math.radians(14)))
    add_cylinder("Cabin_BrassPen", 0.004, 0.13, (0.24, -1.42, tz + 0.026), col, mats["trim_gold"], segs=8, rot=(math.radians(90), 0, math.radians(32)))

    # 4. Right Window-Side Bunk Bench, Plump Pillow, Sill Books & Hanging Chinese Knot Tassel
    add_beveled_box("Cabin_BunkBase", (0.76, 2.72, 0.24), (0.94, -1.05, 0.78), col, mats["wood_warm"], bevel_width=0.02)
    add_beveled_box("Cabin_BunkMattress", (0.74, 2.68, 0.14), (0.94, -1.05, 0.96), col, mats["cabin_plaid"], bevel_width=0.04, bevel_segs=3)
    add_plump_pillow("Cabin_BunkPillow", (0.34, 0.42, 0.12), (0.96, 0.04, 1.07), col, mats["cabin_plaid"])
    add_beveled_box("Cabin_RightSill", (0.18, 2.40, 0.035), (1.30, -1.05, 1.18), col, mats["wood_warm"], bevel_width=0.008)
    for bi, b_mat in enumerate(["luggage_navy", "bottle_green", "seat_crimson"]):
        add_beveled_box(f"Cabin_Book_{bi}", (0.035, 0.20, 0.26), (1.28, -2.02 + bi * 0.22, 1.32),
                        col, mats[b_mat], bevel_width=0.004, rot=(0, math.radians(-12), 0))
    # Hanging red & gold Chinese knot tassel beside right observation window
    add_pipe("Cabin_WindowKnotCord", [(1.34, 0.32, 2.42), (1.34, 0.32, 2.28)], 0.004, col, mats["seat_crimson"], segs=6)
    add_beveled_box("Cabin_WindowKnot", (0.020, 0.055, 0.055), (1.34, 0.32, 2.24), col, mats["paint_red_metal"], bevel_width=0.008, rot=(math.radians(45), 0, 0))
    add_cylinder("Cabin_WindowTassel", 0.015, 0.11, (1.34, 0.32, 2.13), col, mats["paint_red_metal"], segs=12, radius2=0.024)

    # 5. Rear Floor Supply Crates (y = -3.28 .. -2.58, z = 0.66 .. 0.96)
    for ci, cx in enumerate((-0.82, 0.0, 0.82)):
        add_beveled_box(f"Cabin_SupplyCrate_{ci}", (0.72, 0.56, 0.24), (cx, -2.92, 0.78), col, mats["wood_warm"], bevel_width=0.015)
        add_beveled_box(f"Cabin_CrateInner_{ci}", (0.64, 0.48, 0.04), (cx, -2.92, 0.89), col, mats["dark_metal"], bevel_width=0.005)
        for bi in range(4):
            bx = cx - 0.21 + bi * 0.14
            b_mat = ["seat_crimson", "bottle_green", "guard_yellow", "luggage_navy"][(ci + bi) % 4]
            add_cylinder(f"Cabin_CrateItem_{ci}_{bi}", 0.035, 0.16, (bx, -2.92, 0.96), col, mats[b_mat], segs=12)

    # 6. Ceiling Perimeter Cove Strips & Central Domed Medallion Lamp (z = 2.74)
    for sx in (-0.98, 0.98):
        add_beveled_box(f"Cabin_CoveStripSide_{sx:.2f}", (0.04, 3.60, 0.025), (sx, -1.25, 2.73), col, mats["glow_cabin_warm"], bevel_width=0.005)
    for sy in (-3.05, 0.52):
        add_beveled_box(f"Cabin_CoveStripEnd_{sy:.2f}", (1.96, 0.04, 0.025), (0.0, sy, 2.73), col, mats["glow_cabin_warm"], bevel_width=0.005)
    add_beveled_box("Cabin_CeilingMedallion", (0.76, 0.76, 0.035), (0.0, -1.25, 2.74), col, mats["dark_metal"], bevel_width=0.01)
    add_cylinder("Cabin_MainCeilingLamp", 0.15, 0.03, (0.0, -1.25, 2.715), col, mats["glow_cabin_warm"], segs=24)


def main():
    clear_scene()
    mats = create_materials()
    build_part1_hull(mats)
    build_part2_propulsion_roof(mats)
    build_part3_cockpit_dash(mats)
    build_part4_cockpit_props(mats)
    build_part5_living_cabin(mats)
    scene, cam = setup_render()

    sky_fill = bpy.data.objects.get("SkyFill")
    if sky_fill and sky_fill.data:
        sky_fill.data.energy = 120.0

    cab_l = bpy.data.lights.new("CabinWarmDome", type='POINT')
    cab_l.energy = 75.0
    cab_l.color = (1.0, 0.82, 0.52)
    cl_obj = bpy.data.objects.new("CabinWarmDome", cab_l)
    scene.collection.objects.link(cl_obj)
    cl_obj.location = (0.0, -1.25, 2.55)

    cam.data.lens = 22
    cam.location = Vector((0.0, -2.52, 1.56))
    cam.rotation_euler = (Vector((0.0, 0.45, 1.32)) - cam.location).to_track_quat('-Z', 'Y').to_euler()
    scene.render.filepath = os.path.join(PREVIEW_DIR, "p5_01_living_cabin_pov.png")
    bpy.ops.render.render(write_still=True)
    print("PART5_BUILD_OK")


if __name__ == "__main__":
    main()
