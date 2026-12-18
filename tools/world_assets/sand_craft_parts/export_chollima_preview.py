import math
import os
import sys
import bpy
import bmesh

SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

from part1_chollima_hull import clear_scene, create_materials, build_part1_hull
from part2_chollima_propulsion_roof import build_part2_propulsion_roof
from part3_chollima_cockpit_dash import build_part3_cockpit_dash
from part4_chollima_cockpit_props import build_part4_cockpit_props
from part5_chollima_living_cabin import build_part5_living_cabin

PROJECT_ROOT = os.path.abspath(os.path.join(SCRIPT_DIR, "..", "..", ".."))
OUT_FBX = os.path.join(PROJECT_ROOT, "Assets", "Resources", "Models", "World", "WF_SandCraft_Chollima.fbx")
TEX_DIR = os.path.join(PROJECT_ROOT, "Assets", "Resources", "Models", "World", "Textures", "Chollima")

COCKPIT_IMAGES = (
    "Tex_Screen_Map",
    "Tex_Screen_Radar",
    "Tex_Screen_Radio",
    "Tex_Dial_Speed",
    "Tex_Dial_Alt",
    "Tex_Dial_Horizon",
    "Tex_Dial_Gauge",
    "Tex_Cabin_TV",
    "Tex_Cabin_Poster",
    "Tex_Cabin_SpecPlaque",
    "Tex_Cabin_Scroll",
)


def _hash2(ix, iy, seed=0):
    n = (ix * 374761393 + iy * 668265263 + seed * 1442695041) & 0xFFFFFFFF
    n = (n ^ (n >> 13)) * 1274126177 & 0xFFFFFFFF
    return ((n ^ (n >> 16)) & 0xFFFFFF) / float(0x1000000)


def _tile_noise(u, v, period, seed=0):
    gx = u * period
    gy = v * period
    ix = int(math.floor(gx)) % period
    iy = int(math.floor(gy)) % period
    nx = (ix + 1) % period
    ny = (iy + 1) % period
    fx = gx - math.floor(gx)
    fy = gy - math.floor(gy)
    sx = fx * fx * (3.0 - 2.0 * fx)
    sy = fy * fy * (3.0 - 2.0 * fy)
    a = _hash2(ix, iy, seed)
    b = _hash2(nx, iy, seed)
    c = _hash2(ix, ny, seed)
    d = _hash2(nx, ny, seed)
    return (a + (b - a) * sx) + ((c + (d - c) * sx) - (a + (b - a) * sx)) * sy


def _fbm_tile(u, v, base_period=8, octaves=4, seed=0):
    val = 0.0
    amp = 0.5
    norm = 0.0
    p = base_period
    for o in range(octaves):
        val += amp * _tile_noise(u, v, p, seed + o * 17)
        norm += amp
        amp *= 0.5
        p *= 2
    return val / norm


def _save_rgba_png(name, w, h, pixels_flat):
    img = bpy.data.images.get(name)
    if img is not None:
        bpy.data.images.remove(img)
    img = bpy.data.images.new(name, width=w, height=h, alpha=False)
    img.pixels.foreach_set(pixels_flat)
    out_path = os.path.join(TEX_DIR, f"{name}.png")
    img.filepath_raw = out_path
    img.file_format = 'PNG'
    img.save()
    bpy.data.images.remove(img)
    print(f"SAVED_PBR_TEX: {out_path} ({w}x{h})")


def _build_normal_from_height(height_grid, w, h, strength=2.2):
    buf = [0.0] * (w * h * 4)
    for y in range(h):
        ym = (y - 1) % h
        yp = (y + 1) % h
        for x in range(w):
            xm = (x - 1) % w
            xp = (x + 1) % w
            dx = (height_grid[y * w + xp] - height_grid[y * w + xm]) * strength
            dy = (height_grid[yp * w + x] - height_grid[ym * w + x]) * strength
            nx, ny, nz = -dx, -dy, 1.0
            mag = math.sqrt(nx * nx + ny * ny + nz * nz)
            idx = (y * w + x) * 4
            buf[idx] = 0.5 + 0.5 * (nx / mag)
            buf[idx + 1] = 0.5 + 0.5 * (ny / mag)
            buf[idx + 2] = 0.5 + 0.5 * (nz / mag)
            buf[idx + 3] = 1.0
    return buf


