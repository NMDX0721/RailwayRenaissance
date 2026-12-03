"""Repair exposed forehead seams in the Journey rig while preserving the moving eyes."""

from io import BytesIO
from pathlib import Path
import argparse
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

ROOT = Path(__file__).resolve().parents[2]
CACHE = ROOT / "Library/SuiyuePSD2Live"
JOURNEY = ROOT / "tools/vn/suiyue_cubism_head_import/eye_underlay_repair/psd2live_journey"
SOURCE = JOURNEY / "suiyue_journey.psd2live"
TARGET = JOURNEY / "suiyue_journey_clean_face.psd2live"
LID_TARGET = JOURNEY / "suiyue_journey_upper_lid.psd2live"
SEAM_TARGET = JOURNEY / "suiyue_journey_lid_seam.psd2live"
COMPATIBLE_JOURNEY_HISTORY = "history-23c393c2-1fba-41f7-9412-1c337d7f346d"
DONOR = ROOT / "tools/vn/character_art_20261106/suiyue_with_tablet_final.png"
BOX = (838, 345, 1228, 510)
WIDTH, HEIGHT = BOX[2] - BOX[0], BOX[3] - BOX[1]
VIEW = dict(mode="canvas_rect", left=BOX[0], top=BOX[1], width=WIDTH, height=HEIGHT)
EYES = [f"eye_{side}_{part}" for side in ("L", "R")
        for part in ("sclera", "iris", "pupil", "highlight", "upper_lid", "lower_lid")]

sys.path.insert(0, str(CACHE / "3.8.3"))
from mcp_proxy import Client


def render(client, parameters=None, layers=None):
    request = dict(viewport=VIEW, target_long_edge=WIDTH, background="transparent")
    if parameters:
        request["parameters"] = parameters
    if layers is not None:
        request["include_layer_ids"] = layers
    _, images = client.call("view_render_model", request)
    result = Image.open(BytesIO(images[0])).convert("RGBA")
    if result.size != (WIDTH, HEIGHT):
        raise ValueError(f"Unexpected render geometry {result.size}")
    return result


def paint_patch(client):
    donor = Image.open(DONOR).convert("RGBA").resize((1984, 3172), Image.Resampling.LANCZOS).crop(BOX)
    patch = np.array(donor)
    rgb = patch[..., :3].astype(np.int16)
    skin = (rgb[..., 0] > 181) & (rgb[..., 0] - rgb[..., 1] > 22)
    zone = Image.new("L", (WIDTH, HEIGHT))
    pen = ImageDraw.Draw(zone)
    for points in (
        ((891, 367), (943, 363), (972, 374), (1028, 393), (1033, 418), (1025, 457),
         (1006, 462), (990, 438), (969, 416), (936, 405), (891, 402)),
        ((1060, 377), (1104, 372), (1144, 378), (1166, 395), (1140, 414), (1070, 413)),
    ):
        pen.polygon([(x - BOX[0], y - BOX[1]) for x, y in points], fill=255)

    eye_samples = [
        render(client, {"ParamEyeLOpen": open_value, "ParamEyeROpen": open_value}, EYES).getchannel("A")
        for open_value in (0, .5, 1)
    ]
    protected = np.maximum.reduce([np.array(sample) for sample in eye_samples])
    protected = Image.fromarray(np.where(protected > 4, 255, 0).astype(np.uint8)).filter(ImageFilter.MaxFilter(5))
    skin_alpha = Image.fromarray(np.where(skin, 255, 0).astype(np.uint8)).filter(ImageFilter.GaussianBlur(.9))
    alpha = np.array(zone.filter(ImageFilter.GaussianBlur(3)), dtype=np.float32) / 255
    alpha *= np.array(skin_alpha) / 255
    alpha *= 1 - np.array(protected) / 255
    patch[..., 3] = np.round(alpha * 255).astype(np.uint8)
    result = Image.fromarray(patch)
    rect = result.getbbox()
    if rect is None:
        raise ValueError("Forehead patch is empty.")
    path = CACHE / "journey_forehead_skin.png"
    result.crop(rect).save(path)
    return path, BOX[0] + rect[0], BOX[1] + rect[1]


