"""Refine the Journey eye and mouth materials against the standalone portraits."""

import numpy as np
from PIL import Image, ImageFilter

from design_suiyue_expressions import EXPRESSION_AXIS, OPEN_AXIS
from rig_suiyue_expression_head import (
    CACHE, CAGE, COLUMNS, HEAD_AXIS, HEAD_KEYS, JOURNEY, ROWS, SURPRISE_AXIS, TARGET as SOURCE, Client,
    export_model, head_displacement, import_plate, layer_for, mouth_mesh, paint_feature, render, replace_art,
)

TARGET = JOURNEY / "suiyue_journey_reference_features.psd2live"
RUNTIME = "ReferenceFeaturesCubism50"
EDITOR = "ReferenceFeaturesCmo3"
STARTLED_EYES = "ParamJourneyStartledEyes"
STARTLED_HEAD_LIFT = "ParamJourneyHeadLift"
SOURCE_ATLAS = JOURNEY / "HeadMotionCubism50/suiyue_eye_soft_edge_candidate.4096/texture_00.png"


def source_pixels(client, atlas, name):
    texture, _ = client.call("layer_get_texture", {"layer_id": name})
    tile = texture["tile"]
    if tile["rotation"] != 0 or tile["scale_x"] != 1 or tile["scale_y"] != 1:
        raise ValueError(f"Expected an unrotated native-density sprite for {name}: {tile}")
    x, y, width, height = (tile[key] for key in ("x", "y", "width", "height"))
    return np.array(atlas.crop((x, y, x + width, y + height)).convert("RGBA"), dtype=np.float32)


def soften_upper_lash(pixels):
    y = np.arange(len(pixels))[:, None]
    alpha = pixels[:, :, 3]
    # Preserve the contact edge that covers the sclera. Taper the upper edge and
    # keep the original low-opacity lid fold separate from the dark lash.
    ink = (alpha > 85) & (pixels[:, :, 0] < 92)
    top = np.min(np.where(ink, y, len(pixels)), axis=0)
    bottom = np.max(np.where(ink, y, 0), axis=0)
    depth = np.maximum(0, bottom - top + 1)
    trim = np.clip((depth - 5) * .31, 0, 5)
    coverage = np.clip(y - top - trim + .6, 0, 1)
    dark = (pixels[:, :, 0] < 100) & (y < top + trim) & (depth > 5)
    alpha[dark] *= coverage[dark]
    tint = (pixels[:, :, 0] < 100) & (alpha > 0)
    pixels[tint, :3] = .84 * pixels[tint, :3] + .16 * np.array((89, 43, 49))
    return pixels


def narrow_inner_corner(pixels, rect, aperture, side):
    height, width = pixels.shape[:2]
    left, top, _, _ = rect
    eye_x, eye_y, eye_width, eye_height = aperture
    approach = np.clip((left + np.arange(width) - eye_x) / eye_width, 0, 1)
    if side == "L":
        approach = 1 - approach
    t = np.clip((approach - .57) / .43, 0, 1)
    pinch = (2.0 + 6.5 * t * t * (3 - 2 * t)) / eye_height
    y = top + np.arange(height)[:, None]
    # Transform both the iris mask and its lower rim in the same canvas frame.
    source_y = np.where(y > eye_y, eye_y + (y - eye_y) / (1 - pinch), y) - top
    floor = np.floor(source_y).astype(int)
    part = (source_y - floor)[..., None]
    columns = np.arange(width)[None, :]
    low = pixels[np.clip(floor, 0, height - 1), columns].copy()
    high = pixels[np.clip(floor + 1, 0, height - 1), columns].copy()
    low[..., 3] *= (floor >= 0) & (floor < height)
    high[..., 3] *= (floor >= -1) & (floor + 1 < height)
    low[..., :3] *= low[..., 3:4] / 255
    high[..., :3] *= high[..., 3:4] / 255
    result = low * (1 - part) + high * part
    result[..., :3] *= 255 / np.maximum(1, result[..., 3:4])
    return result