def generate_pbr_surface_maps():
    """Generate 6 tileable 256x256 NF-5K-style 3-map PBR sets (Albedo + Normal + MetallicSmoothness RGBA)."""
    os.makedirs(TEX_DIR, exist_ok=True)
    w = h = 256

    specs = [
        # (prefix, base_rgb, delta_rgb, mode, normal_strength, met_range, smooth_range, seed)
        ("Tex_Mat_CastOlive", (0.145, 0.175, 0.140), (0.045, 0.048, 0.040), "cast", 3.4, (0.22, 0.36), (0.14, 0.28), 11),
        ("Tex_Mat_Leather", (0.082, 0.086, 0.092), (0.032, 0.032, 0.034), "leather", 4.2, (0.00, 0.04), (0.08, 0.18), 23),
        ("Tex_Mat_Gunmetal", (0.155, 0.175, 0.205), (0.045, 0.048, 0.052), "brushed", 2.4, (0.52, 0.72), (0.24, 0.44), 37),
        ("Tex_Mat_BrushedSteel", (0.64, 0.68, 0.74), (0.09, 0.09, 0.10), "brushed", 2.0, (0.78, 0.92), (0.42, 0.66), 53),
        ("Tex_Mat_Mahogany", (0.38, 0.20, 0.095), (0.08, 0.045, 0.025), "wood", 1.8, (0.00, 0.04), (0.22, 0.36), 71),
        ("Tex_Mat_AntiqueBronze", (0.54, 0.40, 0.16), (0.12, 0.09, 0.05), "cast", 2.8, (0.80, 0.92), (0.30, 0.52), 89),
        ("Tex_Mat_PlaidFabric", (0.72, 0.46, 0.42), (0.36, 0.38, 0.36), "plaid", 2.6, (0.00, 0.02), (0.06, 0.16), 97),
    ]

    for prefix, base_col, delta_col, mode, n_str, met_rng, sm_rng, seed in specs:
        albedo = [0.0] * (w * h * 4)
        metsmooth = [0.0] * (w * h * 4)
        heights = [0.0] * (w * h)
        for y in range(h):
            v = y / float(h)
            for x in range(w):
                u = x / float(w)
                if mode == "cast":
                    h_val = 0.65 * _fbm_tile(u, v, 16, 4, seed) + 0.35 * _tile_noise(u, v, 64, seed + 9)
                elif mode == "leather":
                    cell = _tile_noise(u, v, 36, seed)
                    fine = _tile_noise(u, v, 72, seed + 5)
                    h_val = 0.70 * (abs(cell - 0.5) * 2.0) + 0.30 * fine
                elif mode == "brushed":
                    streak = _fbm_tile(u * 0.25, v, 32, 3, seed)
                    micro = _tile_noise(u, v, 64, seed + 3)
                    h_val = 0.80 * streak + 0.20 * micro
                elif mode == "plaid":
                    # Crisp high-contrast warm cream + terracotta-red + fine dark cross-stripe gingham
                    fx = (u * 4.0) % 1.0
                    fy = (v * 4.0) % 1.0
                    cx = 1.0 if fx < 0.5 else 0.0
                    cy = 1.0 if fy < 0.5 else 0.0
                    stripe = -0.35 if (abs(fx - 0.25) < 0.04 or abs(fy - 0.25) < 0.04) else 0.0
                    weave = (_tile_noise(u, v, 80, seed) - 0.5) * 0.14
                    h_val = max(0.0, min(1.0, 0.48 * cx + 0.48 * cy + stripe + weave))
                else:  # wood: subtle organic grain (zero dark high-frequency banding!)
                    warp = _fbm_tile(u, v * 0.25, 4, 3, seed) * 0.35
                    ring = 0.5 + 0.5 * math.sin((u * 3.0 + warp * 4.0) * 2.0 * math.pi)
                    pore = _fbm_tile(u, v * 0.12, 16, 3, seed + 7)
                    h_val = 0.45 * ring + 0.55 * pore

                heights[y * w + x] = h_val
                t = h_val - 0.5
                idx = (y * w + x) * 4
                albedo[idx] = max(0.0, min(1.0, base_col[0] + delta_col[0] * t))
                albedo[idx + 1] = max(0.0, min(1.0, base_col[1] + delta_col[1] * t))
                albedo[idx + 2] = max(0.0, min(1.0, base_col[2] + delta_col[2] * t))
                albedo[idx + 3] = 1.0

                met = met_rng[0] + (met_rng[1] - met_rng[0]) * h_val
                sm = sm_rng[0] + (sm_rng[1] - sm_rng[0]) * h_val
                metsmooth[idx] = met
                metsmooth[idx + 1] = met
                metsmooth[idx + 2] = met
                metsmooth[idx + 3] = sm

        _save_rgba_png(f"{prefix}_Albedo", w, h, albedo)
        nrm = _build_normal_from_height(heights, w, h, strength=n_str)
        _save_rgba_png(f"{prefix}_Normal", w, h, nrm)
        _save_rgba_png(f"{prefix}_MetallicSmoothness", w, h, metsmooth)


