"""
Reusable Multi-LOD Meshy Foliage Conditioning Pipeline:
1) Extract raw Meshy FBX + textures zip into tools/world_assets/meshy_raw/<key>/ (kept outside Assets/).
2) Downscale raw albedo (4096x4096) & normal (2048x2048) PNGs via PIL LANCZOS into Assets/Textures/World/MeshyFoliage/.
3) Run Blender 5.2.2 LTS headless to normalize height, center bottom pivot at (0,0,0),
   cascade-decimate into LOD0 / LOD1 / (LOD2) preserving UVs, export to Assets/Models/World/MeshyFoliage/,
   and immediately delete the temporary raw_dir so only 1 zip is ever extracted at a time.

Usage:
  python tools/world_assets/process_meshy_foliage.py --run --preset canola
"""
import shutil
import subprocess
import sys
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
EDGE_DIR = Path(r"E:\统一下载地址\Edge")
BLENDER_EXE = Path(r"C:\Program Files\Blender Foundation\Blender 5.2\blender.exe")
TEX_OUT = ROOT / "Assets" / "Textures" / "World" / "MeshyFoliage"
MODEL_OUT = ROOT / "Assets" / "Models" / "World" / "MeshyFoliage"

PRESETS = {
    "canola": {
        "zip": EDGE_DIR / "Meshy_AI_Remeshed_Canola_Flower_Bush_280k_20261202_texture_remesh_tri_fbx.zip",
        "raw_sub": "canola_bush",
        "albedo_out": "wf_meshy_canola_albedo.png",
        "normal_out": "wf_meshy_canola_normal.png",
        "fbx_stem": "WF_Meshy_Canola_Bush",
        "height_m": 1.20,
        "lods": [("LOD0", 110000), ("LOD1", 32000)],
    },
    "sakura": {
        "zip": EDGE_DIR / "Meshy_AI_CherryBlossomTree_20261202_image-to-3d-texture_fbx.zip",
        "raw_sub": "cherry_blossom",
        "albedo_out": "wf_meshy_sakura_albedo.png",
        "normal_out": "wf_meshy_sakura_normal.png",
        "fbx_stem": "WF_Meshy_Sakura_Tree",
        "height_m": 5.20,
        "lods": [("LOD0", 320000), ("LOD1", 65000), ("LOD2", 18000)],
    },
    "broadleaf": {
        "zip": EDGE_DIR / "Meshy_AI_Lush_Green_Tree_20261202_image-to-3d-texture_fbx.zip",
        "raw_sub": "lush_green_tree",
        "albedo_out": "wf_meshy_broadleaf_albedo.png",
        "normal_out": "wf_meshy_broadleaf_normal.png",
        "fbx_stem": "WF_Meshy_Broadleaf_Tree",
        "height_m": 7.50,
        "lods": [("LOD0", 240000), ("LOD1", 55000), ("LOD2", 15000)],
    },
    "lushtree": {
        "zip": EDGE_DIR / "Meshy_AI_Lush_Tree_20261202_image-to-3d-texture_fbx.zip",
        "raw_sub": "lush_tree",
        "albedo_out": "wf_meshy_lushtree_albedo.png",
        "normal_out": "wf_meshy_lushtree_normal.png",
        "fbx_stem": "WF_Meshy_Lush_Tree",
        "height_m": 6.80,
        "lods": [("LOD0", 240000), ("LOD1", 55000), ("LOD2", 15000)],
    },
}


def selected_presets():
    for i, a in enumerate(sys.argv):
        if a == "--preset" and i + 1 < len(sys.argv):
            return [x.strip() for x in sys.argv[i + 1].split(",") if x.strip() in PRESETS]
    return ["canola"]


def prep_preset(key):
    from PIL import Image

    cfg = PRESETS[key]
    zip_path = cfg["zip"]
    if not zip_path.exists():
        raise FileNotFoundError(f"Missing Meshy zip: {zip_path}")

    raw_dir = ROOT / "tools" / "world_assets" / "meshy_raw" / cfg["raw_sub"]
    raw_dir.mkdir(parents=True, exist_ok=True)
    TEX_OUT.mkdir(parents=True, exist_ok=True)
    MODEL_OUT.mkdir(parents=True, exist_ok=True)

    with zipfile.ZipFile(zip_path, "r") as zf:
        zf.extractall(raw_dir)

    fbxs = list(raw_dir.rglob("*.fbx"))
    pngs = list(raw_dir.rglob("*.png"))
    if not fbxs:
        raise FileNotFoundError(f"No FBX found inside {raw_dir}")

    albedo_src = None
    normal_src = None
    for p in pngs:
        n = p.name.lower()
        if n.endswith("_normal.png"):
            normal_src = p
        elif "_metallic" not in n and "_roughness" not in n and "_ao" not in n:
            albedo_src = p

    if albedo_src:
        img = Image.open(albedo_src).convert("RGBA")
        img = img.resize((4096, 4096), Image.Resampling.LANCZOS)
        out_alb = TEX_OUT / cfg["albedo_out"]
        img.save(out_alb, "PNG", optimize=True)
        print(f"[{key}] Saved Albedo 4096x4096: {out_alb.name} ({out_alb.stat().st_size / 1024:.1f} KB)")

    if normal_src:
        nimg = Image.open(normal_src).convert("RGB")
        nimg = nimg.resize((2048, 2048), Image.Resampling.LANCZOS)
        out_nrm = TEX_OUT / cfg["normal_out"]
        nimg.save(out_nrm, "PNG", optimize=True)
        print(f"[{key}] Saved Normal 2048x2048: {out_nrm.name} ({out_nrm.stat().st_size / 1024:.1f} KB)")

    print(f"PREP_OK [{key}] fbx={fbxs[0]}")


