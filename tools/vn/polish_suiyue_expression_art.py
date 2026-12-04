"""Soften the Journey expression art using the original Suiyue face split."""

from base64 import b64encode
from io import BytesIO

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

from design_suiyue_expressions import FORMS, OPEN_AXIS, EXPRESSION_AXIS
from refine_suiyue_journey_face import CACHE, JOURNEY, ROOT, Client, import_plate, export_model

ORIGINAL = ROOT / "tools/vn/suiyue_layers_refinement_20261106/layers"
SOURCE = JOURNEY / "suiyue_journey_expression_design.psd2live"
TARGET = JOURNEY / "suiyue_journey_expression_polished.psd2live"
FACE_BOX = (958, 464, 1114, 606)
FEATURES = ((1022, 485, 1068, 537), (986, 544, 1074, 584))

# Curves describe the lip seam in the original cropped face coordinates.
LIPS = {
    "smile": (((1005, 558), (1018, 573), (1047, 574), (1060, 555)), 1.68),
    "gentle": (((1011, 561), (1021, 570), (1040, 569), (1054, 558)), 1.17),
    "serious": (((1010, 563), (1025, 563), (1040, 563), (1055, 561)), 1.28),
    "worried": (((1008, 566), (1022, 558), (1040, 559), (1057, 566)), 1.37),
    "curious": (((1019, 565), (1027, 560), (1037, 560), (1042, 565)), 1.18),
    "smug": (((1006, 565), (1023, 572), (1047, 566), (1059, 556)), 1.55),
}


def render(client, box, parameters=None, layers=None):
    left, top, right, bottom = box
    request = dict(viewport=dict(mode="canvas_rect", left=left, top=top, width=right-left, height=bottom-top),
                   target_long_edge=max(right-left, bottom-top), background="transparent")
    if parameters:
        request["parameters"] = parameters
    if layers is not None:
        request["include_layer_ids"] = layers
    _, images = client.call("view_render_model", request)
    return Image.open(BytesIO(images[0])).convert("RGBA")


def layer_for(client, name):
    rows, _ = client.call("workspace_inspect", {"scope": "layers", "query": name})
    layer = next(row["id"] for row in rows["items"] if row["name"] == name)
    rect = client.call("layer_get_texture", {"layer_id": layer})[0]["canvas_rect"]
    return layer, tuple(round(rect[key]) for key in ("left", "top", "width", "height"))


def fill_skin_joins(client):
    before = render(client, FACE_BOX, layers=["face_base_visible"])
    left, top, right, bottom = FACE_BOX
    pixels = np.asarray(before).astype(np.float32)
    width, height = before.size
    y, x = np.mgrid[top:bottom, left:right]
    skin = (pixels[..., 3] > 248) & (pixels[..., 0] > 200) & (pixels[..., 0] - pixels[..., 1] > 18)
    combined = Image.new("RGBA", before.size)
    for x0, y0, x1, y1 in FEATURES:
        sides = np.maximum.reduce((x0-x, x-x1, y0-y, y-y1))
        fit = skin & (sides >= 7) & (sides <= 14)
        xx = (x - (x0+x1)/2) / 50
        yy = (y - (y0+y1)/2) / 50
        basis = np.stack((np.ones_like(xx), xx, yy, xx*xx, xx*yy, yy*yy), axis=-1)
        color = pixels[fit, :3]
        params = np.linalg.lstsq(basis[fit], color, rcond=None)[0]
        residual = np.max(np.abs(basis[fit] @ params - color), axis=1)
        keep = residual <= np.quantile(residual, .8)
        params = np.linalg.lstsq(basis[fit][keep], color[keep], rcond=None)[0]
        alpha = Image.new("L", (width, height))
        ImageDraw.Draw(alpha).rectangle((x0-left-5, y0-top-5, x1-left+5, y1-top+5), fill=255)
        art = np.dstack((np.clip(basis @ params, 0, 255).astype(np.uint8),
                         np.array(alpha.filter(ImageFilter.GaussianBlur(3.1)))))
        combined.alpha_composite(Image.fromarray(art))
    bounds = combined.getbbox()
    path = CACHE / "journey_soft_feature_underlay.png"
    combined.crop(bounds).save(path)
    import_plate(client, (path, left + bounds[0], top + bounds[1]), "nose", in_front=False)