def paint_old_lash_bed(client):
    closed = render(client, {"ParamEyeROpen": 0, "ParamEyeLOpen": 0})
    line = Image.new("L", closed.size)
    points = ((891, 406), (911, 401), (930, 402), (949, 407), (968, 417),
              (984, 429), (999, 443), (1011, 452))
    ImageDraw.Draw(line).line([(x - BOX[0], y - BOX[1]) for x, y in points], fill=255, width=19)
    pixels = np.array(closed)
    rgb = pixels[..., :3]
    healed = rgb.copy()
    alpha = np.array(line.filter(ImageFilter.GaussianBlur(1.6)))
    for x in range(WIDTH):
        if not alpha[:, x].any():
            continue
        center = int(np.interp(x + BOX[0], *zip(*points))) - BOX[1]
        colors = rgb[center - 23:center + 23, max(0, x - 3):x + 4].astype(np.int16)
        skin = (colors[..., 0] > 185) & (colors[..., 0] - colors[..., 1] > 18)
        upper = colors[:11][skin[:11]]
        lower = colors[-11:][skin[-11:]]
        if not len(lower):
            continue
        low = np.median(lower, axis=0)
        high = np.median(upper, axis=0) if len(upper) else low
        for y in np.flatnonzero(alpha[:, x]):
            ratio = np.clip((y - center + 11) / 22, 0, 1)
            healed[y, x] = high * (1 - ratio) + low * ratio
    # Keep the actual bangs where this repair approaches the tip of a strand.
    hair_side = np.arange(WIDTH)[None, :] + BOX[0] >= 973
    alpha[hair_side & (rgb[..., 0] < 125) & (rgb[..., 2] >= rgb[..., 0] - 4)] = 0
    patch = Image.fromarray(np.dstack((healed, alpha)))
    bounds = patch.getbbox()
    path = CACHE / "journey_old_lash_bed.png"
    patch.crop(bounds).save(path)
    return path, BOX[0] + bounds[0], BOX[1] + bounds[1]


def import_plate(client, plate, anchor, in_front):
    path, left, top = plate
    client.edit("layer_import_images", paths=[str(path)], anchor_layer_id=anchor, in_front=in_front)
    layers, _ = client.call("workspace_inspect", {"scope": "layers", "query": path.stem})
    layer = next(item for item in layers["items"] if item["name"] == path.stem)
    texture = client.call("layer_get_texture", {"layer_id": layer["id"]})[0]["canvas_rect"]
    client.edit("layer_transform", layer_id=layer["id"], translate=[left - texture["left"], top - texture["top"]])


LASH_POINTS = ((899, 405), (905, 404), (917, 405), (931, 407), (944, 409),
               (958, 414), (972, 420), (983, 426), (994, 436), (1006, 446), (1010, 451))