def blender_preset(key):
    import bpy
    from mathutils import Vector

    cfg = PRESETS[key]
    raw_dir = ROOT / "tools" / "world_assets" / "meshy_raw" / cfg["raw_sub"]
    fbxs = list(raw_dir.rglob("*.fbx"))
    if not fbxs:
        raise FileNotFoundError(f"No FBX in {raw_dir}")

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=str(fbxs[0]))
    meshes = [o for o in bpy.data.objects if o.type == "MESH"]
    if not meshes:
        raise RuntimeError(f"No mesh objects imported for {key}")

    bpy.ops.object.select_all(action="DESELECT")
    for o in meshes:
        o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    if len(meshes) > 1:
        bpy.ops.object.join()

    obj = bpy.context.view_layer.objects.active
    obj.name = cfg["fbx_stem"]
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

    coords = [obj.matrix_world @ Vector(c) for c in obj.bound_box]
    min_x = min(c.x for c in coords)
    max_x = max(c.x for c in coords)
    min_y = min(c.y for c in coords)
    max_y = max(c.y for c in coords)
    min_z = min(c.z for c in coords)
    max_z = max(c.z for c in coords)

    raw_h = max(1e-4, max_z - min_z)
    scale = cfg["height_m"] / raw_h
    cx = 0.5 * (min_x + max_x)
    cy = 0.5 * (min_y + max_y)

    for v in obj.data.vertices:
        v.co.x = (v.co.x - cx) * scale
        v.co.y = (v.co.y - cy) * scale
        v.co.z = (v.co.z - min_z) * scale

    obj.data.update()
    for p in obj.data.polygons:
        p.use_smooth = True

    MODEL_OUT.mkdir(parents=True, exist_ok=True)
    for lod_tag, target_tris in cfg["lods"]:
        cur_tris = sum(max(1, len(p.vertices) - 2) for p in obj.data.polygons)
        if cur_tris > target_tris:
            ratio = max(0.004, min(1.0, target_tris / float(cur_tris)))
            mod = obj.modifiers.new(name=f"Decimate_{lod_tag}", type="DECIMATE")
            mod.decimate_type = "COLLAPSE"
            mod.ratio = ratio
            mod.use_collapse_triangulate = True
            bpy.ops.object.modifier_apply(modifier=mod.name)

        final_tris = sum(max(1, len(p.vertices) - 2) for p in obj.data.polygons)
        obj.name = f"{cfg['fbx_stem']}_{lod_tag}"
        out_fbx = MODEL_OUT / f"{cfg['fbx_stem']}_{lod_tag}.fbx"
        bpy.ops.object.select_all(action="DESELECT")
        obj.select_set(True)
        bpy.ops.export_scene.fbx(
            filepath=str(out_fbx),
            use_selection=True,
            axis_forward="-Z",
            axis_up="Y",
            apply_unit_scale=True,
            apply_scale_options="FBX_SCALE_ALL",
            bake_space_transform=True,
            object_types={"MESH"},
            mesh_smooth_type="FACE",
            path_mode="AUTO",
            embed_textures=False,
        )
        print(f"BLENDER_LOD_OK [{key}/{lod_tag}] tris={final_tris} size={out_fbx.stat().st_size / 1024:.1f} KB")

    shutil.rmtree(raw_dir, ignore_errors=True)
    print(f"Cleaned temp: {raw_dir}")


if __name__ == "__main__":
    keys = selected_presets()
    if "--blender" in sys.argv:
        for k in keys:
            blender_preset(k)
    elif "--run" in sys.argv:
        for k in keys:
            prep_preset(k)
            subprocess.run(
                [str(BLENDER_EXE), "--background", "--python", __file__, "--", "--blender", "--preset", k],
                check=True,
            )
    else:
        for k in keys:
            prep_preset(k)
