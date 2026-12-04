"""Build a shared, layered mouth on a copy of the Journey model for review."""

import numpy as np
from PIL import Image, ImageDraw, ImageFont

from design_suiyue_expressions import OPEN_AXIS
from refine_suiyue_reference_features import STARTLED_EYES, STARTLED_HEAD_LIFT, TARGET as SOURCE, head_lift_operations
from rig_suiyue_expression_head import (
    CACHE, CAGE, COLUMNS, HEAD_AXIS, HEAD_KEYS, JOURNEY, ROWS, Client,
    head_displacement, import_plate, inspect_all, layer_for, mouth_mesh, paint_feature, render,
)

TARGET = JOURNEY / "suiyue_journey_shared_mouth_reworked.psd2live"
EDITOR_EXPORT = JOURNEY / "SharedMouthStudyCmo3"
FORM_AXIS = "ParamMouthForm"
OPEN_KEYS = (0, .25, .58, 1)
FORM_KEYS = (-1, 0, 1)
MOUTH = dict(x=997, y=540, w=72, h=68)
GRID_ROWS, GRID_COLUMNS = 4, 2
ANCHOR = (1033, 565)
UPPER = (((8, 28), (19, 19), (26, 18), (35, 21)),
         ((35, 21), (46, 16), (56, 19), (64, 26)))
LOWER = (((64, 26), (59, 39), (55, 52), (40, 56)),
         ((40, 56), (26, 59), (14, 47), (8, 28)))


def make_mouth_surfaces():
    size = (MOUTH["w"], MOUTH["h"])
    cavity_alpha = np.asarray(paint_feature(size, [((255, 255, 255, 255), UPPER + LOWER)]).getchannel("A"))
    y, x = np.mgrid[:size[1], :size[0]]
    # The soft palate shadow follows the upper lip and remains deeper at the corners.
    falloff = np.clip((y - 25 - .012 * (x - 35)**2) / 26, 0, 1)
    falloff = falloff * falloff * (3 - 2 * falloff)
    rgb = np.array((100., 44., 55.)) + falloff[..., None] * (91, 53, 47)
    rgb -= (np.clip(abs(x - 35) / 29, 0, 1)**3)[..., None] * (15, 9, 8)
    interior = Image.fromarray(np.dstack((np.round(rgb).astype(np.uint8), cavity_alpha)))
    tongue = paint_feature(size, [((204, 115, 111, 205), (
        ((19, 47), (29, 39), (47, 41), (54, 46)),
        ((54, 46), (51, 52), (44, 56), (37, 56)),
        ((37, 56), (29, 56), (23, 53), (19, 47)),
    ))])
    tongue_array = np.array(tongue)
    tongue_array[..., 3] = np.minimum(tongue_array[..., 3], cavity_alpha)
    upper = paint_feature(size, [((115, 60, 62, 220), UPPER + (
        ((64, 26), (57, 18), (46, 12), (35, 18)),
        ((35, 18), (25, 15), (16, 17), (8, 28)),
    ))])
    lower = paint_feature(size, [
        ((157, 80, 79, 184), LOWER + (
            ((8, 28), (15, 50), (24, 62), (41, 59)),
            ((41, 59), (56, 56), (61, 40), (64, 26)),
        )),
        ((240, 161, 148, 99), (
            ((26, 57), (34, 60), (45, 59), (51, 55)),
            ((51, 55), (45, 61), (34, 63), (26, 57)),
        )),
    ])
    shadow_strength = .17 * np.exp(-((x - 37) / 11)**2 - ((y - 63) / 2.6)**2)
    shadow = Image.new("RGBA", size, (159, 84, 77))
    shadow.putalpha(Image.fromarray(np.round(255 * shadow_strength).astype(np.uint8)))
    # The closure crease keeps a readable seam at the near-collapsed key.
    crease = paint_feature(size, [((119, 65, 68, 233), (
        ((9, 22), (21, 15), (27, 16), (36, 19)),
        ((36, 19), (44, 14), (57, 12), (63, 17)),
        ((63, 17), (53, 22), (44, 25), (36, 26)),
        ((36, 26), (29, 27), (18, 27), (9, 22)),
    ))])
    return dict(cavity=interior, tongue=Image.fromarray(tongue_array), upper=upper,
                lower=lower, shade=shadow, crease=crease)


