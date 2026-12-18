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
from part2_chollima_propulsion_roof import build_part2_propulsion_roof, add_torus_ring, add_uv_sphere

PREVIEW_DIR = r"C:\Users\Oe_Lee\.gemini\antigravity\brain\7ceaf691-8463-46c6-9bc6-6809dfe206be\sand_craft_part3"
os.makedirs(PREVIEW_DIR, exist_ok=True)


# ---------------------------------------------------------------------------
# Lightweight Deterministic 2D Rasterizer for High-Res Procedural Instruments
# ---------------------------------------------------------------------------
class Canvas2D:
    def __init__(self, w, h, bg=(0.04, 0.05, 0.06, 1.0)):
        self.w = w
        self.h = h
        self.buf = list(bg) * (w * h)

    def set_px(self, x, y, col):
        if 0 <= x < self.w and 0 <= y < self.h:
            idx = (y * self.w + x) * 4
            a = col[3] if len(col) > 3 else 1.0
            if a >= 0.999:
                self.buf[idx:idx + 4] = (col[0], col[1], col[2], 1.0)
            else:
                ia = 1.0 - a
                self.buf[idx] = self.buf[idx] * ia + col[0] * a
                self.buf[idx + 1] = self.buf[idx + 1] * ia + col[1] * a
                self.buf[idx + 2] = self.buf[idx + 2] * ia + col[2] * a
                self.buf[idx + 3] = 1.0

    def fill_rect(self, x0, y0, x1, y1, col):
        for y in range(max(0, int(y0)), min(self.h, int(y1))):
            for x in range(max(0, int(x0)), min(self.w, int(x1))):
                self.set_px(x, y, col)

    def fill_circle(self, cx, cy, r, col):
        r2 = r * r
        for y in range(max(0, int(cy - r - 1)), min(self.h, int(cy + r + 2))):
            for x in range(max(0, int(cx - r - 1)), min(self.w, int(cx + r + 2))):
                if (x - cx) ** 2 + (y - cy) ** 2 <= r2:
                    self.set_px(x, y, col)

    def draw_ring(self, cx, cy, r_in, r_out, col):
        ri2, ro2 = r_in * r_in, r_out * r_out
        for y in range(max(0, int(cy - r_out - 1)), min(self.h, int(cy + r_out + 2))):
            for x in range(max(0, int(cx - r_out - 1)), min(self.w, int(cx + r_out + 2))):
                d2 = (x - cx) ** 2 + (y - cy) ** 2
                if ri2 <= d2 <= ro2:
                    self.set_px(x, y, col)

    def draw_arc(self, cx, cy, r_in, r_out, a0_deg, a1_deg, col):
        ri2, ro2 = r_in * r_in, r_out * r_out
        for y in range(max(0, int(cy - r_out - 1)), min(self.h, int(cy + r_out + 2))):
            for x in range(max(0, int(cx - r_out - 1)), min(self.w, int(cx + r_out + 2))):
                d2 = (x - cx) ** 2 + (y - cy) ** 2
                if ri2 <= d2 <= ro2:
                    ang = math.degrees(math.atan2(y - cy, x - cx)) % 360.0
                    a0, a1 = a0_deg % 360.0, a1_deg % 360.0
                    in_arc = (a0 <= ang <= a1) if a0 <= a1 else (ang >= a0 or ang <= a1)
                    if in_arc:
                        self.set_px(x, y, col)

    def draw_line(self, x0, y0, x1, y1, width, col):
        steps = max(2, int(math.hypot(x1 - x0, y1 - y0) * 1.5))
        r = width * 0.5
        for i in range(steps + 1):
            t = i / steps
            px = x0 + (x1 - x0) * t
            py = y0 + (y1 - y0) * t
            if r <= 0.8:
                self.set_px(int(round(px)), int(round(py)), col)
            else:
                self.fill_circle(px, py, r, col)

    def apply_crt_scanlines(self, step=4, scan_dark=0.22):
        for y in range(self.h):
            vy = abs((y / max(1, self.h - 1)) * 2.0 - 1.0)
            row_mul = (1.0 - scan_dark) if (y % step == 0) else 1.0
            for x in range(self.w):
                vx = abs((x / max(1, self.w - 1)) * 2.0 - 1.0)
                vig = max(0.55, 1.0 - 0.30 * (vx * vx + vy * vy) * 0.5) * row_mul
                idx = (y * self.w + x) * 4
                self.buf[idx] *= vig
                self.buf[idx + 1] *= vig
                self.buf[idx + 2] *= vig

    def to_blender_image(self, name):
        img = bpy.data.images.get(name)
        if img is not None:
            bpy.data.images.remove(img)
        img = bpy.data.images.new(name, width=self.w, height=self.h, alpha=True)
        img.pixels.foreach_set(self.buf)
        img.pack()
        return img