def save_procedural_textures():
    os.makedirs(TEX_DIR, exist_ok=True)
    saved = 0
    for img_name in COCKPIT_IMAGES:
        img = bpy.data.images.get(img_name)
        if img is None:
            raise RuntimeError(f"Missing procedural image: {img_name}")
        out_path = os.path.join(TEX_DIR, f"{img_name}.png")
        img.filepath_raw = out_path
        img.file_format = 'PNG'
        img.save()
        saved += 1
        print(f"SAVED_TEX: {out_path} ({img.size[0]}x{img.size[1]})")
    return saved


def ensure_box_uvs_for_unmapped_meshes(uv_scale=1.8):
    """Assign clean world-space triplanar box UVs using dominant cardinal axis so beveled edges never streak."""
    bpy.context.view_layer.update()
    added = 0
    for obj in bpy.data.objects:
        if obj.type != 'MESH':
            continue
        mesh = obj.data
        if mesh.uv_layers and len(mesh.uv_layers) > 0:
            continue
        mw = obj.matrix_world
        rot_m = mw.to_3x3()
        bm = bmesh.new()
        bm.from_mesh(mesh)
        uv_layer = bm.loops.layers.uv.new("UVMap")
        for f in bm.faces:
            wn = rot_m @ f.normal
            ax, ay, az = abs(wn.x), abs(wn.y), abs(wn.z)
            # Bias slightly toward Z/Y flat planes to keep horizontal tabletops & vertical dashboards streak-free
            for loop in f.loops:
                wco = mw @ loop.vert.co
                if az >= ax * 0.92 and az >= ay * 0.92:
                    u, v = wco.x * uv_scale, wco.y * uv_scale
                elif ay >= ax * 0.95:
                    u, v = wco.x * uv_scale, wco.z * uv_scale
                else:
                    u, v = wco.y * uv_scale, wco.z * uv_scale
                loop[uv_layer].uv = (u, v)
        bm.to_mesh(mesh)
        bm.free()
        added += 1
    print(f"AUTO_BOX_UVS_ADDED: {added}")


def export_fbx():
    os.makedirs(os.path.dirname(OUT_FBX), exist_ok=True)

    # Convert all CURVE objects (e.g. flower stems, copper pipes, handset cord) to MESH
    curve_objs = [obj for obj in bpy.data.objects if obj.type == 'CURVE']
    if curve_objs:
        bpy.ops.object.select_all(action='DESELECT')
        for obj in curve_objs:
            obj.select_set(True)
        bpy.context.view_layer.objects.active = curve_objs[0]
        bpy.ops.object.convert(target='MESH')
        print(f"CONVERTED_CURVES_TO_MESH: {len(curve_objs)}")

    mesh_objs = [obj for obj in bpy.data.objects if obj.type == 'MESH']
    if not mesh_objs:
        raise RuntimeError("No MESH objects found to export")

    # Apply modifiers cleanly so Subsurf sculptures bake into FBX, then add box UVs
    bpy.ops.object.select_all(action='DESELECT')
    for obj in mesh_objs:
        if obj.modifiers:
            bpy.context.view_layer.objects.active = obj
            for mod in list(obj.modifiers):
                try:
                    bpy.ops.object.modifier_apply(modifier=mod.name)
                except Exception:
                    pass

    ensure_box_uvs_for_unmapped_meshes(uv_scale=2.4)

    export_objs = [obj for obj in bpy.data.objects if obj.type in ('MESH', 'EMPTY')]
    bpy.ops.object.select_all(action='DESELECT')
    for obj in export_objs:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = mesh_objs[0]

    bpy.ops.export_scene.fbx(
        filepath=OUT_FBX,
        use_selection=True,
        apply_scale_options='FBX_SCALE_UNITS',
        axis_forward='-Z',
        axis_up='Y',
        use_mesh_modifiers=True,
        bake_space_transform=False,
    )

    depsgraph = bpy.context.evaluated_depsgraph_get()
    total_tris = 0
    for obj in mesh_objs:
        eval_obj = obj.evaluated_get(depsgraph)
        mesh = eval_obj.to_mesh()
        mesh.calc_loop_triangles()
        total_tris += len(mesh.loop_triangles)
        eval_obj.to_mesh_clear()

    print(f"EXPORTED_FBX: {OUT_FBX} (meshes={len(mesh_objs)}, tris={total_tris})")


def main():
    clear_scene()
    mats = create_materials()
    build_part1_hull(mats)
    build_part2_propulsion_roof(mats)
    build_part3_cockpit_dash(mats)
    build_part4_cockpit_props(mats)
    build_part5_living_cabin(mats)

    save_procedural_textures()
    generate_pbr_surface_maps()
    export_fbx()
    print("CHOLLIMA_FBX_EXPORT_OK")


if __name__ == "__main__":
    main()
