"""Diagnose and restore Suiyue Live2D model visual fidelity against canonical original art."""

from __future__ import annotations

import argparse
from io import BytesIO
import json
from pathlib import Path
import sys

import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
CACHE = ROOT / "Library/SuiyuePSD2Live"
JOURNEY = ROOT / "tools/vn/suiyue_cubism_head_import/eye_underlay_repair/psd2live_journey"
SOURCE = JOURNEY / "suiyue_journey_reference_features.psd2live"
TARGET = JOURNEY / "suiyue_journey_restored.psd2live"
RUNTIME = "RestoredCubism50"
EDITOR = "RestoredCmo3"

OUT_DIR = ROOT / "Library/SuiyueRestoration20261129"
CANONICAL_FULL = ROOT / "tools/vn/character_art_20261106/suiyue_with_tablet_final.png"
CANONICAL_SMILE = ROOT / "Assets/Resources/characters/suiyue/smile.png"
HEADMOTION_ATLAS = JOURNEY / "HeadMotionCubism50/suiyue_eye_soft_edge_candidate.4096/texture_00.png"
REFERENCE_ATLAS = JOURNEY / "ReferenceFeaturesCubism50/suiyue_eye_soft_edge_candidate.4096/texture_00.png"

sys.path.insert(0, str(CACHE / "3.8.3"))
sys.path.insert(0, str(ROOT / "tools/vn"))
from mcp_proxy import Client
from rig_suiyue_expression_head import inspect_all, replace_art
from refine_suiyue_journey_face import export_model

CANVAS_W, CANVAS_H = 1984, 3172
HEAD_BOX = (665, 220, 1350, 855)
FULL_BOX = (0, 0, CANVAS_W, CANVAS_H)


def render_rect(client: Client, box: tuple[int, int, int, int], parameters: dict | None = None,
                layers: list[str] | None = None, long_edge: int | None = None) -> Image.Image:
    w, h = box[2] - box[0], box[3] - box[1]
    view = dict(mode="canvas_rect", left=box[0], top=box[1], width=w, height=h)
    req = dict(viewport=view, target_long_edge=long_edge or max(w, h), background="transparent")
    if parameters:
        req["parameters"] = parameters
    if layers is not None:
        req["include_layer_ids"] = layers
    _, images = client.call("view_render_model", req)
    return Image.open(BytesIO(images[0])).convert("RGBA")


def find_layer(layers: list[dict], name: str) -> dict | None:
    for item in layers:
        if item.get("name") == name:
            return item
    return None


def layer_pixels_from_atlas(client: Client, atlas: Image.Image, layer_id: str) -> np.ndarray | None:
    texture, _ = client.call("layer_get_texture", {"layer_id": layer_id})
    tile = texture.get("tile")
    if not tile:
        return None
    if tile.get("rotation", 0) != 0 or tile.get("scale_x", 1) != 1 or tile.get("scale_y", 1) != 1:
        raise ValueError(f"Unexpected tile transform for {layer_id}: {tile}")
    x, y, w, h = tile["x"], tile["y"], tile["width"], tile["height"]
    return np.array(atlas.crop((x, y, x + w, y + h)).convert("RGBA"), dtype=np.float32)


def brighten_skin_pixels(arr_rgba: np.ndarray) -> np.ndarray:
    """Nudge warm skin B channel (+3.0) to match canonical suiyue_with_tablet_final.png ([250, 206, 191] vs [251, 206, 188]) without washing out."""
    arr = arr_rgba.astype(np.float32).copy()
    r, g, b, a = arr[..., 0], arr[..., 1], arr[..., 2], arr[..., 3]
    w_r = np.clip((r - 165.0) / 30.0, 0.0, 1.0)
    w_g = np.clip((g - 115.0) / 30.0, 0.0, 1.0)
    w_b = np.clip((b - 100.0) / 30.0, 0.0, 1.0)
    w_warm = np.clip(((r - b) - 8.0) / 14.0, 0.0, 1.0)
    w_not_red = np.clip((80.0 - (r - g)) / 20.0, 0.0, 1.0)
    w_a = np.clip((a - 5.0) / 20.0, 0.0, 1.0)
    w = w_r * w_g * w_b * w_warm * w_not_red * w_a
    arr[..., 2] = np.clip(b + 3.0 * w, 0.0, 255.0)
    return np.round(arr).astype(np.uint8)


