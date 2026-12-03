"""Carry the original standalone Suiyue expressions into the Journey rig."""

import numpy as np
from PIL import Image

from design_suiyue_expressions import EXPRESSION_AXIS, FORMS, OPEN_AXIS
from polish_suiyue_expression_art import TARGET as SOURCE, layer_for
from refine_suiyue_journey_face import CACHE, JOURNEY, ROOT, Client, export_model

PORTRAITS = ROOT / "Assets/Resources/characters/suiyue"
TARGET = JOURNEY / "suiyue_journey_original_expressions.psd2live"
WORRY = "ParamWorryReaction"
BROW = "ParamSeriousBrow"


def original_mouth(name, area, size):
    with Image.open(PORTRAITS / f"{name}.png") as source:
        mouth = np.array(source.convert("RGBA").crop(area))
    # The mouths are warm against the skin. Keep their dark lip edge and cavity gradients.
    green = mouth[..., 1].astype(float)
    mouth[..., 3] = np.round(np.clip((191-green)/35, 0, 1) * mouth[..., 3]).astype(np.uint8)
    art = Image.fromarray(mouth)
    bounds = art.getbbox()
    if bounds is None:
        raise ValueError(f"No mouth material found in {name}.")
    return art.crop(bounds).resize(size, Image.Resampling.LANCZOS)


def match_curiosity(client):
    path = CACHE / "journey_curious_round_mouth.png"
    original_mouth("curious", (482, 406, 527, 459), (23, 21)).save(path)
    speech, _ = layer_for(client, "mouth_speech")
    inserted = client.edit("layer_import_images", paths=[str(path)], anchor_layer_id=speech, in_front=True)
    layer, rect = layer_for(client, path.stem)
    client.edit("layer_transform", layer_id=layer, translate=[1020 - rect[0], 556 - rect[1]])
    old = mouth_mesh(client, "journey_expression_mouth_curious")
    for target, is_new in ((old, False), (inserted["affectedObjectIds"][0], True)):
        client.edit("keyform_apply", changes=[
            dict(op="set", target=target, key={OPEN_AXIS: opening, EXPRESSION_AXIS: form},
                 channels={"opacity": float(is_new and form == FORMS.index("curious") and opening == 0),
                           **({"drawOrder": 752} if is_new else {})})
            for form in range(len(FORMS)) for opening in (0, .5, 1)
        ])


def mouth_mesh(client, name):
    layer, _ = layer_for(client, name)
    rows, _ = client.call("workspace_inspect", {"scope": "objects", "query": name})
    return next(row["target"] for row in rows["items"] if row["layerId"] == layer)


def match_worry(client):
    client.edit("parameter_create", parameter_id=WORRY, name="Worried reaction", min=0, max=1, default=0)
    path = CACHE / "journey_worried_round_mouth.png"
    original_mouth("worried", (407, 379, 465, 449), (30, 34)).save(path)
    speech, _ = layer_for(client, "mouth_speech")
    inserted = client.edit("layer_import_images", paths=[str(path)], anchor_layer_id=speech, in_front=True)
    layer, rect = layer_for(client, path.stem)
    client.edit("layer_transform", layer_id=layer, translate=[1016 - rect[0], 551 - rect[1]])
    old_mesh = mouth_mesh(client, "journey_expression_mouth_worried")
    for mesh, visible_when in ((old_mesh, 0), (inserted["affectedObjectIds"][0], 1)):
        client.edit("keyform_apply", changes=[
            dict(op="set", target=mesh, key={OPEN_AXIS: opening, EXPRESSION_AXIS: form, WORRY: reaction},
                 channels={"opacity": float(form == FORMS.index("worried") and opening == 0 and reaction == visible_when),
                           **({"drawOrder": 751} if visible_when else {})})
            for form in range(len(FORMS)) for opening in (0, .5, 1) for reaction in (0, 1)
        ])


def match_serious_brows(client):
    client.edit("parameter_create", parameter_id=BROW, name="Serious brow pinch", min=0, max=1, default=0)
    result = client.edit("rig_deform", changes=[
        dict(target=f"mesh:eye_{side}_brow", key={f"ParamBrow{side}Y": height, BROW: 1},
             operations=[dict(type="rotate", degrees=angle, pivot=[.5, .5]),
                         dict(type="translate", delta=[inward, .14])])
        for side, angle, inward in (("R", 20, .09), ("L", -20, -.09))
        for height in (-1, 0, 1)
    ])
    if result.get("geometry_diagnostics", {}).get("safe") is False:
        raise RuntimeError("Brow deformation reported unsafe mesh geometry.")


def main():
    with Client() as client:
        client.edit("project_open", path=str(SOURCE))
        match_curiosity(client)
        match_worry(client)
        match_serious_brows(client)
        export_model(client, TARGET, "OriginalExpressionsCubism50", "OriginalExpressionsCmo3")


if __name__ == "__main__":
    main()