def place_mouth(client):
    anchor, _ = layer_for(client, "mouth_closed")
    layers = {}
    for name, art in make_mouth_surfaces().items():
        path = CACHE / f"journey_study_mouth_{name}.png"
        bounds = art.getbbox()
        if bounds is None:
            raise ValueError(f"Empty study mouth component: {name}")
        art.crop(bounds).save(path)
        import_plate(client, (path, MOUTH["x"] + bounds[0], MOUTH["y"] + bounds[1]), anchor, in_front=True)
        layers[name] = mouth_mesh(client, path.stem)
    client.edit("canvas_warp", id="StudyMouth", name="Shared lip and oral movement",
                meshes=[target.split(":", 1)[1] for target in layers.values()],
                add_to="parent_of_selected", bounds=MOUTH, rows=GRID_ROWS, columns=GRID_COLUMNS)
    return layers


def mouth_key(opening, form):
    # The upper rim lifts a little, while the lower rim follows the opening jaw.
    upper_scale = np.interp(opening, OPEN_KEYS, [.17, .38, .63, .89])
    lower_scale = np.interp(opening, OPEN_KEYS, [.08, .36, .64, .96]) * (1 - .15 * max(0, form))
    x_scale = .91 + .14 * form + .015 * opening
    operations = []
    for row in range(GRID_ROWS + 1):
        y = MOUTH["y"] + MOUTH["h"] * row / GRID_ROWS
        for column in range(GRID_COLUMNS + 1):
            x = MOUTH["x"] + MOUTH["w"] * column / GRID_COLUMNS
            distance = y - ANCHOR[1]
            scale = upper_scale if distance < 0 else lower_scale
            dx = (x - ANCHOR[0]) * (x_scale - 1)
            # Offset and curve the corners separately for the crooked smile.
            across = (x - ANCHOR[0]) / (MOUTH["w"] / 2)
            dy = distance * (scale - 1) + form * (2.2 * across - 1.4 * across**2)
            operations.append(dict(type="translate", delta=[dx / MOUTH["w"], dy / MOUTH["h"]],
                                   selection={"indices": [row * (GRID_COLUMNS + 1) + column]}))
    return operations


def bind_mouth(client, layers):
    client.edit("rig_deform", changes=[
        dict(target="warp:StudyMouth", key={OPEN_AXIS: opening, FORM_AXIS: form}, operations=mouth_key(opening, form))
        for opening in OPEN_KEYS for form in FORM_KEYS
    ])
    orders = {"shade": 746, "cavity": 750, "tongue": 751, "upper": 752, "lower": 753, "crease": 754}
    # The tongue stays inside the cavity's material and becomes visible only
    # as the mouth opens. Both rim meshes share the cavity's deformation.
    client.edit("keyform_apply", changes=[
        dict(op="set", target=target, key={OPEN_AXIS: opening},
             channels={"opacity": opacity, "drawOrder": orders[name]})
        for name, target in layers.items()
        for opening, opacity in zip(OPEN_KEYS, {
            "shade": (.23, .55, .78, 1), "cavity": (0, 1, 1, 1), "tongue": (0, .20, .48, .78),
            "upper": (.18, 1, 1, 1), "lower": (.16, .85, .93, 1), "crease": (1, .10, 0, 0),
        }[name], strict=True)
    ])


def wrap_pose(client, base, name, axis, poses):
    client.edit("canvas_warp", id=name, name=name, meshes=[], add_to="parent_of_deformer",
                deformer_id=base, bounds=CAGE, rows=ROWS, columns=COLUMNS)
    client.edit("rig_deform", changes=[
        dict(target=f"warp:{name}", key={axis: value}, operations=operations)
        for value, operations in poses
    ])


def suppress_old_mouth(client, legacy_layers):
    targets = [row["target"] for row in inspect_all(client, "objects")
               if row.get("layerId") in legacy_layers and row["target"].startswith("mesh:")]
    client.edit("keyform_apply", changes=[
        dict(op="multi_key", targets=targets, opacity=0)
    ])


def bind_jaw(client):
    # At larger openings the chin follows the lower lip. This field returns to
    # zero at the nose, side hair and collar.
    def operations(opening):
        drop = 2.5 * opening**1.65
        return [
            dict(type="translate", delta=[0, drop * weight / CAGE["h"]],
                 selection={"indices": [6 * (COLUMNS + 1) + column]})
            for column, weight in ((5, .24), (6, 1), (7, .18))
        ]

    poses = [(opening, operations(opening)) for opening in OPEN_KEYS]
    for child, name in (("JourneyHeadLift", "StudyJaw"), ("StudyMouthPitch", "StudyMouthJawFollow")):
        wrap_pose(client, child, name, OPEN_AXIS, poses)


