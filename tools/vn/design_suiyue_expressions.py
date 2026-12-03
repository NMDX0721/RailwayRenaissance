"""Author distinct Suiyue mouth silhouettes on the Chapter 3 Cubism rig."""

from PIL import Image, ImageDraw

from refine_suiyue_journey_face import CACHE, JOURNEY, SEAM_TARGET, Client

EXPRESSION_AXIS = "ParamExpressionMouth"
OPEN_AXIS = "ParamMouthOpenY"
FORMS = ("normal", "smile", "gentle", "serious", "worried", "curious", "smug", "surprise")


def paint_mouth(form):
    scale = 8
    image = Image.new("RGBA", (76 * scale, 34 * scale))
    draw = ImageDraw.Draw(image)

    def ellipse(bounds, color):
        draw.ellipse(tuple(round(value * scale) for value in bounds), fill=color)

    def curve(points, ink, weight):
        start, first, second, end = points
        for i in range(101):
            t = i / 100
            s = 1 - t
            x, y = (s**3 * a + 3*s*s*t*b + 3*s*t*t*c + t**3*d
                    for a, b, c, d in zip(start, first, second, end))
            radius = weight * (.31 + .69 * (4 * t * s)**.55)
            ellipse((x - radius, y - radius, x + radius, y + radius), ink)

    ink = (117, 64, 64, 239)
    shadow = (164, 91, 88, 114)
    if form == "smile":
        curve(((6, 12), (20, 29), (55, 30), (70, 9)), ink, 2.3)
        curve(((22, 26), (35, 31), (49, 31), (57, 25)), shadow, 1.05)
    elif form == "gentle":
        curve(((15, 15), (25, 23), (48, 23), (61, 13)), (138, 81, 79, 225), 1.5)
        curve(((28, 22), (34, 25), (44, 25), (49, 22)), shadow, .8)
    elif form == "serious":
        curve(((13, 17), (27, 14), (46, 15), (63, 15)), ink, 1.65)
        curve(((27, 21), (33, 23), (42, 22), (48, 20)), shadow, .8)
    elif form == "worried":
        curve(((12, 21), (24, 13), (32, 11), (42, 13)), ink, 1.75)
        curve(((42, 13), (51, 14), (58, 17), (64, 21)), ink, 1.65)
        curve(((26, 22), (33, 20), (42, 20), (49, 23)), shadow, .9)
    elif form == "curious":
        curve(((24, 17), (31, 12), (41, 12), (48, 18)), ink, 1.45)
        curve(((28, 20), (35, 24), (42, 23), (46, 19)), shadow, 1.05)
    elif form == "smug":
        curve(((10, 19), (29, 22), (55, 23), (66, 8)), ink, 2.1)
        curve(((60, 10), (64, 7), (68, 8), (70, 11)), shadow, 1.1)
        curve(((29, 24), (38, 27), (52, 25), (59, 20)), shadow, .8)
    elif form == "surprise":
        ellipse((26, 5, 51, 30), (110, 57, 65, 249))
        ellipse((31, 20, 46, 27), (174, 100, 108, 255))
    else:
        raise ValueError(form)
    image = image.resize((76, 34), Image.Resampling.LANCZOS)
    bounds = image.getbbox()
    path = CACHE / f"journey_expression_mouth_{form}.png"
    image.crop(bounds).save(path)
    return path, (994 + bounds[0], 547 + bounds[1])


def author(client):
    client.edit("project_open", path=str(SEAM_TARGET))
    client.edit("parameter_create", parameter_id=EXPRESSION_AXIS, name="Journey mouth silhouette",
                min=0, max=len(FORMS) - 1, default=0)
    openings = (0, .5, 1)
    neutral = []
    for shape in (-1, 0, 1):
        for index in range(len(FORMS)):
            for opening in openings:
                neutral.append(dict(op="set", target="mesh:mouth_closed",
                                    key={OPEN_AXIS: opening, EXPRESSION_AXIS: index, "ParamMouthForm": shape},
                                    channels={"opacity": float(index == 0 and opening == 0)}))
    client.edit("keyform_apply", changes=neutral)
    for selected, form in enumerate(FORMS[1:], 1):
        path, position = paint_mouth(form)
        inserted = client.edit("layer_import_images", paths=[str(path)], anchor_layer_id="mouth_closed", in_front=True)
        objects, _ = client.call("workspace_inspect", {"scope": "layers", "query": path.stem})
        layer = next(item for item in objects["items"] if item["name"] == path.stem)
        rect = client.call("layer_get_texture", {"layer_id": layer["id"]})[0]["canvas_rect"]
        client.edit("layer_transform", layer_id=layer["id"],
                    translate=[position[0] - rect["left"], position[1] - rect["top"]])
        client.edit("keyform_apply", changes=[
            dict(op="set", target=inserted["affectedObjectIds"][0], key={OPEN_AXIS: opening, EXPRESSION_AXIS: index},
                 channels={"opacity": float(index == selected and opening == 0)})
            for index in range(len(FORMS)) for opening in openings
        ])
        print("Authored", form, flush=True)
    client.edit("settings_update", changes={"runtimeTarget": "Cubism50"})
    runtime = JOURNEY / "ExpressionDesignCubism50"
    runtime.mkdir(exist_ok=True)
    result = client.edit("project_export_target", target="moc3", output_directory=str(runtime))
    if result.get("losses"):
        raise RuntimeError(f"Runtime export losses: {result['losses']}")
    print("Runtime exported", result["files"], flush=True)
    client.edit("project_save_as", path=str(JOURNEY / "suiyue_journey_expression_design.psd2live"))
    editable = JOURNEY / "ExpressionDesignCmo3"
    editable.mkdir(exist_ok=True)
    result = client.edit("project_export_target", target="cmo3", output_directory=str(editable))
    print("Editable export", result["files"], result.get("losses"), flush=True)


if __name__ == "__main__":
    with Client() as session:
        author(session)