def fill_lash_edge(client):
    """Fill the broken skin strip immediately below the natural eyelid crease."""
    before = render(client)
    closed_pose = {"ParamEyeROpen": 0, "ParamEyeLOpen": 0}
    rgb = np.array(render(client, closed_pose))[..., :3]
    points = LASH_POINTS
    mask = Image.new("L", (WIDTH, HEIGHT))
    pen = ImageDraw.Draw(mask)
    pen.line([(x - BOX[0], y - BOX[1] - 6) for x, y in points], width=7, fill=110)
    pen.line([(x - BOX[0], y - BOX[1]) for x, y in points], width=11, fill=255)
    alpha = np.array(mask.filter(ImageFilter.GaussianBlur(.9)), dtype=np.float32)
    # Keep the dark side of the hair boundary. The plate is drawn behind the animated lids.
    alpha[(rgb[..., 0] < 145) & (rgb[..., 2] >= rgb[..., 0] - 5)] = 0
    healed = rgb.copy()
    for x in range(points[0][0] - BOX[0] - 5, points[-1][0] - BOX[0] + 6):
        center = int(np.interp(x + BOX[0], *zip(*points))) - BOX[1]
        samples = rgb[center + 11:center + 22, x - 3:x + 4].astype(np.int16)
        skin = samples[(samples[..., 0] > 185) & (samples[..., 0] - samples[..., 1] > 18)]
        if len(skin):
            healed[:, x] = np.median(skin, axis=0)
        else:
            alpha[:, x] = 0
    patch = Image.fromarray(np.dstack((healed, alpha.astype(np.uint8))))
    bounds = patch.getbbox()
    if bounds is None:
        raise ValueError("Upper eyelid correction is empty.")
    path = CACHE / "journey_upper_lash_skin.png"
    patch.crop(bounds).save(path)
    import_plate(client, (path, BOX[0] + bounds[0], BOX[1] + bounds[1]), "facial_edge_pixels", in_front=True)
    poses = [before, render(client), render(client, closed_pose)]
    strip = Image.new("RGBA", (WIDTH, HEIGHT * len(poses)), "#3c3337")
    for i, pose in enumerate(poses):
        strip.alpha_composite(pose, (0, HEIGHT * i))
    strip.save(CACHE / "journey_upper_lash_check.png")


def export_model(client, model_path, runtime_folder, editor_folder):
    client.edit("settings_update", changes={"runtimeTarget": "Cubism50"})
    client.edit("project_save_as", path=str(model_path))
    for kind, folder in (("cmo3", editor_folder), ("moc3", runtime_folder)):
        output = JOURNEY / folder
        output.mkdir(exist_ok=True)
        exported = client.edit("project_export_target", target=kind, output_directory=str(output))
        losses = exported.get("losses", [])
        if kind == "moc3" and losses:
            raise RuntimeError(f"{kind} export losses: {losses}")
        print(kind, exported["files"], losses, flush=True)


def refine_upper_lid(client):
    client.edit("source_paint_eraser", layer_id="facial_edge_pixels", points=LASH_POINTS,
                radius=5, hardness=.92, opacity=1, rebuild_mesh=False)
    fill_lash_edge(client)
    export_model(client, LID_TARGET, "UpperLidCubism50", "UpperLidCmo3")


