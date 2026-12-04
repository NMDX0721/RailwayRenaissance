"""Bind a small expression-led head motion to Suiyue's existing face meshes."""

from base64 import b64encode
from io import BytesIO
from math import cos, radians, sin

from PIL import Image, ImageDraw

from design_suiyue_expressions import EXPRESSION_AXIS, FORMS, OPEN_AXIS
from match_suiyue_original_portraits import TARGET as SOURCE, mouth_mesh
from polish_suiyue_expression_art import layer_for, render
from refine_suiyue_journey_face import CACHE, JOURNEY, Client, export_model, import_plate

TARGET = JOURNEY / "suiyue_journey_head_motion.psd2live"
HEAD_AXIS = "ParamJourneyHeadPose"
SURPRISE_AXIS = "ParamJourneySurprise"
PIVOT = (1018, 680)
CAGE = dict(x=0, y=0, w=1984, h=3172)
ROWS, COLUMNS = 32, 12
HEAD_KEYS = ((-1, -.75, -1, -1.5), (0, 0, 0, 0), (1, .85, 1, .6))
HEAD_NAMES = {
    "face_base_visible", "face_under_eyes", "facial_edge_pixels", "fixed_surface_fragments",
    "skin_under_antialiased_strands", "nose", "neck", "ribbon",
}
HEAD_PREFIXES = (
    "eye_", "brow_", "ear_", "hair_", "mouth_", "journey_expression_mouth_",
    "journey_forehead_", "journey_old_lash_", "journey_upper_lash_", "journey_lid_",
    "journey_soft_feature_", "journey_worried_", "journey_curious_",
    "journey_surprise_",
)


def inspect_all(client, scope):
    rows = []
    for offset in range(0, 192, 64):
        data, _ = client.call("workspace_inspect", {"scope": scope, "limit": 64, "offset": offset})
        items = data["items"]
        rows.extend(items)
        if len(items) < 64:
            break
    return rows


def assemble_head(client):
    layers = {
        item["id"] for item in inspect_all(client, "layers")
        if item["name"] in HEAD_NAMES or item["name"].startswith(HEAD_PREFIXES)
    }
    selected = [row for row in inspect_all(client, "objects")
                if row.get("layerId") in layers and row["target"].startswith("mesh:")]
    meshes = [row["target"].split(":", 1)[1] for row in selected if row.get("parentId") is None]
    if not 30 <= len(meshes) <= 64 or "face_base_visible" not in meshes or "nose" not in meshes:
        raise ValueError(f"Unexpected head mesh selection: {meshes}")
    cage = dict(bounds=CAGE, rows=ROWS, columns=COLUMNS)
    client.edit("canvas_warp", id="JourneyHead", name="Journey head and facial planes",
                meshes=meshes, add_to="parent_of_selected", **cage)
    for side, proportion in (("R", "Warp"), ("L", "Warp2")):
        client.edit("canvas_warp", id=f"JourneyHeadEye{side}", name=f"Journey head motion for eye {side}",
                    meshes=[], deformer_id=proportion, add_to="parent_of_deformer", **cage)
    parents = {row["target"]: row.get("parentId") for row in inspect_all(client, "objects")}
    if parents["warp:Warp"] != "JourneyHeadEyeR" or parents["warp:Warp2"] != "JourneyHeadEyeL":
        raise RuntimeError(f"Eye groups were not wrapped by the head motion: {parents['warp:Warp']}, {parents['warp:Warp2']}")
    client.edit("parameter_create", parameter_id=HEAD_AXIS, name="Journey head motion",
                min=-1, max=1, default=0)
    targets = ("JourneyHead", "JourneyHeadEyeR", "JourneyHeadEyeL")
    client.edit("rig_deform", changes=[
        dict(target=f"warp:{head}", key={HEAD_AXIS: key}, operations=head_displacement(angle, dx, dy))
        for head in targets for key, angle, dx, dy in HEAD_KEYS
    ])
    print(f"Bound {len(selected)} face, brow, eyelid, lip and hair meshes around the same neck pivot.", flush=True)


def head_displacement(angle, shift_x, shift_y):
    operations = []
    turn = radians(angle)
    for row in range(ROWS + 1):
        y = CAGE["h"] * row / ROWS
        if not 210 < y < 615:
            continue
        for column in range(COLUMNS + 1):
            x = CAGE["w"] * column / COLUMNS
            if not 700 < x < 1380:
                continue
            # Keep the outside silhouette, jaw-to-neck join, and collar pinned.
            t = min(1, (x - 700) / 170, (1380 - x) / 170, (y - 210) / 150, (615 - y) / 110)
            weight = t * t * (3 - 2 * t)
            rx, ry = x - PIVOT[0], y - PIVOT[1]
            dx = (cos(turn) - 1) * rx - sin(turn) * ry + shift_x
            dy = sin(turn) * rx + (cos(turn) - 1) * ry + shift_y
            operations.append(dict(type="translate", delta=[dx * weight / CAGE["w"], dy * weight / CAGE["h"]],
                                   selection={"indices": [row * (COLUMNS + 1) + column]}))
    return operations


def soften_worried_lips(client):
    layer, (_, _, width, height) = layer_for(client, "journey_worried_round_mouth")
    scale = 6
    art = Image.new("RGBA", (width * scale, height * scale))
    draw = ImageDraw.Draw(art)
    # Within the existing mesh, use a shallow softly tapered open shape and
    # muted inner lip from the current drawing. The speech parts stay separate.
    for bounds, color in (
        ((5, 11, 25, 22), (128, 66, 71, 224)),
        ((8, 17, 22, 21), (190, 108, 112, 202)),
        ((10, 11.5, 20.5, 14), (155, 87, 92, 170)),
    ):
        draw.ellipse(tuple(round(value * scale) for value in bounds), fill=color)
    replace_art(client, layer, art.resize((width, height), Image.Resampling.LANCZOS))