def make_textured_screen_mat(name, image, emission_strength=1.8, roughness=0.14):
    mat = bpy.data.materials.new(name=name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes.get("Principled BSDF")
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = image
    nt.links.new(tex.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = roughness
    bsdf.inputs["Metallic"].default_value = 0.05
    if "Emission Color" in bsdf.inputs:
        nt.links.new(tex.outputs["Color"], bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = emission_strength
    return mat


def build_instrument_textures():
    ivory = (0.94, 0.91, 0.80, 1.0)
    red = (0.96, 0.22, 0.18, 1.0)
    green = (0.28, 0.88, 0.44, 1.0)
    amber = (0.98, 0.68, 0.16, 1.0)
    cyan = (0.25, 0.90, 0.98, 1.0)
    dark_bg = (0.04, 0.05, 0.06, 1.0)

    # 1. Speedometer Dial (256x256)
    c_spd = Canvas2D(256, 256, dark_bg)
    c_spd.draw_ring(128, 128, 114, 122, (0.24, 0.26, 0.28, 1.0))
    c_spd.draw_arc(128, 128, 98, 108, 135, 240, green)
    c_spd.draw_arc(128, 128, 98, 108, 30, 135, amber)
    c_spd.draw_arc(128, 128, 98, 108, 315, 30, red)
    for i in range(25):
        a = math.radians(225.0 - i * (270.0 / 24.0))
        r_in = 84 if i % 4 == 0 else 94
        w = 3.0 if i % 4 == 0 else 1.5
        c_spd.draw_line(128 + r_in * math.cos(a), 128 + r_in * math.sin(a),
                        128 + 110 * math.cos(a), 128 + 110 * math.sin(a), w, ivory)
    # Needle pointing ~120 km/h
    na = math.radians(132.0)
    c_spd.draw_line(128, 128, 128 + 88 * math.cos(na), 128 + 88 * math.sin(na), 4.0, red)
    c_spd.fill_circle(128, 128, 12, (0.72, 0.74, 0.78, 1.0))

    # 2. Altimeter Dial (256x256)
    c_alt = Canvas2D(256, 256, dark_bg)
    c_alt.draw_ring(128, 128, 114, 122, (0.24, 0.26, 0.28, 1.0))
    for i in range(20):
        a = math.radians(90.0 - i * 18.0)
        r_in = 84 if i % 2 == 0 else 94
        c_alt.draw_line(128 + r_in * math.cos(a), 128 + r_in * math.sin(a),
                        128 + 110 * math.cos(a), 128 + 110 * math.sin(a), 2.5 if i % 2 == 0 else 1.5, ivory)
    c_alt.draw_line(128, 128, 128 + 60 * math.cos(math.radians(40)), 128 + 60 * math.sin(math.radians(40)), 5.0, ivory)
    c_alt.draw_line(128, 128, 128 + 90 * math.cos(math.radians(150)), 128 + 90 * math.sin(math.radians(150)), 3.0, red)
    c_alt.fill_circle(128, 128, 11, (0.72, 0.74, 0.78, 1.0))

    # 3. Artificial Horizon (256x256)
    c_hor = Canvas2D(256, 256, (0.14, 0.42, 0.74, 1.0))
    c_hor.fill_rect(0, 0, 256, 128, (0.36, 0.22, 0.12, 1.0))
    c_hor.draw_line(20, 128, 236, 128, 3.0, ivory)
    for dy in (-36, -18, 18, 36):
        c_hor.draw_line(92, 128 + dy, 164, 128 + dy, 2.0, ivory)
    c_hor.draw_line(72, 128, 108, 128, 4.0, amber)
    c_hor.draw_line(148, 128, 184, 128, 4.0, amber)
    c_hor.draw_ring(128, 128, 114, 128, (0.06, 0.07, 0.08, 1.0))

    # 4. Generic Gauge (256x256)
    c_g = Canvas2D(256, 256, dark_bg)
    c_g.draw_ring(128, 128, 114, 122, (0.24, 0.26, 0.28, 1.0))
    c_g.draw_arc(128, 128, 92, 104, 120, 230, green)
    c_g.draw_arc(128, 128, 92, 104, 310, 45, red)
    for i in range(13):
        a = math.radians(220.0 - i * (260.0 / 12.0))
        c_g.draw_line(128 + 86 * math.cos(a), 128 + 86 * math.sin(a),
                      128 + 108 * math.cos(a), 128 + 108 * math.sin(a), 2.5, ivory)
    c_g.draw_line(128, 128, 128 + 82 * math.cos(math.radians(78)), 128 + 82 * math.sin(math.radians(78)), 4.0, amber)
    c_g.fill_circle(128, 128, 10, (0.72, 0.74, 0.78, 1.0))

    # 5. Center Peninsula Map CRT (512x512)
    c_map = Canvas2D(512, 512, (0.04, 0.22, 0.34, 1.0))
    # Grid lines
    for g in range(64, 512, 64):
        c_map.draw_line(g, 0, g, 512, 1.5, (0.10, 0.42, 0.56, 0.45))
        c_map.draw_line(0, g, 512, g, 1.5, (0.10, 0.42, 0.56, 0.45))
    # Left soft-key menu strip
    c_map.fill_rect(8, 24, 92, 488, (0.03, 0.14, 0.24, 1.0))
    for k in range(7):
        ky = 50 + k * 62
        c_map.fill_rect(14, ky, 86, ky + 42, (0.08, 0.30, 0.46, 1.0))
    # Peninsula landmass silhouette (deep jade-green, zero white blowout)
    land_col = (0.16, 0.50, 0.38, 1.0)
    poly_pts = [
        (200, 440), (260, 460), (330, 430), (360, 360), (320, 290),
        (340, 210), (330, 110), (260, 85), (220, 120), (235, 220),
        (210, 300), (175, 360)
    ]
    for y in range(80, 470):
        xs = []
        for i in range(len(poly_pts)):
            x0, y0 = poly_pts[i]
            x1, y1 = poly_pts[(i + 1) % len(poly_pts)]
            if (y0 <= y < y1) or (y1 <= y < y0):
                xs.append(x0 + (y - y0) * (x1 - x0) / (y1 - y0))
        xs.sort()
        for j in range(0, len(xs) - 1, 2):
            c_map.fill_rect(xs[j], y, xs[j + 1], y + 1, land_col)
    # Glowing route + capital star + compass rose
    c_map.draw_line(245, 310, 305, 220, 3.0, amber)
    c_map.fill_circle(245, 310, 9, red)
    c_map.draw_ring(428, 116, 26, 30, cyan)
    c_map.draw_line(428, 80, 428, 152, 2.0, cyan)
    c_map.draw_line(392, 116, 464, 116, 2.0, cyan)

    # 6. Right Radar / Flight Info CRT (512x512)
    c_rad = Canvas2D(512, 512, (0.03, 0.14, 0.28, 1.0))
    for g in range(64, 512, 64):
        c_rad.draw_line(g, 0, g, 512, 1.2, (0.12, 0.45, 0.72, 0.35))
        c_rad.draw_line(0, g, 512, g, 1.2, (0.12, 0.45, 0.72, 0.35))
    c_rad.draw_ring(290, 256, 120, 124, (0.18, 0.70, 0.90, 0.55))
    c_rad.draw_ring(290, 256, 65, 68, (0.18, 0.70, 0.90, 0.45))
    # Flight path & waypoints
    c_rad.draw_line(190, 130, 275, 235, 3.5, cyan)
    c_rad.draw_line(275, 235, 395, 360, 3.5, cyan)
    for wx, wy in [(190, 130), (275, 235), (395, 360)]:
        c_rad.fill_circle(wx, wy, 8, red)
    # Left telemetry bars
    c_rad.fill_rect(18, 28, 148, 484, (0.02, 0.09, 0.20, 1.0))
    for k in range(6):
        by = 64 + k * 66
        c_rad.fill_rect(30, by, 134, by + 18, (0.12, 0.54, 0.80, 1.0))

    # 7. Retro Radio Equalizer Display (256x128)
    c_rio = Canvas2D(256, 128, (0.03, 0.08, 0.08, 1.0))
    for k in range(4):
        ry = 22 + k * 24
        c_rio.fill_rect(16, ry, 180, ry + 8, cyan)
    for b in range(6):
        bh = 24 + (b * 13) % 72
        c_rio.fill_rect(198 + b * 9, 18, 204 + b * 9, 18 + bh, green if b < 4 else amber)

    c_map.apply_crt_scanlines(step=4, scan_dark=0.24)
    c_rad.apply_crt_scanlines(step=4, scan_dark=0.24)
    c_rio.apply_crt_scanlines(step=3, scan_dark=0.26)

    return {
        "screen_map": make_textured_screen_mat("Mat_ScreenMap", c_map.to_blender_image("Tex_Screen_Map"), 1.05),
        "screen_radar": make_textured_screen_mat("Mat_ScreenRadar", c_rad.to_blender_image("Tex_Screen_Radar"), 1.05),
        "screen_radio": make_textured_screen_mat("Mat_ScreenRadio", c_rio.to_blender_image("Tex_Screen_Radio"), 0.95),
        "dial_speed": make_textured_screen_mat("Mat_DialSpeed", c_spd.to_blender_image("Tex_Dial_Speed"), 0.55),
        "dial_alt": make_textured_screen_mat("Mat_DialAlt", c_alt.to_blender_image("Tex_Dial_Alt"), 0.55),
        "dial_horizon": make_textured_screen_mat("Mat_DialHorizon", c_hor.to_blender_image("Tex_Dial_Horizon"), 0.55),
        "dial_gauge": make_textured_screen_mat("Mat_DialGauge", c_g.to_blender_image("Tex_Dial_Gauge"), 0.55),
    }


def add_uv_plane(name, w, h, center, col, mat, rot=(0, 0, 0)):
    """Create a UV-mapped quad facing -Y (toward driver) before rotation."""
    bm = bmesh.new()
    hw, hh = 0.5 * w, 0.5 * h
    v0 = bm.verts.new((-hw, 0.0, -hh))
    v1 = bm.verts.new((hw, 0.0, -hh))
    v2 = bm.verts.new((hw, 0.0, hh))
    v3 = bm.verts.new((-hw, 0.0, hh))
    f = bm.faces.new((v0, v1, v2, v3))
    uv_layer = bm.loops.layers.uv.new("UVMap")
    uvs = [(0.0, 0.0), (1.0, 0.0), (1.0, 1.0), (0.0, 1.0)]
    for loop, uv in zip(f.loops, uvs):
        loop[uv_layer].uv = uv
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    col.objects.link(obj)
    obj.location = center
    obj.rotation_euler = rot
    obj.data.materials.append(mat)
    return obj


def add_uv_disc(name, r, center, col, mat, rot=(0, 0, 0), segs=32):
    """Create a UV-mapped circular dial face facing -Y (toward driver) before rotation."""
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")
    vc = bm.verts.new((0.0, 0.0, 0.0))
    ring = []
    for i in range(segs):
        a = 2.0 * math.pi * i / segs
        ring.append(bm.verts.new((r * math.cos(a), 0.0, r * math.sin(a))))
    for i in range(segs):
        ni = (i + 1) % segs
        f = bm.faces.new((vc, ring[i], ring[ni]))
        f.loops[0][uv_layer].uv = (0.5, 0.5)
        for k, v in enumerate((ring[i], ring[ni])):
            f.loops[k + 1][uv_layer].uv = (0.5 + 0.5 * (v.co.x / r), 0.5 + 0.5 * (v.co.z / r))
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    col.objects.link(obj)
    obj.location = center
    obj.rotation_euler = rot
    obj.data.materials.append(mat)
    return obj


def add_recessed_hood(name, w, h, depth, center, col, mat, wall_t=0.022):
    """Build a single watertight continuous 3D mitered rectangular shroud frame (zero 4-bar corner notches)."""
    bm = bmesh.new()
    hw_i, hh_i = 0.5 * w, 0.5 * h
    hw_o, hh_o = hw_i + wall_t, hh_i + wall_t
    hd = 0.5 * depth

    def make_ring(hw, hh, y_val):
        return [
            bm.verts.new((-hw, y_val, -hh)),
            bm.verts.new((hw, y_val, -hh)),
            bm.verts.new((hw, y_val, hh)),
            bm.verts.new((-hw, y_val, hh)),
        ]

    fi = make_ring(hw_i, hh_i, -hd)
    fo = make_ring(hw_o, hh_o, -hd)
    bi = make_ring(hw_i, hh_i, hd)
    bo = make_ring(hw_o, hh_o, hd)

    for k in range(4):
        nk = (k + 1) % 4
        bm.faces.new((fo[k], fo[nk], fi[nk], fi[k]))  # front rim
        bm.faces.new((bi[k], bi[nk], bo[nk], bo[k]))  # back rim
        bm.faces.new((bo[k], bo[nk], fo[nk], fo[k]))  # outer wall
        bm.faces.new((fi[k], fi[nk], bi[nk], bi[k]))  # inner aperture wall

    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bmesh.ops.bevel(bm, geom=list(bm.edges), offset=0.004, segments=3, affect='EDGES', clamp_overlap=True)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    col.objects.link(obj)
    obj.location = center
    obj.data.materials.append(mat)
    apply_clean_normals(obj, angle_deg=38.0)
    return obj


def add_corner_screws(name, cx, cy, cz, hw, hh, col, mat):
    for sx in (-1.0, 1.0):
        for sz in (-1.0, 1.0):
            add_cylinder(f"{name}_{sx:.0f}_{sz:.0f}", 0.007, 0.012, (cx + sx * hw, cy, cz + sz * hh), col, mat, segs=6, rot=(math.radians(90), 0, 0))


def build_pivoted_mesh(name, pivot_pos, part_objs, col, mat, smooth_angle=35.0):
    """Merge helper part_objs into one clean mesh whose object origin sits exactly at pivot_pos."""
    bpy.context.view_layer.update()
    piv = Vector(pivot_pos)
    bm = bmesh.new()
    for o in part_objs:
        mw = o.matrix_world
        me = o.data
        v_map = {}
        for v in me.vertices:
            wco = mw @ v.co
            v_map[v.index] = bm.verts.new(wco - piv)
        for p in me.polygons:
            try:
                bm.faces.new([v_map[vi] for vi in p.vertices])
            except ValueError:
                pass
        bpy.data.objects.remove(o, do_unlink=True)
        bpy.data.meshes.remove(me)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    col.objects.link(obj)
    obj.location = piv
    obj.data.materials.append(mat)
    apply_clean_normals(obj, angle_deg=smooth_angle)
    return obj


def add_3d_dial_needle(name, dial_center, needle_len, angle_deg, col, mat):
    """Create a physical 3D tapered gauge needle pivoted at the exact dial center."""
    piv = Vector(dial_center)
    rad = math.radians(angle_deg)
    # Build needle pointing along +Z in local space, then rotate around Y (dial axis)
    bm = bmesh.new()
    # Tapered diamond blade + hub collar
    pts_base = [
        bm.verts.new((-0.0045, 0.0, -0.014)),
        bm.verts.new((0.0045, 0.0, -0.014)),
        bm.verts.new((0.0014, 0.0, needle_len)),
        bm.verts.new((-0.0014, 0.0, needle_len)),
    ]
    pts_front = [
        bm.verts.new((-0.0045, -0.003, -0.014)),
        bm.verts.new((0.0045, -0.003, -0.014)),
        bm.verts.new((0.0014, -0.002, needle_len)),
        bm.verts.new((-0.0014, -0.002, needle_len)),
    ]
    bm.faces.new(pts_base[::-1])
    bm.faces.new(pts_front)
    for k in range(4):
        nk = (k + 1) % 4
        bm.faces.new((pts_base[k], pts_base[nk], pts_front[nk], pts_front[k]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new(name, mesh)
    col.objects.link(obj)
    obj.location = piv
    obj.rotation_euler = (0.0, rad, 0.0)
    obj.data.materials.append(mat)
    return obj


def build_part3_cockpit_dash(mats):
    mats.update({
        "dash_olive": make_mat(
            "dash_olive", (0.065, 0.082, 0.068),
            metallic=0.68, roughness=0.46, ao_strength=0.45, rough_var=0.10, bump_strength=0.032, noise_scale=42.0
        ),
        "dash_leather": make_mat(
            "dash_leather", (0.045, 0.040, 0.036),
            metallic=0.02, roughness=0.68, ao_strength=0.35, rough_var=0.08, bump_strength=0.030, noise_scale=65.0
        ),
        "guard_yellow": make_mat(
            "guard_yellow", (0.48, 0.30, 0.04),
            metallic=0.35, roughness=0.42, ao_strength=0.40, rough_var=0.08, bump_strength=0.020
        ),
        "paint_red_metal": make_mat(
            "paint_red_metal", (0.52, 0.035, 0.03),
            metallic=0.30, roughness=0.28, coat=0.50, coat_rough=0.14, ao_strength=0.35, bump_strength=0.015
        ),
        "glow_red": make_mat("glow_red", (1.0, 0.16, 0.14), metallic=0.0, roughness=0.20, emission=(1.0, 0.14, 0.12), emission_strength=1.8),
        "glow_green": make_mat("glow_green", (0.18, 0.92, 0.38), metallic=0.0, roughness=0.20, emission=(0.16, 0.92, 0.36), emission_strength=1.8),
    })
    mats["glow_amber"] = make_mat("glow_amber_led", (1.0, 0.56, 0.10), metallic=0.0, roughness=0.20, emission=(1.0, 0.52, 0.08), emission_strength=1.8)
    tex_mats = build_instrument_textures()
    mats.update(tex_mats)

    col = bpy.data.collections.new("WF_Chollima_Part3_CockpitDash")
    bpy.context.scene.collection.children.link(col)

    # All dashboard elements strictly inside |x|<=1.14, y=2.92..3.60, z=0.68..1.52 (zero hull poke-through!)
    # 1. Main Sculpted Cast Olive-Iron Dashboard Body, Matte Leather Brow & Sleek 2-Zone Center Tunnel Console
    add_beveled_box("Dash_MainConsole", (2.22, 0.62, 0.72), (0.0, 3.26, 1.06), col, mats["dash_olive"], bevel_width=0.035, bevel_segs=3)
    add_beveled_box("Dash_GlareshieldBrow", (2.26, 0.56, 0.10), (0.0, 3.22, 1.44), col, mats["dash_leather"], bevel_width=0.035, bevel_segs=3)
    # Recessed under-brow instrument backlight bar & engraved 0721 chassis serial plaque
    add_beveled_box("Dash_BrowBacklight", (1.92, 0.024, 0.016), (0.0, 2.95, 1.388), col, mats.get("glow_cabin_warm", mats["glow_amber"]), bevel_width=0.004)
    add_beveled_box("Dash_SerialPlaqueFrame", (0.16, 0.010, 0.044), (-0.70, 2.950, 1.355), col, mats["dark_metal"], bevel_width=0.002)
    add_beveled_box("Dash_SerialPlaque", (0.14, 0.012, 0.032), (-0.70, 2.946, 1.355), col, mats["trim_gold"], bevel_width=0.002)
    # 2-zone center tunnel console: front 45-deg sloped instrument deck + rear flat prop tray (top at z=0.78)
    add_beveled_box("Dash_SlopedDeck", (0.58, 0.24, 0.18), (0.0, 2.81, 0.74), col, mats["dash_olive"], bevel_width=0.02, bevel_segs=3, rot=(math.radians(-42), 0, 0))
    add_beveled_box("Dash_CenterTray", (0.58, 0.56, 0.12), (0.0, 2.44, 0.72), col, mats["dash_olive"], bevel_width=0.02, bevel_segs=3)
    for sx in (-0.28, 0.28):
        add_beveled_box(f"Dash_TrayLip_{sx:.2f}", (0.022, 0.54, 0.022), (sx, 2.44, 0.785), col, mats["dark_metal"], bevel_width=0.005)

    # Dark anodized bay divider rails
    for dx in (-0.36, 0.36):
        add_beveled_box(f"Dash_BayDivider_{dx:.2f}", (0.024, 0.045, 0.64), (dx, 2.935, 1.08), col, mats["dark_metal"], bevel_width=0.006)

    # 2. Left Bay: Machined Multi-Part Analog Dials (Speed & Altitude) + 3D Physical Needles + Sub-Gauges + Retro Radio
    for dx, dz, mat_k, tag, n_ang in [
        (-0.84, 1.24, "dial_speed", "Speed", -42.0),
        (-0.54, 1.24, "dial_alt", "Alt", 58.0),
    ]:
        add_cylinder(f"Dash_DialHousing_{tag}", 0.128, 0.055, (dx, 2.94, dz), col, mats["dark_metal"], segs=32, rot=(math.radians(90), 0, 0))
        add_torus_ring(f"Dash_DialChromeRim_{tag}", 0.114, 0.011, (dx, 2.912, dz), col, mats["steel_bright"], segs=32, minor_segs=10, rot=(math.radians(90), 0, 0))
        add_uv_disc(f"Dash_DialFace_{tag}", 0.108, (dx, 2.910, dz), col, mats[mat_k])
        add_3d_dial_needle(f"Ctrl_DialNeedle_{tag}", (dx, 2.905, dz), 0.088, n_ang, col, mats["paint_red_metal"])
        add_cylinder(f"Dash_DialCap_{tag}", 0.012, 0.008, (dx, 2.903, dz), col, mats["steel_bright"], segs=14, rot=(math.radians(90), 0, 0))

    for dx, tag in [(-0.84, "SandEnergy"), (-0.54, "EngTemp")]:
        add_beveled_box(f"Dash_SubGaugeBack_{tag}", (0.22, 0.03, 0.12), (dx, 2.945, 1.03), col, mats["dark_metal"], bevel_width=0.008)
        add_recessed_hood(f"Dash_SubGaugeHood_{tag}", 0.18, 0.09, 0.035, (dx, 2.922, 1.03), col, mats["dark_metal"], wall_t=0.014)
        add_uv_plane(f"Dash_SubGaugeFace_{tag}", 0.18, 0.09, (dx, 2.926, 1.03), col, mats["dial_gauge"])

    # Lower-Left Retro Radio Receiver with Individually Pivoted Knurled Knobs
    add_beveled_box("Dash_RadioPlate", (0.52, 0.04, 0.18), (-0.70, 2.94, 0.84), col, mats["dark_metal"], bevel_width=0.008)
    add_recessed_hood("Dash_RadioHood", 0.38, 0.13, 0.04, (-0.64, 2.915, 0.84), col, mats["dark_metal"], wall_t=0.016)
    add_uv_plane("Dash_RadioScreen", 0.38, 0.13, (-0.64, 2.918, 0.84), col, mats["screen_radio"])
    for ki, kz in enumerate((0.80, 0.88)):
        k_body = add_cylinder(f"_tmp_rk_{ki}", 0.022, 0.035, (-0.90, 2.90, kz), col, mats["dark_metal"], segs=18, rot=(math.radians(90), 0, 0))
        k_cap = add_cylinder(f"_tmp_rc_{ki}", 0.015, 0.012, (-0.90, 2.880, kz), col, mats["steel_bright"], segs=14, rot=(math.radians(90), 0, 0))
        build_pivoted_mesh(f"Ctrl_RadioKnob_{ki}", (-0.90, 2.915, kz), [k_body, k_cap], col, mats["dark_metal"])

    # 3. Center Bay: Deep-Hooded Peninsula Map CRT + Individually Pivoted Interactive Controls
    add_beveled_box("Dash_MapCRTBack", (0.64, 0.04, 0.34), (0.0, 2.94, 1.24), col, mats["dark_metal"], bevel_width=0.008)
    add_recessed_hood("Dash_MapCRTHood", 0.56, 0.28, 0.055, (0.0, 2.905, 1.24), col, mats["dark_metal"], wall_t=0.024)
    add_uv_plane("Dash_MapCRTScreen", 0.56, 0.28, (0.0, 2.918, 1.24), col, mats["screen_map"])
    add_corner_screws("Dash_MapScrew", 0.0, 2.915, 1.24, 0.30, 0.15, col, mats["steel_bright"])
    for k in range(5):
        sk = add_beveled_box(f"_tmp_msk_{k}", (0.020, 0.022, 0.030), (-0.30, 2.895, 1.33 - k * 0.045), col, mats["steel_bright"], bevel_width=0.004)
        build_pivoted_mesh(f"Ctrl_MapSoftKey_{k}", (-0.30, 2.906, 1.33 - k * 0.045), [sk], col, mats["steel_bright"])

    # Middle 5-Switch Sand-Energy Panel: Individually Pivoted Toggle Bats (`Ctrl_ToggleSwitch_0..4`)
    add_beveled_box("Dash_SwitchPanel", (0.42, 0.04, 0.18), (-0.08, 2.935, 0.97), col, mats["dash_olive"], bevel_width=0.008)
    add_corner_screws("Dash_SwitchScrew", -0.08, 2.912, 0.97, 0.19, 0.075, col, mats["steel_bright"])
    for si in range(5):
        sx = -0.22 + si * 0.07
        add_cylinder(f"Dash_ToggleWasher_{si}", 0.017, 0.006, (sx, 2.913, 0.958), col, mats["dark_metal"], segs=18, rot=(math.radians(90), 0, 0))
        add_cylinder(f"Dash_ToggleNut_{si}", 0.012, 0.012, (sx, 2.907, 0.958), col, mats["steel_bright"], segs=6, rot=(math.radians(90), 0, 0))
        add_cylinder(f"Dash_ToggleBushing_{si}", 0.008, 0.014, (sx, 2.900, 0.958), col, mats["steel_bright"], segs=14, rot=(math.radians(90), 0, 0))
        add_cylinder(f"Dash_ToggleBoot_{si}", 0.0065, 0.010, (sx, 2.893, 0.958), col, mats["rubber_seal"], segs=14, rot=(math.radians(90), 0, 0))
        bat = add_cylinder(f"_tmp_bat_{si}", 0.0038, 0.042, (sx, 2.878, 0.970), col, mats["steel_bright"], segs=14, rot=(math.radians(56), 0, 0), radius2=0.0072)
        tip = add_uv_sphere(f"_tmp_tip_{si}", 0.0075, (sx, 2.861, 0.982), col, mats["steel_bright"], segs=14, rings=10)
        build_pivoted_mesh(f"Ctrl_ToggleSwitch_{si}", (sx, 2.893, 0.958), [bat, tip], col, mats["steel_bright"])
        add_beveled_box(f"Dash_TogglePlate_{si}", (0.042, 0.006, 0.016), (sx, 2.913, 0.922), col, mats["trim_gold"], bevel_width=0.002)
        add_cylinder(f"Dash_ToggleLEDRing_{si}", 0.011, 0.010, (sx, 2.910, 1.015), col, mats["dark_metal"], segs=14, rot=(math.radians(90), 0, 0))
        add_cylinder(f"Dash_ToggleLED_{si}", 0.007, 0.014, (sx, 2.903, 1.015), col, mats["glow_green" if si != 2 else "glow_amber"], segs=14, rot=(math.radians(90), 0, 0))

    # Sculpted Guarded Crimson-Red Metal Emergency Stop (`Ctrl_EStop_Guard` + `Ctrl_EStop_Button`)
    add_beveled_box("Dash_EStopPlate", (0.15, 0.04, 0.18), (0.22, 2.935, 0.97), col, mats["guard_yellow"], bevel_width=0.008)
    add_corner_screws("Dash_EStopScrew", 0.22, 2.912, 0.97, 0.06, 0.075, col, mats["dark_metal"])
    add_cylinder("Dash_EStopCollar", 0.036, 0.022, (0.22, 2.904, 0.96), col, mats["dark_metal"], segs=20, rot=(math.radians(90), 0, 0))
    eb = add_cylinder("_tmp_ebtn", 0.028, 0.032, (0.22, 2.888, 0.96), col, mats["paint_red_metal"], segs=24, rot=(math.radians(90), 0, 0), radius2=0.032)
    build_pivoted_mesh("Ctrl_EStop_Button", (0.22, 2.900, 0.96), [eb], col, mats["paint_red_metal"])
    guard_parts = [
        add_beveled_box("_tmp_ewL", (0.010, 0.048, 0.088), (0.168, 2.888, 0.975), col, mats["paint_red_metal"], bevel_width=0.003),
        add_beveled_box("_tmp_ewR", (0.010, 0.048, 0.088), (0.272, 2.888, 0.975), col, mats["paint_red_metal"], bevel_width=0.003),
        add_beveled_box("_tmp_eh", (0.114, 0.042, 0.014), (0.22, 2.890, 1.020), col, mats["paint_red_metal"], bevel_width=0.003),
    ]
    build_pivoted_mesh("Ctrl_EStop_Guard", (0.22, 2.890, 1.020), guard_parts, col, mats["paint_red_metal"])

    # Radio Handset + True 12-Turn Helical Coiled Cord
    add_beveled_box("Dash_HandsetBody", (0.052, 0.052, 0.17), (0.37, 2.89, 0.96), col, mats["dark_metal"], bevel_width=0.014)
    add_beveled_box("Dash_HandsetCradle", (0.062, 0.04, 0.08), (0.37, 2.925, 0.96), col, mats["steel_bright"], bevel_width=0.008)
    cord_pts = []
    turns = 12
    steps = turns * 8
    for i in range(steps + 1):
        t = i / steps
        ang = t * turns * 2.0 * math.pi
        cy_base = lerp_val(2.89, 2.83, t) - 0.045 * math.sin(t * math.pi)
        cz_base = lerp_val(0.87, 0.80, t) - 0.06 * math.sin(t * math.pi)
        cx_base = lerp_val(0.37, 0.27, t)
        cord_pts.append((cx_base + 0.012 * math.cos(ang), cy_base + 0.012 * math.sin(ang), cz_base))
    add_pipe("Dash_HandsetCord", cord_pts, 0.0055, col, mats["rubber_seal"], segs=6)

    # Lower 42-deg Sloped Autopilot Readout + 3 Individually Pivoted Tactile Buttons
    add_uv_plane("Dash_AutopilotScreen", 0.26, 0.10, (-0.12, 2.728, 0.832), col, mats["screen_radio"], rot=(math.radians(-48), 0, 0))
    for bi in range(3):
        bx = 0.08 + bi * 0.068
        add_beveled_box(f"Dash_SafetyBtnBezel_{bi}", (0.048, 0.042, 0.016), (bx, 2.744, 0.815), col, mats["dark_metal"], bevel_width=0.004, rot=(math.radians(-42), 0, 0))
        b_mat = mats["glow_amber" if bi < 2 else "paint_red_metal"]
        ab = add_beveled_box(f"_tmp_ab_{bi}", (0.036, 0.030, 0.018), (bx, 2.735, 0.825), col, b_mat, bevel_width=0.004, rot=(math.radians(-42), 0, 0))
        build_pivoted_mesh(f"Ctrl_AutopilotBtn_{bi}", (bx, 2.740, 0.820), [ab], col, b_mat)

    # 4. Right Bay: Multi-Part 4-Gauge Cluster + 3D Needles + Deep-Hooded Flight Info Radar CRT
    for dx, dz, mat_k, tag, n_ang in [
        (0.56, 1.30, "dial_horizon", "Horizon", 90.0),
        (0.84, 1.30, "dial_gauge", "FuelFlow", 14.0),
        (0.56, 1.12, "dial_gauge", "Battery", -18.0),
        (0.84, 1.12, "dial_alt", "AirPress", -64.0),
    ]:
        add_cylinder(f"Dash_RGaugeHousing_{tag}", 0.078, 0.045, (dx, 2.94, dz), col, mats["dark_metal"], segs=28, rot=(math.radians(90), 0, 0))
        add_torus_ring(f"Dash_RGaugeRim_{tag}", 0.068, 0.008, (dx, 2.916, dz), col, mats["steel_bright"], segs=28, minor_segs=8, rot=(math.radians(90), 0, 0))
        add_uv_disc(f"Dash_RGaugeFace_{tag}", 0.064, (dx, 2.914, dz), col, mats[mat_k])
        add_3d_dial_needle(f"Ctrl_DialNeedle_{tag}", (dx, 2.910, dz), 0.050, n_ang, col, mats["paint_red_metal" if tag != "Horizon" else "trim_gold"])
        add_cylinder(f"Dash_RGaugeCap_{tag}", 0.008, 0.006, (dx, 2.908, dz), col, mats["steel_bright"], segs=12, rot=(math.radians(90), 0, 0))

    add_beveled_box("Dash_RadarCRTBack", (0.58, 0.04, 0.24), (0.72, 2.94, 0.88), col, mats["dark_metal"], bevel_width=0.008)
    add_recessed_hood("Dash_RadarCRTHood", 0.44, 0.19, 0.05, (0.68, 2.905, 0.88), col, mats["dark_metal"], wall_t=0.020)
    add_uv_plane("Dash_RadarCRTScreen", 0.44, 0.19, (0.68, 2.918, 0.88), col, mats["screen_radar"])
    add_corner_screws("Dash_RadarScrew", 0.72, 2.916, 0.88, 0.27, 0.105, col, mats["steel_bright"])
    for bi in range(4):
        rb = add_beveled_box(f"_tmp_rb_{bi}", (0.030, 0.022, 0.026), (0.95, 2.905, 0.94 - bi * 0.04), col, mats["steel_bright"], bevel_width=0.004)
        build_pivoted_mesh(f"Ctrl_RadarBtn_{bi}", (0.95, 2.915, 0.94 - bi * 0.04), [rb], col, mats["steel_bright"])


def lerp_val(a, b, t):
    return a + (b - a) * t


def main():
    clear_scene()
    mats = create_materials()
    build_part1_hull(mats)
    build_part2_propulsion_roof(mats)
    build_part3_cockpit_dash(mats)
    scene, cam = setup_render()

    # Tone down exterior sky fill inside cockpit render so instruments & shadows stay rich and moody
    sky_fill = bpy.data.objects.get("SkyFill")
    if sky_fill and sky_fill.data:
        sky_fill.data.energy = 180.0

    # Balanced warm cab bounce light (24 W instead of 120 W — zero washed-out plastic glare!)
    cab_light = bpy.data.lights.new("CockpitFill", type='AREA')
    cab_light.energy = 24.0
    cab_light.color = (1.0, 0.88, 0.72)
    cab_light.size = 1.4
    cl_obj = bpy.data.objects.new("CockpitFill", cab_light)
    scene.collection.objects.link(cl_obj)
    cl_obj.location = (0.0, 2.25, 2.15)
    cl_obj.rotation_euler = (Vector((0.0, 3.05, 1.05)) - cl_obj.location).to_track_quat('-Z', 'Y').to_euler()

    def render_p3(loc, target, out_name, lens=32):
        cam.data.lens = lens
        cam.location = Vector(loc)
        cam.rotation_euler = (Vector(target) - cam.location).to_track_quat('-Z', 'Y').to_euler()
        scene.render.filepath = os.path.join(PREVIEW_DIR, out_name)
        bpy.ops.render.render(write_still=True)

    render_p3((0.0, 1.62, 1.54), (0.0, 3.05, 1.08), "p3_01_cockpit_driver_pov.png", lens=24)
    render_p3((0.08, 2.22, 1.15), (0.0, 2.91, 0.99), "p3_02_center_switches_closeup.png", lens=36)
    render_p3((-0.15, 2.15, 1.25), (0.68, 2.93, 1.08), "p3_03_gauges_radar_closeup.png", lens=38)
    print("PART3_BUILD_OK")


if __name__ == "__main__":
    main()