def make_overlay(orig_head: Image.Image, render_head: Image.Image, label: str) -> Image.Image:
    o = orig_head.convert("RGBA")
    r = render_head.convert("RGBA")
    # 50% blend on neutral dark-gray background + tint difference
    bg = Image.new("RGBA", o.size, (40, 38, 44, 255))
    o_comp = Image.alpha_composite(bg, o)
    r_comp = Image.alpha_composite(bg, r)
    blended = Image.blend(o_comp, r_comp, 0.5).convert("RGB")
    draw = ImageDraw.Draw(blended)
    draw.text((10, 10), label, fill=(255, 240, 180))
    return blended


def diagnose(client: Client) -> dict:
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    client.edit("project_open", path=str(SOURCE))

    layers = inspect_all(client, "layers")
    objects = inspect_all(client, "objects")
    params = inspect_all(client, "parameters")

    overview, _ = client.call("workspace_overview", {})

    # Render BEFORE full and head at default parameters
    before_full = render_rect(client, FULL_BOX, long_edge=1586)
    before_head = render_rect(client, HEAD_BOX)
    before_full.save(OUT_DIR / "before_full.png")
    before_head.save(OUT_DIR / "before_head.png")

    orig_full = Image.open(CANONICAL_FULL).convert("RGBA").resize((CANVAS_W, CANVAS_H), Image.Resampling.LANCZOS)
    orig_head = orig_full.crop(HEAD_BOX)
    orig_head.save(OUT_DIR / "orig_head.png")
    make_overlay(orig_head, before_head, "50% Overlay: Original vs BEFORE").save(OUT_DIR / "before_overlay.png")

    # Measure skin RGB in face region
    bh_arr = np.array(before_head)
    oh_arr = np.array(orig_head)
    # Forehead/cheek patch inside HEAD_BOX: x=260..420, y=140..280
    sub_b = bh_arr[140:280, 260:420]
    sub_o = oh_arr[140:280, 260:420]
    mb = (sub_b[..., 3] > 200) & (sub_b[..., 0] > 200) & ((sub_b[..., 0] - sub_b[..., 2]) > 15)
    mo = (sub_o[..., 3] > 200) & (sub_o[..., 0] > 200) & ((sub_o[..., 0] - sub_o[..., 2]) > 15)
    before_skin = np.median(sub_b[mb][:, :3], axis=0).tolist() if mb.any() else []
    orig_skin = np.median(sub_o[mo][:, :3], axis=0).tolist() if mo.any() else []

    report = {
        "layer_count": len(layers),
        "object_count": len(objects),
        "param_count": len(params),
        "before_skin_median_rgb": before_skin,
        "orig_skin_median_rgb": orig_skin,
        "layers": [
            {
                "id": l.get("id"),
                "name": l.get("name"),
                "bounds": l.get("bounds"),
                "opacity": l.get("opacity"),
                "blendMode": l.get("blendMode"),
                "visible": l.get("visible"),
                "clipping": l.get("clipping"),
            }
            for l in layers
        ],
        "parameters": [
            {
                "id": p.get("id"),
                "name": p.get("name"),
                "min": p.get("min"),
                "max": p.get("max"),
                "default": p.get("default"),
            }
            for p in params
        ],
        "deformers": [
            o for o in objects if not str(o.get("target", "")).startswith("mesh:")
        ],
        "mesh_clipping_and_draw_order": [
            {
                "target": o.get("target"),
                "layerId": o.get("layerId"),
                "parentId": o.get("parentId"),
                "drawOrder": o.get("drawOrder"),
                "clipping": o.get("clipping"),
                "opacity": o.get("opacity"),
            }
            for o in objects if str(o.get("target", "")).startswith("mesh:")
        ],
        "overview_keys": list(overview.keys()) if isinstance(overview, dict) else [],
    }
    (OUT_DIR / "audit_report.json").write_text(json.dumps(report, indent=2, ensure_ascii=False), encoding="utf-8")
    print(f"Audit complete: layers={len(layers)}, objects={len(objects)}, params={len(params)}")
    print(f"Skin RGB: before={before_skin}, orig={orig_skin}")
    return report