def replace_art(client, layer, art):
    png = BytesIO()
    art.save(png, "PNG")
    client.edit("layer_replace_image", layer_id=layer, png_base64=b64encode(png.getvalue()).decode(),
                fit="stretch", rebuild_mesh=False)


def cubic(points):
    for i in range(33):
        t = i / 32
        u = 1 - t
        yield tuple(u**3*a + 3*u*u*t*b + 3*u*t*t*c + t**3*d for a, b, c, d in zip(*points))


def paint_feature(size, shapes):
    scale = 8
    art = Image.new("RGBA", (size[0] * scale, size[1] * scale))
    draw = ImageDraw.Draw(art)
    for color, curves in shapes:
        points = [(round(x * scale), round(y * scale)) for curve in curves for x, y in cubic(curve)]
        draw.polygon(points, fill=color)
    return art.resize(size, Image.Resampling.LANCZOS)


def draw_surprise(client):
    art = paint_feature((31, 31), (
        ((112, 56, 65, 243), (((2, 13), (9, 6), (21, 3), (28, 11)),
                            ((28, 11), (27, 22), (22, 27), (15, 28)),
                            ((15, 28), (8, 28), (5, 23), (2, 13)))),
        ((177, 99, 109, 255), (((8, 22), (13, 18), (20, 18), (24, 21)),
                             ((24, 21), (21, 26), (14, 29), (8, 22)))),
        ((243, 202, 188, 225), (((5, 12), (11, 8), (20, 5), (25, 10)),
                              ((25, 10), (22, 13), (12, 15), (5, 12)))),
    ))
    client.edit("parameter_create", parameter_id=SURPRISE_AXIS, name="Journey surprise features", min=0, max=1, default=0)
    path = CACHE / "journey_surprise_open_mouth.png"
    art.save(path)
    speech, _ = layer_for(client, "mouth_speech")
    import_plate(client, (path, 1017, 549), speech, in_front=True)
    mouth = mouth_mesh(client, path.stem)
    old_mouth = mouth_mesh(client, "journey_expression_mouth_surprise")
    client.edit("keyform_apply", changes=[
        dict(op="set", target=mouth, key={SURPRISE_AXIS: show, OPEN_AXIS: opening},
             channels={"opacity": float(show and opening == 0), "drawOrder": 753})
        for show in (0, 1) for opening in (0, .5, 1)
    ] + [
        dict(op="set", target=old_mouth, key={EXPRESSION_AXIS: FORMS.index("surprise"), OPEN_AXIS: opening},
             channels={"opacity": 0})
        for opening in (0, .5, 1)
    ])
    # The raised brows sit below the bangs. The crease on each eye fades into its blink.
    components = (
        ("brow_R", "eye_R_brow", (897, 372), (75, 23), (67, 52, 65, 220),
         (((1, 18), (19, 6), (39, 4), (73, 12)), ((73, 12), (47, 9), (22, 10), (1, 18)))),
        ("brow_L", "eye_L_brow", (1092, 388), (77, 27), (67, 52, 65, 218),
         (((1, 25), (22, 8), (49, 4), (75, 13)), ((75, 13), (48, 8), (25, 14), (1, 25)))),
        ("crease_R", "eye_R_upper_lid", (891, 394), (78, 22), (155, 87, 79, 125),
         (((1, 11), (18, 2), (56, 3), (77, 18)), ((77, 18), (50, 5), (21, 4), (1, 11)))),
        ("crease_L", "eye_L_upper_lid", (1093, 431), (73, 19), (155, 87, 79, 119),
         (((1, 17), (20, 4), (47, 2), (72, 11)), ((72, 11), (44, 4), (22, 6), (1, 17)))),
    )
    for name, anchor, position, size, color, curves in components:
        path = CACHE / f"journey_surprise_{name}.png"
        paint_feature(size, [(color, curves)]).save(path)
        import_plate(client, (path, *position), anchor, in_front=False)
        target = mouth_mesh(client, path.stem)
        if name.startswith("crease"):
            blink = f"ParamEye{name[-1]}Open"
            keys = [({SURPRISE_AXIS: show, blink: opening}, float(show and opening == 1))
                    for show in (0, 1) for opening in (0, .5, 1)]
        else:
            keys = [({SURPRISE_AXIS: show}, float(show)) for show in (0, 1)]
        client.edit("keyform_apply", changes=[dict(op="set", target=target, key=key, channels={"opacity": opacity})
                                              for key, opacity in keys])


def main():
    with Client() as client:
        client.edit("project_open", path=str(SOURCE))
        draw_surprise(client)
        assemble_head(client)
        soften_worried_lips(client)
        box = (665, 220, 1350, 855)
        poses = ({HEAD_AXIS: -1, "ParamExpressionMouth": 4, "ParamWorryReaction": 1},
                 {HEAD_AXIS: 0},
                 {HEAD_AXIS: 1, "ParamExpressionMouth": 6, "ParamEyeBallX": -.23,
                  "ParamEyeLOpen": .90, "ParamEyeROpen": .95},
                 {HEAD_AXIS: -.30, "ParamExpressionMouth": 7, SURPRISE_AXIS: 1})
        preview = Image.new("RGBA", (len(poses) * 685, 635), "#25232a")
        for i, pose in enumerate(poses):
            preview.alpha_composite(render(client, box, pose), (i * 685, 0))
        preview.save(CACHE / "suiyue_head_motion_seam_preview.png")
        export_model(client, TARGET, "HeadMotionCubism50", "HeadMotionCmo3")


if __name__ == "__main__":
    main()