def closed_lip_image(form, rect):
    left, top, width, height = rect
    scale = 8
    art = Image.new("RGBA", (width * scale, height * scale))
    ink = (111, 59, 65, 202)
    wash = (208, 126, 122, 71)
    draw = ImageDraw.Draw(art)

    def stamp(x, y, weight, color):
        draw.ellipse(tuple(round(v * scale) for v in
                     (x-left-weight, y-top-weight, x-left+weight, y-top+weight)), fill=color)

    def curve(points, weight, color, start=0., end=1.):
        for fraction in np.linspace(start, end, 100):
            s, t = 1 - fraction, fraction
            x, y = (s**3*a + 3*s*s*t*b + 3*s*t*t*c + t**3*d for a,b,c,d in zip(*points))
            stamp(x, y, weight * (.26 + .74 * (4*s*t)**.64), color)

    if form == "surprise":
        for bounds, color in (((1022, 555, 1040, 573), (124, 66, 71, 226)),
                              ((1025, 566, 1037, 571), (187, 110, 113, 216))):
            draw.ellipse(tuple(round((value-(left if i%2==0 else top))*scale) for i,value in enumerate(bounds)), fill=color)
    else:
        points, weight = LIPS[form]
        curve(tuple((x, y+4) for x,y in points), .81, wash, .25, .75)
        curve(points, weight, ink)
    return art.resize((width, height), Image.Resampling.LANCZOS)


def speech_image(rect):
    pieces = ("mouth_cavity", "mouth_teeth", "mouth_tongue", "mouth_upper_lip", "mouth_lower_lip")
    source = Image.new("RGBA", (992, 1586))
    for name in pieces:
        with Image.open(ORIGINAL / (name + ".png")) as piece:
            source.alpha_composite(piece.convert("RGBA"))
    rgba = np.array(source.crop(source.getbbox()))
    pixels = rgba[..., :3].astype(np.float32)
    dark = np.clip((229-pixels[..., 0])/33, 0, 1)
    teeth = np.clip((29-(pixels[..., 0]-pixels[..., 2]))/12, 0, 1) * (pixels[..., 1] > 164)
    alpha = np.maximum(dark, teeth) * rgba[..., 3]
    rgba[..., 3] = alpha.astype(np.uint8)
    lip = Image.fromarray(rgba)
    return lip.crop(lip.getbbox()).resize(rect[2:], Image.Resampling.LANCZOS)


def replace_expression_art(client):
    rects = [layer_for(client, f"journey_expression_mouth_{form}") for form in FORMS[1:]]
    artists = [closed_lip_image(form, rect) for form, (_, rect) in zip(FORMS[1:], rects, strict=True)]
    speech = layer_for(client, "mouth_speech")
    changes = []
    for (layer, _), art in zip((*rects, speech), (*artists, speech_image(speech[1])), strict=True):
        png = BytesIO()
        art.save(png, format="PNG")
        changes.append(dict(operation="layer_replace_image",
                            request=dict(layer_id=layer, png_base64=b64encode(png.getvalue()).decode(),
                                         fit="stretch", rebuild_mesh=False)))
    client.edit("workspace_apply_edits", summary="Original mouth materials and softer lip contours", edits=changes)


def finish_art(client):
    replace_expression_art(client)
    preview = Image.new("RGBA", (156 * 4, 142 * 2), "#392f35")
    for i, form in enumerate(range(8)):
        preview.alpha_composite(render(client, FACE_BOX, {EXPRESSION_AXIS: form, OPEN_AXIS: float(i == 7)}),
                                (156 * (i % 4), 142 * (i // 4)))
    preview.resize((1248, 568), Image.Resampling.NEAREST).save(CACHE / "quiet_expression_art_preview.png")
    export_model(client, TARGET, "ExpressionPolishCubism50", "ExpressionPolishCmo3")


def main():
    with Client() as client:
        client.edit("project_open", path=str(SOURCE))
        fill_skin_joins(client)
        finish_art(client)


if __name__ == "__main__":
    main()