def refine_eyes(client, atlas):
    for side, iris_width in (("R", .87), ("L", .88)):
        aperture = layer_for(client, f"eye_{side}_sclera")[1]
        for part in ("upper_lid", "lower_lid", "sclera", "iris"):
            name = f"eye_{side}_{part}"
            layer, rect = layer_for(client, name)
            pixels = source_pixels(client, atlas, name)
            if part == "upper_lid":
                pixels = soften_upper_lash(pixels)
            if part in ("lower_lid", "sclera"):
                pixels = narrow_inner_corner(pixels, rect, aperture, side)
            if part == "sclera":
                pixels[..., :3] += (1, -3, -7)
            art = Image.fromarray(np.clip(np.round(pixels), 0, 255).astype(np.uint8))
            if part == "iris":
                width, height = art.size
                slimmer = art.resize((round(width * iris_width), height), Image.Resampling.LANCZOS)
                art = Image.new("RGBA", (width, height))
                art.paste(slimmer, ((width - slimmer.width) // 2, 0))
            replace_art(client, layer, art)


def refine_worried_mouth(client):
    layer, (_, _, width, height) = layer_for(client, "journey_worried_round_mouth")
    # The prototype uses a raised upper lip and warmer cavity. Scale the opening
    # to the held-tablet portrait and retain an asymmetric corner on each side.
    replace_art(client, layer, paint_feature((width, height), (
        ((128, 60, 62, 245), (((2, 15), (8, 11), (10, 4), (17, 5)),
                            ((17, 5), (25, 5), (28, 15), (27, 23)),
                            ((27, 23), (24, 31), (15, 32), (9, 27)),
                            ((9, 27), (5, 24), (5, 18), (2, 15)))),
        ((171, 83, 84, 241), (((7, 17), (11, 12), (21, 12), (25, 16)),
                             ((25, 16), (27, 26), (15, 32), (9, 25)),
                             ((9, 25), (8, 23), (8, 19), (7, 17)))),
        ((197, 111, 108, 228), (((9, 23), (14, 18), (21, 19), (24, 23)),
                               ((24, 23), (20, 30), (13, 30), (9, 23)))),
    )))


def refine_smug_mouth(client):
    layer, (_, _, width, height) = layer_for(client, "journey_expression_mouth_smug")
    outline = (
        ((.08, .20), (.15, .42), (.32, .43), (.43, .39)),
        ((.43, .39), (.62, .33), (.78, .63), (.92, .45)),
        ((.92, .45), (.90, .63), (.83, .73), (.71, .61)),
        ((.71, .61), (.60, .46), (.51, .50), (.41, .51)),
        ((.41, .51), (.30, .55), (.12, .57), (.08, .20)),
    )
    curves = tuple(tuple((x * width, y * height) for x, y in curve) for curve in outline)
    replace_art(client, layer, paint_feature((width, height), [((115, 60, 65, 220), curves)]))


def redraw_surprise_mouth(client):
    old_name = "journey_surprise_open_mouth"
    old_layer, (left, top, width, height) = layer_for(client, old_name)
    view = (952, 488, 1112, 648)
    pose = {SURPRISE_AXIS: 1, EXPRESSION_AXIS: 7}
    art = surprise_mouth_art()
    path = CACHE / "journey_surprise_wide_open_mouth.png"
    art.save(path)
    import_plate(client, (path, round(left + (width - art.width) / 2),
                          round(top + (height - art.height) / 2 + 4)), old_layer, in_front=True)
    layer, _ = layer_for(client, path.stem)
    mesh = mouth_mesh(client, path.stem)
    retired = mouth_mesh(client, old_name)
    warp = "JourneyHeadSurpriseMouth"
    client.edit("canvas_warp", id=warp, name="Journey head motion for surprise mouth",
                meshes=[mesh.split(":", 1)[1]], add_to="parent_of_selected",
                bounds=CAGE, rows=ROWS, columns=COLUMNS)
    client.edit("rig_deform", changes=[
        dict(target=f"warp:{warp}", key={HEAD_AXIS: key}, operations=head_displacement(angle, dx, dy))
        for key, angle, dx, dy in HEAD_KEYS
    ])
    client.edit("keyform_apply", changes=[
        dict(op="set", target=target, key={SURPRISE_AXIS: show, OPEN_AXIS: opening},
             channels={"opacity": float(active and show and opening == 0), "drawOrder": 753})
        for target, active in ((retired, False), (mesh, True))
        for show in (0, 1) for opening in (0, .5, 1)
    ])
    visible = render(client, view, pose, [layer]).getbbox()
    if visible is None or not 1.16 < (visible[3] - visible[1]) / (visible[2] - visible[0]) < 1.38:
        raise ValueError(f"The surprise opening must have the prototype's tall outline: {visible}")
    if area_of_mouth(client, layer, view, {}) or area_of_mouth(client, layer, view, {**pose, OPEN_AXIS: 1}):
        raise ValueError("The surprise mouth must hide in neutral and during full speech opening.")


def surprise_mouth_art():
    size = (66, 82)
    outline = (
        ((6, 46), (7, 29), (23, 7), (38, 7)),
        ((38, 7), (52, 7), (61, 26), (61, 45)),
        ((61, 45), (63, 64), (51, 76), (34, 76)),
        ((34, 76), (15, 77), (3, 66), (6, 46)),
    )
    alpha_image = paint_feature(size, [((255, 255, 255, 255), outline)]).getchannel("A")
    alpha = np.asarray(alpha_image)
    y, x = np.mgrid[:size[1], :size[0]]
    # The curved boundary of the upper shadow is soft throughout. The lower
    # cavity shares one continuous coral tone, as in the prototype.
    shadow_edge = 31 + .014 * (x - 34)**2 + .065 * (x - 34)
    t = np.clip((y - shadow_edge + 4) / 18, 0, 1)
    t = t * t * (3 - 2 * t)
    upper = np.array((131., 55., 62.))
    lower = np.array((229., 124., 113.))
    rgb = upper + (lower - upper) * t[..., None]
    rgb -= (np.clip(abs(x - 34) / 31, 0, 1)**3)[..., None] * (12, 8, 7)
    edge = (alpha.astype(float) - np.asarray(alpha_image.filter(ImageFilter.MinFilter(3)))) / 255
    edge_strength = .22 + .68 * (1 - np.clip((y - 18) / 40, 0, 1))
    rgb -= (edge * edge_strength)[..., None] * (33, 22, 17)
    rgb -= np.clip((y - 48) / 28, 0, 1)[..., None] * (7, 5, 4)
    art = Image.fromarray(np.dstack((np.round(rgb).astype(np.uint8), alpha)))
    return art.resize((62, 77), Image.Resampling.LANCZOS)


def bind_startled_eyes(client):
    client.edit("parameter_create", parameter_id=STARTLED_EYES, name="Journey startled eye opening",
                min=0, max=1, default=0)
    for side, horizontal, vertical in (
        ("R", ((5, -10), (6, 7)), ((4, -10), (5, 22))),
        ("L", ((6, -9), (7, 4), (8, 8)), ((4, -32), (5, 8), (6, 14))),
    ):
        warp = f"JourneyStartledEye{side}"
        client.edit("canvas_warp", id=warp, name=f"Journey startled eye {side}", meshes=[],
                    add_to="parent_of_deformer", deformer_id=f"JourneyHeadEye{side}",
                    bounds=CAGE, rows=ROWS, columns=COLUMNS)
        client.edit("rig_deform", changes=[
            dict(target=f"warp:{warp}", key={STARTLED_EYES: strength}, operations=[
                dict(type="translate", delta=[dx * strength / CAGE["w"], dy * strength / CAGE["h"]],
                     selection={"indices": [row * (COLUMNS + 1) + column]})
                for row, dy in vertical for column, dx in horizontal
            ])
            for strength in (0, 1)
        ])


def area_of_mouth(client, layer, viewport, pose):
    return np.count_nonzero(np.asarray(render(client, viewport, pose, [layer]))[..., 3] > 128)


def bind_head_lift(client):
    client.edit("parameter_create", parameter_id=STARTLED_HEAD_LIFT, name="Journey upward head pitch",
                min=0, max=1, default=0)
    # Share the projected pitch between the face, hair and both eye groups.
    under_jaw = add_under_jaw_shadow(client)
    children = ("JourneyHead", "JourneyStartledEyeR", "JourneyStartledEyeL", "JourneyHeadSurpriseMouth", under_jaw)
    for child in children:
        client.edit("canvas_warp", id=child + "Lift", name=f"Upward pitch for {child}", meshes=[],
                    add_to="parent_of_deformer", deformer_id=child,
                    bounds=CAGE, rows=ROWS, columns=COLUMNS)
    client.edit("rig_deform", changes=[
        dict(target=f"warp:{child}Lift", key={STARTLED_HEAD_LIFT: strength}, operations=head_lift_operations(strength))
        for child in children for strength in (0, 1)
    ])


def head_lift_operations(strength):
    # Forehead recedes while the nearer cheek widens and the neck stays planted.
    return [
        dict(type="translate", delta=[dx * sign * strength / CAGE["w"], dy * weight * strength / CAGE["h"]],
             selection={"indices": [row * (COLUMNS + 1) + column]})
        for row, dy, side, dx in ((3, -4, .57, 5), (4, -12, .57, 6),
                                 (5, -18, .38, -4), (6, -15, .23, -2))
        for column, weight, sign in ((5, side, 1), (6, 1, 0), (7, side, -1))
    ]


def add_under_jaw_shadow(client):
    box = (915, 570, 1125, 720)
    face = np.asarray(render(client, box, layers=[layer_for(client, "face_base_visible")[0]]))
    neck_id, _ = layer_for(client, "neck")
    neck = np.asarray(render(client, box, layers=[neck_id]))
    height, width = face.shape[:2]
    y, x = np.mgrid[:height, :width]
    edge = np.max(np.where(face[..., 3] > 170, y, -100), axis=0)
    below = y - edge
    band = np.clip((below + 2) / 4, 0, 1) * np.clip((19 - below) / 15, 0, 1)
    feather = np.clip((45 - abs(x - (1026 - box[0]))) / 27, 0, 1)
    alpha = np.round(87 * band * feather * neck[..., 3] / 255).astype(np.uint8)
    art = Image.new("RGBA", (width, height), (156, 87, 81))
    art.putalpha(Image.fromarray(alpha))
    bounds = art.getbbox()
    if bounds is None:
        raise ValueError("No visible under-jaw shading intersects the neck.")
    path = CACHE / "journey_under_jaw_pitch.png"
    art.crop(bounds).save(path)
    import_plate(client, (path, box[0] + bounds[0], box[1] + bounds[1]), neck_id, in_front=True)
    mesh = mouth_mesh(client, path.stem)
    client.edit("keyform_apply", changes=[
        dict(op="set", target=mesh, key={STARTLED_HEAD_LIFT: strength}, channels={"opacity": float(strength)})
        for strength in (0, 1)
    ])
    warp = "JourneyUnderJaw"
    client.edit("canvas_warp", id=warp, name="Under-jaw shadow follows head motion",
                meshes=[mesh.split(":", 1)[1]], add_to="parent_of_selected", bounds=CAGE,
                rows=ROWS, columns=COLUMNS)
    client.edit("rig_deform", changes=[
        dict(target=f"warp:{warp}", key={HEAD_AXIS: key}, operations=head_displacement(angle, dx, dy))
        for key, angle, dx, dy in HEAD_KEYS
    ])
    return warp


def capture(client, name):
    box = (812, 330, 1242, 625)
    poses = ({}, {HEAD_AXIS: -1, "ParamExpressionMouth": 4, "ParamWorryReaction": 1,
                  STARTLED_EYES: .65, STARTLED_HEAD_LIFT: .46},
             {HEAD_AXIS: 1, "ParamExpressionMouth": 6, "ParamEyeBallX": -.23,
              "ParamEyeLOpen": .77, "ParamEyeROpen": .85},
             {"ParamExpressionMouth": 7, SURPRISE_AXIS: 1, STARTLED_EYES: 1, STARTLED_HEAD_LIFT: 1},
             {"ParamEyeLOpen": 0, "ParamEyeROpen": 0, STARTLED_EYES: 1, STARTLED_HEAD_LIFT: 1})
    row = Image.new("RGBA", ((box[2] - box[0]) * len(poses), box[3] - box[1]), "#30282e")
    for index, pose in enumerate(poses):
        row.alpha_composite(render(client, box, pose), ((box[2] - box[0]) * index, 0))
    row.save(CACHE / f"reference_features_{name}.png")


def main():
    with Client() as client, Image.open(SOURCE_ATLAS) as atlas:
        client.edit("project_open", path=str(SOURCE))
        refine_eyes(client, atlas)
        refine_worried_mouth(client)
        refine_smug_mouth(client)
        redraw_surprise_mouth(client)
        bind_startled_eyes(client)
        bind_head_lift(client)
        capture(client, "after")
        export_model(client, TARGET, RUNTIME, EDITOR)


if __name__ == "__main__":
    main()