def restore(client: Client) -> None:
    OUT_DIR.mkdir(parents=True, exist_ok=True)
    client.edit("project_open", path=str(SOURCE))

    layers = inspect_all(client, "layers")
    before_head = render_rect(client, HEAD_BOX)
    before_full = render_rect(client, FULL_BOX, long_edge=1586)

    # 1. Restore eyes from HeadMotionCubism50 clean un-squished atlas
    with Image.open(HEADMOTION_ATLAS) as hm_atlas:
        restored_eye_layers = []
        for side in ("R", "L"):
            for part in ("upper_lid", "lower_lid", "sclera", "iris"):
                name = f"eye_{side}_{part}"
                linfo = find_layer(layers, name)
                if not linfo:
                    continue
                px = layer_pixels_from_atlas(client, hm_atlas, linfo["id"])
                if px is None:
                    continue
                art = Image.fromarray(np.clip(np.round(px), 0, 255).astype(np.uint8), "RGBA")
                replace_art(client, linfo["id"], art)
                restored_eye_layers.append(name)
        print("Restored eye layers from HeadMotionCubism50:", restored_eye_layers)

    # 2. Lift warm skin tones across skin-bearing layers using ReferenceFeatures atlas (preserving repaired forehead/lids)
    skin_layer_names = {
        "face_base_visible", "face_under_eyes", "facial_edge_pixels",
        "fixed_surface_fragments", "skin_under_antialiased_strands",
        "journey_forehead_skin", "journey_old_lash_bed", "journey_upper_lash_bed",
        "journey_lid_seam_heal",
        "neck", "ear_L", "ear_R", "hand_L", "hand_R", "arm_L", "arm_R",
        "leg_L", "leg_R", "thigh_L", "thigh_R",
    }
    # Also include any layer whose name contains skin/face/ear/hand/arm/leg/neck/cheek/jaw
    with Image.open(REFERENCE_ATLAS) as ref_atlas:
        skin_updated = []
        for linfo in layers:
            lname = linfo.get("name", "")
            if lname in skin_layer_names or any(k in lname.lower() for k in ("face", "ear", "hand", "arm", "leg", "neck", "under_jaw")):
                try:
                    px = layer_pixels_from_atlas(client, ref_atlas, linfo["id"])
                except Exception:
                    px = None
                if px is None:
                    continue
                bright = brighten_skin_pixels(px)
                if not np.array_equal(bright, px.astype(np.uint8)):
                    replace_art(client, linfo["id"], Image.fromarray(bright, "RGBA"))
                    skin_updated.append(lname)
        print("Brightened skin layers:", skin_updated)

    # Render AFTER full & head
    after_full = render_rect(client, FULL_BOX, long_edge=1586)
    after_head = render_rect(client, HEAD_BOX)
    after_full.save(OUT_DIR / "after_full.png")
    after_head.save(OUT_DIR / "after_head.png")

    orig_full = Image.open(CANONICAL_FULL).convert("RGBA").resize((CANVAS_W, CANVAS_H), Image.Resampling.LANCZOS)
    orig_head = orig_full.crop(HEAD_BOX)

    # Comparison 1: Static Before vs After (head & full)
    bw, bh = before_head.size
    cmp_static = Image.new("RGBA", (bw * 3, bh + 32), (36, 34, 40, 255))
    cmp_static.alpha_composite(orig_head, (0, 32))
    cmp_static.alpha_composite(before_head, (bw, 32))
    cmp_static.alpha_composite(after_head, (bw * 2, 32))
    d = ImageDraw.Draw(cmp_static)
    d.text((12, 8), "Original Art (Canonical)", fill=(255, 255, 255))
    d.text((bw + 12, 8), "Before (Current Live2D)", fill=(255, 200, 180))
    d.text((bw * 2 + 12, 8), "After (Restored Live2D)", fill=(180, 255, 200))
    cmp_static.convert("RGB").save(OUT_DIR / "compare_static_before_after.png")

    # Comparison 2: 50% Semi-transparent Overlay
    ov_b = make_overlay(orig_head, before_head, "50% Overlay: Original vs BEFORE")
    ov_a = make_overlay(orig_head, after_head, "50% Overlay: Original vs AFTER")
    ov_sheet = Image.new("RGB", (bw * 2, bh), (36, 34, 40))
    ov_sheet.paste(ov_b, (0, 0))
    ov_sheet.paste(ov_a, (bw, 0))
    ov_sheet.save(OUT_DIR / "compare_overlay_original.png")

    # Comparison 3: Zoomed 4-row detail comparison (Eyes, Mouth, Face Contour, Hair)
    # Coordinates relative to HEAD_BOX (665, 220, 1350, 855) -> size 685x635
    crops = [
        ("Eyes", (190, 135, 510, 265)),
        ("Mouth", (280, 290, 420, 385)),
        ("Face", (180, 110, 520, 410)),
        ("Hair", (90, 10, 595, 260)),
    ]
    cell_w, cell_h = 340, 180
    detail = Image.new("RGB", (cell_w * 3, (cell_h + 24) * len(crops)), (32, 30, 36))
    dd = ImageDraw.Draw(detail)
    bg_cell = Image.new("RGBA", (HEAD_BOX[2] - HEAD_BOX[0], HEAD_BOX[3] - HEAD_BOX[1]), (42, 40, 48, 255))
    o_c = Image.alpha_composite(bg_cell, orig_head).convert("RGB")
    b_c = Image.alpha_composite(bg_cell, before_head).convert("RGB")
    a_c = Image.alpha_composite(bg_cell, after_head).convert("RGB")
    for row_idx, (cname, cbox) in enumerate(crops):
        y0 = row_idx * (cell_h + 24)
        for col_idx, (src_img, tag) in enumerate(((o_c, "Original"), (b_c, "Before"), (a_c, "After"))):
            patch = src_img.crop(cbox).resize((cell_w, cell_h), Image.Resampling.LANCZOS)
            detail.paste(patch, (col_idx * cell_w, y0 + 24))
            dd.text((col_idx * cell_w + 8, y0 + 4), f"{cname} - {tag}", fill=(240, 240, 240))
    detail.save(OUT_DIR / "compare_details_zoom.png")

    # Comparison 4: Dynamic Rig Test (Head turn/tilt, Blink, Gaze, Mouth Open/Smile, Physics)
    dyn_poses = [
        ("Default", {}),
        ("Head L", {"ParamAngleX": -25, "ParamAngleZ": -8}),
        ("Head R", {"ParamAngleX": 25, "ParamAngleZ": 8}),
        ("Blink 0.5", {"ParamEyeLOpen": 0.5, "ParamEyeROpen": 0.5}),
        ("Blink 0", {"ParamEyeLOpen": 0.0, "ParamEyeROpen": 0.0}),
        ("Gaze L/U", {"ParamEyeBallX": -0.8, "ParamEyeBallY": 0.6}),
        ("Mouth Open", {"ParamMouthOpenY": 0.9, "ParamMouthForm": 0.5}),
        ("Smile Exp", {"ParamExpressionMouth": 1, "ParamBrowLY": 0.3, "ParamBrowRY": 0.3}),
    ]
    dw, dh = 260, 240
    dyn = Image.new("RGB", (dw * 4, (dh + 24) * 2), (36, 34, 40))
    dy_d = ImageDraw.Draw(dyn)
    bg_h = Image.new("RGBA", before_head.size, (42, 40, 48, 255))
    for idx, (label, pose) in enumerate(dyn_poses):
        r_im = Image.alpha_composite(bg_h, render_rect(client, HEAD_BOX, pose)).convert("RGB")
        r_sm = r_im.resize((dw, dh), Image.Resampling.LANCZOS)
        gx, gy = (idx % 4) * dw, (idx // 4) * (dh + 24)
        dyn.paste(r_sm, (gx, gy + 24))
        dy_d.text((gx + 8, gy + 4), label, fill=(230, 240, 255))
    dyn.save(OUT_DIR / "dynamic_rig_test.png")

    export_model(client, TARGET, RUNTIME, EDITOR)
    print("Exported restored project & Cubism50/Cmo3 to", JOURNEY)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--diagnose", action="store_true")
    parser.add_argument("--restore", action="store_true")
    args = parser.parse_args()
    with Client() as client:
        if args.diagnose:
            diagnose(client)
        if args.restore:
            restore(client)


if __name__ == "__main__":
    main()