def check_mouth_surfaces(client):
    box = (944, 506, 1124, 657)
    ids = {name: layer_for(client, f"journey_study_mouth_{name}")[0] for name in ("cavity", "tongue", "crease")}

    def alpha(name, pose):
        return np.asarray(render(client, box, pose, [ids[name]]))[..., 3]

    openings = [
        np.count_nonzero(alpha("cavity", {OPEN_AXIS: key}) > 110)
        for key in OPEN_KEYS
    ]
    closed_crease = np.count_nonzero(alpha("crease", {OPEN_AXIS: 0}) > 65)
    if openings[0] or closed_crease < 8 or not all(a < b for a, b in zip(openings, openings[1:])):
        raise RuntimeError(f"Invalid aperture sequence: {openings}, closed crease {closed_crease}")
    for pitch in (0, 1):
        pose = {OPEN_AXIS: 1, FORM_AXIS: -1, STARTLED_HEAD_LIFT: pitch}
        tongue = alpha("tongue", pose)
        cavity = alpha("cavity", pose)
        if np.count_nonzero((tongue > 110) & (cavity < 40)) > 2:
            raise RuntimeError(f"Tongue leaked beyond the aperture at pitch {pitch}")
    print(f"Cavity coverage by opening: {openings}. Closed crease: {closed_crease} pixels.", flush=True)


def render_study(client):
    box = (783, 297, 1276, 733)
    frames = (
        ("闭口", {OPEN_AXIS: 0}),
        ("微张", {OPEN_AXIS: .25}),
        ("半张过渡", {OPEN_AXIS: .56}),
        ("大张", {OPEN_AXIS: 1, FORM_AXIS: -1, STARTLED_EYES: .72}),
        ("同一口型叠加仰头", {OPEN_AXIS: 1, FORM_AXIS: -1, STARTLED_EYES: .72, STARTLED_HEAD_LIFT: 1}),
        ("得意时微张", {OPEN_AXIS: .25, FORM_AXIS: 1, HEAD_AXIS: .65}),
    )
    width, height = box[2] - box[0], box[3] - box[1]
    label_height = 34
    board = Image.new("RGBA", (width * 3, (height + label_height) * 2), "#292631")
    paint = ImageDraw.Draw(board)
    font = ImageFont.truetype("C:/Windows/Fonts/msyh.ttc", 20)
    for i, (label, params) in enumerate(frames):
        x, y = width * (i % 3), (height + label_height) * (i // 3)
        board.alpha_composite(render(client, box, params), (x, y + label_height))
        paint.text((x + 12, y + 4), label, font=font, fill="#f9f0ec")
    path = CACHE / "suiyue_shared_mouth_study.png"
    board.save(path)
    print(f"Study comparison: {path}", flush=True)


def main():
    with Client() as client:
        client.edit("project_open", path=str(SOURCE))
        legacy = {
            layer["id"] for layer in inspect_all(client, "layers")
            if layer["name"].startswith(("mouth_", "journey_expression_mouth_", "journey_worried_",
                                         "journey_curious_", "journey_surprise_open_", "journey_surprise_wide_"))
        }
        parts = place_mouth(client)
        bind_mouth(client, parts)
        wrap_pose(client, "StudyMouth", "StudyMouthHead", HEAD_AXIS,
                  [(key, head_displacement(angle, dx, dy)) for key, angle, dx, dy in HEAD_KEYS])
        wrap_pose(client, "StudyMouthHead", "StudyMouthPitch", STARTLED_HEAD_LIFT,
                  [(key, head_lift_operations(key)) for key in (0, 1)])
        bind_jaw(client)
        suppress_old_mouth(client, legacy)
        check_mouth_surfaces(client)
        render_study(client)
        EDITOR_EXPORT.mkdir(exist_ok=True)
        result = client.edit("project_export_target", target="cmo3", output_directory=str(EDITOR_EXPORT))
        print(f"CMO3 study exported: {result.get('files', [])}", flush=True)
        client.edit("project_save_as", path=str(TARGET))
        print(f"Editable study saved: {TARGET}", flush=True)


if __name__ == "__main__":
    main()