def finish_lid_seam(client):
    closed = {"ParamEyeLOpen": 0, "ParamEyeROpen": 0}
    before = render(client, closed)
    rgb = np.array(before)[..., :3]
    mask = Image.new("L", (WIDTH, HEIGHT))
    pen = ImageDraw.Draw(mask)
    # Two small fringes in the skin remain visible when the upper lid moves down.
    paths = (
        ((899, 410), (907, 411), (923, 412), (941, 412)),
        ((975, 425), (981, 429), (986, 434), (992, 438), (998, 440), (1001, 443)),
    )
    healed = rgb.copy()
    for points in paths:
        pen.line([(x - BOX[0], y - BOX[1]) for x, y in points], width=7, fill=255)
        for x in range(points[0][0] - BOX[0] - 2, points[-1][0] - BOX[0] + 3):
            y = int(np.interp(x + BOX[0], *zip(*points))) - BOX[1]
            lower_skin = rgb[y + 5:y + 9, x - 2:x + 3]
            color = np.median(lower_skin, axis=(0, 1))
            healed[y - 7:y + 8, x] = color
    alpha = np.array(mask.filter(ImageFilter.GaussianBlur(.8)))
    alpha[(rgb[..., 0] < 147) & (rgb[..., 2] >= rgb[..., 0] - 6)] = 0
    patch = Image.fromarray(np.dstack((healed, alpha)))
    bounds = patch.getbbox()
    if bounds is None:
        raise ValueError("Lid seam patch is empty.")
    path = CACHE / "journey_lid_pale_seam.png"
    patch.crop(bounds).save(path)
    layers, _ = client.call("workspace_inspect", {"scope": "layers", "query": "journey_upper_lash_skin"})
    anchor = next(item["id"] for item in layers["items"] if item["name"] == "journey_upper_lash_skin")
    import_plate(client, (path, BOX[0] + bounds[0], BOX[1] + bounds[1]), anchor, in_front=True)
    # The diagonal fringe is on a higher forehead patch. Cover its skin pixels
    # above that patch, excluding coverage from the moving eyes.
    diagonal = ((968, 420), (975, 425), (982, 432), (991, 439), (997, 445), (1000, 451))
    diagonal_mask = Image.new("L", (WIDTH, HEIGHT))
    ImageDraw.Draw(diagonal_mask).line(
        [(x - BOX[0], y - BOX[1]) for x, y in diagonal], width=10, fill=255)
    diagonal_alpha = np.array(diagonal_mask.filter(ImageFilter.GaussianBlur(.9)))
    for opening in (0, .25, .5, .75, 1):
        pose = {"ParamEyeLOpen": opening, "ParamEyeROpen": opening}
        eye = np.array(render(client, pose, EYES).getchannel("A"))
        diagonal_alpha[eye >= 100] = 0
    diagonal_alpha[(rgb[..., 0] < 147) & (rgb[..., 2] >= rgb[..., 0] - 6)] = 0
    healed = rgb.copy()
    for x in np.flatnonzero(diagonal_alpha.any(axis=0)):
        y = int(np.interp(x + BOX[0], *zip(*diagonal))) - BOX[1]
        healed[:, x] = np.median(rgb[y + 7:y + 13, x - 5:x], axis=(0, 1))
    diagonal_image = Image.fromarray(np.dstack((healed, diagonal_alpha)))
    bounds = diagonal_image.getbbox()
    if bounds is None:
        raise ValueError("Diagonal lid seam patch is empty.")
    path = CACHE / "journey_lid_diagonal_seam.png"
    diagonal_image.crop(bounds).save(path)
    layers, _ = client.call("workspace_inspect", {"scope": "layers", "query": "journey_forehead_skin"})
    anchor = next(item["id"] for item in layers["items"] if item["name"] == "journey_forehead_skin")
    import_plate(client, (path, BOX[0] + bounds[0], BOX[1] + bounds[1]), anchor, in_front=True)
    after = render(client, closed)
    state = render(client)
    sheet = Image.new("RGBA", (WIDTH, HEIGHT * 3), "#3c3337")
    for index, frame in enumerate((before, after, state)):
        sheet.alpha_composite(frame, (0, HEIGHT * index))
    sheet.save(CACHE / "lid_pale_seam_review.png")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument("--upper-lid", action="store_true")
    mode.add_argument("--lid-seam", action="store_true")
    args = parser.parse_args()
    with Client() as client:
        if args.lid_seam:
            client.edit("project_open", path=str(LID_TARGET))
            finish_lid_seam(client)
            export_model(client, SEAM_TARGET, "LidSeamCubism50", "LidSeamCmo3")
            return
        if args.upper_lid:
            client.edit("project_open", path=str(TARGET))
            refine_upper_lid(client)
            return
        if client.project()["history_node_id"] != COMPATIBLE_JOURNEY_HISTORY:
            client.edit("project_open", path=str(SOURCE))
        before = render(client)
        import_plate(client, paint_patch(client), "mouth_closed", in_front=True)
        import_plate(client, paint_old_lash_bed(client), "eye_R_sclera", in_front=False)
        poses = [
            before,
            render(client),
            render(client, {"ParamEyeROpen": .95, "ParamEyeLOpen": .92}),
            render(client, {"ParamEyeROpen": 0, "ParamEyeLOpen": 0}),
        ]
        sheet = Image.new("RGBA", (2 * WIDTH, 2 * HEIGHT), "#3c3337")
        for index, pose in enumerate(poses):
            sheet.alpha_composite(pose, ((index % 2) * WIDTH, (index // 2) * HEIGHT))
        sheet.resize((2 * sheet.width, 2 * sheet.height), Image.Resampling.LANCZOS).save(
            JOURNEY / "forehead_repair_review.png")
        export_model(client, TARGET, "CleanFaceCubism50", "CleanFaceCmo3")


if __name__ == "__main__":
    main()
