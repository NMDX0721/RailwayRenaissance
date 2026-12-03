"""Create the Journey rig from the approved Suiyue portrait in PSD2Live."""

from pathlib import Path
import sys
import uuid

from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[2]
REPAIR = ROOT / "tools/vn/suiyue_cubism_head_import/eye_underlay_repair"
CACHE = ROOT / "Library/SuiyuePSD2Live"
SOURCE = REPAIR / "psd2live_polish/suiyue_polished.psd2live"
OUTPUT = REPAIR / "psd2live_journey"
BASE_HISTORY = "history-2ad59104-f2a4-4330-9f0b-1a7f6d78fdbf"
sys.path.insert(0, str(CACHE / "3.8.3"))
from mcp_proxy import Client


def draw_mouth(path):
    """Paint the open mouth plate in the same canvas scale as the closed lips."""
    ratio = 8
    image = Image.new("RGBA", (56 * ratio, 24 * ratio))
    draw = ImageDraw.Draw(image)
    def polygon(points, color):
        draw.polygon([(x * ratio, y * ratio) for x, y in points], fill=color)

    polygon([(4, 6), (15, 9), (27, 10), (42, 9), (52, 6), (47, 14),
             (40, 19), (31, 21), (22, 20), (14, 16), (8, 11)], (112, 58, 69, 240))
    polygon([(10, 8), (20, 10), (33, 10), (45, 8), (40, 12), (19, 12)], (227, 169, 160, 255))
    polygon([(17, 16), (24, 15), (32, 15), (42, 14), (39, 18), (31, 20),
             (22, 19)], (184, 103, 111, 255))
    image.resize((56, 24), Image.Resampling.LANCZOS).save(path)


def author(client):
    def mutate(operation, **request):
        info = client.project()
        if info["project_id"]:
            request["project_id"] = info["project_id"]
        data, _ = client.call(operation, dict(request, state=info["state"], request_id=uuid.uuid4().hex))
        return data

    info = client.project()
    if not info["loaded"]:
        mutate("project_open", path=str(SOURCE))
    if client.project()["history_node_id"] != BASE_HISTORY:
        raise RuntimeError("The approved portrait must be loaded before authoring")
    path = CACHE / "mouth_speech.png"
    draw_mouth(path)
    result = mutate("layer_import_images", paths=[str(path)], anchor_layer_id="mouth_closed", in_front=True)
    print("Imported mouth", result, flush=True)
    layers, _ = client.call("workspace_inspect", {"scope": "layers", "query": "mouth_speech"})
    layer_id = next(layer["id"] for layer in layers["items"] if layer["name"] == "mouth_speech")
    mouth_mesh = result["affectedObjectIds"][0]
    texture = client.call("layer_get_texture", {"layer_id": layer_id})[0]["canvas_rect"]
    mutate("layer_transform", layer_id=layer_id, translate=[1004 - texture["left"], 554 - texture["top"]])

    mouth_axis = "ParamMouthOpenY"
    changes = []
    for target, values in (("mesh:mouth_closed", (1, 0, 0)), (mouth_mesh, (0, 1, 1))):
        for position, alpha in zip((0, .5, 1), values):
            changes.append(dict(op="set", target=target, key={mouth_axis: position},
                                channels={"opacity": alpha}))
    mutate("keyform_apply", changes=changes)
    changes = [
        dict(target=mouth_mesh, key={mouth_axis: .5},
             operations=[dict(type="scale", factors=[.89, .49], pivot=[.5, .45])]),
    ]
    for side in ("L", "R"):
        for value in (-1, 1):
            changes.append(dict(target=f"mesh:eye_{side}_brow", key={f"ParamBrow{side}Y": value},
                                operations=[dict(type="translate", delta=[0, -.16 * value])]))
    result = mutate("rig_deform", changes=changes)
    print("Rig", result.get("history_node_id"), result.get("geometry_diagnostics", {}).get("safe"), flush=True)

    # MouthForm adjusts the shape for expression at each existing speech key.
    changes = []
    for name in ("mesh:mouth_closed", mouth_mesh):
        for opening in (0, .5, 1):
            for sign in (-1, 1):
                changes.append(dict(target=name, key={mouth_axis: opening, "ParamMouthForm": sign},
                                    operations=[dict(type="scale", factors=[1 + .10 * sign, 1 + .14 * sign],
                                                     pivot=[.5, .45])]))
    mutate("rig_deform", changes=changes)
    mutate("settings_update", changes={"runtimeTarget": "Cubism50"})
    OUTPUT.mkdir(exist_ok=True)
    saved = mutate("project_save_as", path=str(OUTPUT / "suiyue_journey.psd2live"))
    print("Saved Journey rig", saved["revision"], flush=True)
    _, images = client.call("view_render_poses", dict(
        viewport=dict(mode="canvas_rect", left=828, top=365, width=410, height=235),
        poses=[{}, {mouth_axis: .5}, {mouth_axis: 1},
               {"ParamBrowLY": .38, "ParamBrowRY": .31, "ParamMouthForm": -.57},
               {"ParamBrowLY": .48, "ParamBrowRY": -.12, "ParamMouthForm": .72, mouth_axis: .45},
               {"ParamEyeLOpen": 0, "ParamEyeROpen": 0}],
        columns=3, target_long_edge=1350, background="transparent"))
    (OUTPUT / "expression_review.png").write_bytes(images[0])
    for target in ("cmo3", "moc3"):
        folder = OUTPUT / ("Cubism50" if target == "moc3" else target)
        folder.mkdir(exist_ok=True)
        result = mutate("project_export_target", target=target, output_directory=str(folder))
        print(target, result["files"], result["losses"], flush=True)


if __name__ == "__main__":
    with Client() as connection:
        author(connection)
