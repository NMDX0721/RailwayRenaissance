"""Draw antialiased eye shapes on Suiyue's existing Cubism source layers."""
import argparse

import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont

from shape_suiyue_eye_contours import Group, OUT, OUTPUT, PSDImage, ROOT, VIEW, copy_layers


TARGET = OUT / "suiyue_fullbody_hd_eye_redraw_candidate.psd"
REVIEW = ROOT / "tools/vn/cubism_eye_rig_review/eye_redraw_psd_comparison.png"
SMOOTH_TARGET = OUT / "suiyue_fullbody_hd_eye_smooth_candidate.psd"
SMOOTH_REVIEW = ROOT / "tools/vn/cubism_eye_rig_review/eye_smooth_psd_comparison.png"
PROFILE_TARGET = OUT / "suiyue_fullbody_hd_eye_profile_candidate.psd"
PROFILE_REVIEW = ROOT / "tools/vn/cubism_eye_rig_review/eye_profile_psd_comparison.png"
SOFT_EDGE_TARGET = OUT / "suiyue_fullbody_hd_eye_soft_edge_candidate.psd"
SOFT_EDGE_REVIEW = ROOT / "tools/vn/cubism_eye_rig_review/eye_soft_edge_psd_comparison.png"
REVIEW_TARGET = OUT / "suiyue_fullbody_hd_eye_review_candidate.psd"
REVIEW_COMPARISON = ROOT / "tools/vn/cubism_eye_rig_review/eye_review_psd_comparison.png"
QUALITY = 5
# Coordinates use the 1984 × 3172 source canvas. Each tuple after the start
# contains the two cubic control points and the end of that segment.
EYES = {
    "R": {
        "top": ((881, 433), (899, 425, 922, 425, 943, 429), (957, 431, 966, 437, 974, 440),
                (978, 441, 980, 445, 983, 449)),
        "bottom": ((983, 449), (981, 454, 978, 457, 974, 458), (972, 462, 968, 467, 962, 469),
                   (947, 475, 921, 475, 906, 469), (895, 463, 885, 448, 881, 433)),
        "upper_ink": ((856, 415), (870, 420, 875, 419, 883, 418), (904, 411, 930, 411, 946, 417),
                      (962, 423, 972, 432, 977, 438), (981, 442, 982, 445, 984, 449)),
        "wing": ((881, 433), (873, 431, 865, 424, 856, 415)),
        "crease": ((880, 415), (897, 405, 913, 401, 932, 407), (943, 409, 950, 412, 956, 416)),
        "upper_lashes": (((866, 420), (861, 411), (875, 418)), ((880, 417), (875, 408), (888, 415)),
                         ((893, 413), (889, 404), (901, 412)), ((907, 411), (905, 405), (914, 411))),
        "lower_lashes": (((895, 459), (893, 463), (899, 462)), ((903, 466), (901, 470), (907, 468)),
                         ((913, 471), (911, 474), (917, 472))),
        "inner": ((983, 449), (978, 452), (974, 458), (970, 462)),
    },
    "L": {
        "top": ((1082, 480), (1086, 473, 1088, 471, 1093, 469), (1109, 462, 1125, 460, 1140, 460),
                (1157, 461, 1171, 466, 1181, 468)),
        "bottom": ((1181, 468), (1175, 482, 1167, 488, 1157, 493), (1144, 499, 1126, 504, 1108, 500),
                   (1100, 499, 1095, 496, 1092, 492), (1087, 491, 1084, 486, 1082, 480)),
        "upper_ink": ((1083, 475), (1090, 466, 1099, 458, 1111, 455), (1127, 450, 1148, 448, 1162, 453),
                      (1177, 457, 1187, 456, 1195, 450)),
        "wing": ((1181, 468), (1189, 462, 1193, 455, 1195, 450)),
        "crease": ((1099, 456), (1111, 445, 1131, 440, 1149, 441), (1159, 441, 1168, 444, 1174, 447)),
        "upper_lashes": (((1181, 456), (1191, 445), (1175, 454)), ((1172, 454), (1176, 446), (1167, 452)),
                         ((1160, 450), (1162, 442), (1153, 448)), ((1147, 447), (1147, 441), (1141, 448))),
        "lower_lashes": (((1165, 488), (1171, 492), (1162, 490)), ((1156, 494), (1161, 498), (1152, 496)),
                         ((1146, 498), (1149, 501), (1142, 500))),
        "inner": ((1082, 480), (1088, 484), (1092, 492), (1097, 496)),
    },
}

# Tangent-matched turns replace the previous short angular segments at the
# nasal corners. Keep the change inside each existing texture's bounds.
SMOOTH_CORNERS = {
    "R": {
        "top": (EYES["R"]["top"][:2] + ((959, 432, 978.5, 440, 978.5, 449),)),
        "bottom": ((978.5, 449), (978.5, 455, 974, 461, 968, 465), (960.5, 470, 954, 470.5, 946, 471.5),
                   (930, 473.5, 915, 472.4, 906, 469), EYES["R"]["bottom"][-1]),
        "upper_ink": (EYES["R"]["upper_ink"][:3] + ((963, 423, 978.5, 439, 978.5, 449),)),
    },
    "L": {
        "top": ((1086, 476), (1086, 472.5, 1094, 467.5, 1101, 465), (1112, 461, 1127, 460, 1140, 460),
                EYES["L"]["top"][-1]),
        "bottom": (EYES["L"]["bottom"][:3] + ((1095, 497.2, 1086, 487, 1086, 476),)),
        "upper_ink": (((1086, 476), (1086, 468.5, 1099, 458, 1111, 455)) + EYES["L"]["upper_ink"][2:]),
    },
}

# The reference has a shallow lower-lid run after the nasal turn on R. On L
# the shallow run tilts toward the outer half before turning up to the wing.
REFERENCE_PROFILE = {
    "R": {
        **SMOOTH_CORNERS["R"],
        "top": ((881, 433), (894, 427, 910, 426, 926, 427), (943, 428, 955, 432, 965, 437),
                (972, 440.5, 979, 444, 979, 449)),
        "bottom": ((979, 449), (979, 457, 978.5, 463, 974, 467.3), (969, 472, 961, 472.5, 952, 472.7),
                   (941, 472.9, 929, 472.2, 921, 470.8), (902, 467.5, 889, 450, 881, 433)),
        "upper_ink": (SMOOTH_CORNERS["R"]["upper_ink"][:-1] + ((964, 424, 979, 439, 979, 449),)),
    },
    "L": {
        **SMOOTH_CORNERS["L"],
        "top": ((1086, 476), (1086, 472.5, 1092, 468.7, 1100, 465.5), (1110, 461.5, 1124, 460, 1137, 460),
                (1157, 460, 1171, 465, 1181, 468)),
        "bottom": ((1181, 468), (1175.8, 481.5, 1168.5, 490, 1159, 495), (1151.5, 499, 1144, 502, 1137, 502.7),
                   (1125, 503.9, 1112, 500.8, 1101, 497.5), (1093, 495.1, 1086, 490.5, 1086, 476)),
    },
}

REVIEW_LIDS = {
    "R": {
        "upper_ink": ((862, 417), (873, 419, 878, 419, 884, 416), (900, 407, 929, 410, 946, 416),
                      (963, 422, 977, 438, 979, 449)),
        "wing": ((881, 433), (874, 430, 866, 424, 862, 417)),
        "upper_lashes": (((868, 420), (864, 412), (876, 418)), ((883, 417), (878, 405), (892, 413)),
                         ((898, 413), (895, 407), (907, 412)), ((917, 412), (918, 406), (924, 412))),
    },
    "L": {
        "upper_ink": ((1086, 476), (1086, 468.5, 1099, 458, 1111, 454), (1127, 448, 1148, 448, 1162, 453),
                      (1176, 457, 1186, 456, 1192, 452)),
        "wing": ((1181, 468), (1187, 463, 1190, 456, 1192, 452)),
        "upper_lashes": (((1180, 456), (1188, 447), (1174, 455)), ((1167, 453), (1173, 443), (1160, 452)),
                         ((1149, 449), (1150, 442), (1143, 450))),
    },
}


def curve(spec):
    points = [spec[0]]
    for segment in spec[1:]:
        p0 = np.asarray(points[-1])
        p1, p2, p3 = np.asarray(segment).reshape(3, 2)
        for t in np.linspace(0, 1, 25)[1:]:
            points.append(tuple((1-t)**3*p0 + 3*t*(1-t)**2*p1 + 3*t*t*(1-t)*p2 + t**3*p3))
    return points


def local(layer, path):
    return [((x - layer.left) * QUALITY, (y - layer.top) * QUALITY) for x, y in path]


def plate(layer):
    return Image.new("RGBA", (layer.width * QUALITY, layer.height * QUALITY))


def finish(art, layer):
    return art.resize((layer.width, layer.height), Image.Resampling.LANCZOS)


def sclera(layer, eye):
    art = plate(layer)
    top, bottom = curve(eye["top"]), curve(eye["bottom"])
    ImageDraw.Draw(art).polygon(local(layer, top + bottom), fill="white")
    alpha = np.array(finish(art, layer).getchannel("A"))
    y, x = np.indices(alpha.shape)
    edge = np.asarray(top)
    upper = np.interp(x[0] + layer.left, edge[:, 0], edge[:, 1])
    depth = (y + layer.top - upper) / 15
    shadow = (.48 * np.clip(1 - depth, 0, 1))[..., None]
    lit, dark = np.array([247, 241, 244]), np.array([151, 128, 157])
    color = np.rint(lit * (1 - shadow) + dark * shadow).astype(np.uint8)
    return Image.fromarray(np.dstack((color, alpha)))


def upper_lid(layer, eye, side):
    art = plate(layer)
    draw = ImageDraw.Draw(art)
    opening = curve(eye["top"])
    boundary = curve(eye["upper_ink"]) + (opening[::-1] + curve(eye["wing"]) if side == "R" else
                                           curve(eye["wing"])[::-1] + opening[::-1])
    draw.line(local(layer, curve(eye["crease"])), fill=(153, 91, 91, 120), width=QUALITY, joint="curve")
    ink = plate(layer)
    mask = ImageDraw.Draw(ink)
    mask.polygon(local(layer, boundary), fill=(32, 17, 23, 255))
    top = np.array(curve(eye["upper_ink"]))
    for first, tip, last in eye["upper_lashes"]:
        offset = .70 * (np.array(tip) - (np.array(first) + last) / 2)
        first = (first[0], max(first[1], np.interp(first[0], top[:, 0], top[:, 1]) + 1.6))
        last = (last[0], max(last[1], np.interp(last[0], top[:, 0], top[:, 1]) + 1.6))
        tip = tuple((np.array(first) + last) / 2 + offset)
        wedge = curve((first, (*first, (first[0] + tip[0]) / 2, tip[1] + 2, *tip),
                       ((tip[0] + last[0]) / 2, tip[1] + 2, *last, *last)))
        mask.polygon(local(layer, wedge), fill=(34, 19, 25, 253))
    accents = plate(layer)
    draw_ink = ImageDraw.Draw(accents)
    draw_ink.line(local(layer, top[11:-10] + (0, 4)), fill=(69, 37, 38, 105), width=4, joint="curve")
    draw_ink.line(local(layer, top[24:-15] + (0, 6)), fill=(62, 33, 37, 85), width=3, joint="curve")
    accents.putalpha(Image.fromarray(np.minimum(np.array(accents.getchannel("A")), np.array(ink.getchannel("A")))))
    art.alpha_composite(Image.alpha_composite(ink, accents))
    return finish(art, layer)


def lower_lid(layer, eye):
    art = plate(layer)
    draw = ImageDraw.Draw(art)
    edge = curve(eye["bottom"])
    outline = [(x, y + .85) for x, y in edge]
    draw.line(local(layer, outline), fill=(165, 91, 102, 165), width=7, joint="curve")
    lash_edge = np.array(sorted(edge)) if eye.get("anchor_lower_lashes") else None
    for first, tip, last in eye["lower_lashes"]:
        if lash_edge is not None:
            drop = max(2, tip[1] - (first[1] + last[1]) / 2)
            first = (first[0], np.interp(first[0], lash_edge[:, 0], lash_edge[:, 1]) + .5)
            last = (last[0], np.interp(last[0], lash_edge[:, 0], lash_edge[:, 1]) + .5)
            tip = (tip[0], (first[1] + last[1]) / 2 + drop)
        draw.polygon(local(layer, (first, tip, last)), fill=(93, 51, 65, 190))
    if eye["inner"]:
        draw.polygon(local(layer, eye["inner"]), fill=(208, 132, 138, 113))
    return finish(art, layer)


def primary_highlight(layer):
    art = plate(layer)
    w, h = art.size
    ImageDraw.Draw(art).ellipse((w*.17, h*.12, w*.81, h*.79), fill=(255, 248, 253, 247))
    return finish(art, layer)


def iris_highlight(layer, primary):
    pixels = np.array(layer.topil().convert("RGBA"))
    h, w = pixels.shape[:2]
    y, x = np.indices((h, w), dtype=np.float32)
    visible = np.where(pixels[:, :, 3] >= 128)[0]
    first, last = visible[0], visible[-1]
    old_center = first + (last - first + 1) * .69
    old_dot = ((x - w*.29)**2 + (y - old_center)**2 < 10).astype(np.uint8)
    rgb = cv2.inpaint(pixels[:, :, :3].copy(), old_dot, 3, cv2.INPAINT_TELEA)
    glint_x = primary.left - layer.left + primary.width * .5 + 5.5
    glint_y = primary.top - layer.top + primary.height * .5 + 6.5
    weight = .80 * np.exp(-((x - glint_x)**2 + (y - glint_y)**2) / 1.75)
    weight *= (pixels[:, :, 3] > 128)
    pixels[:, :, :3] = np.rint(rgb * (1 - weight[..., None]) + np.array([248, 225, 242]) * weight[..., None])
    return Image.fromarray(pixels)


def comparison(source, result):
    board = Image.new("RGBA", (810, 255), "#29252d")
    draw = ImageDraw.Draw(board)
    font = ImageFont.truetype("C:/Windows/Fonts/msyh.ttc", 18)
    viewport = (VIEW[0], 395, VIEW[2], 535)
    for index, (name, psd) in enumerate((("重画前", source), ("重画后 · PSD", result))):
        x = index * 409
        draw.text((x + 10, 7), name, fill="white", font=font)
        art = psd.composite(viewport=viewport, force=True, ignore_preview=True, alpha=0, apply_icc=False)
        board.alpha_composite(art.convert("RGBA"), dest=(x, 39))
    return board.crop((0, 0, board.width, 182))


def soften_inner_edge(layer, side, upper, art=None):
    """Fade the nose-side ink while retaining the existing lid silhouette."""
    if art is None:
        art = layer.topil().convert("RGBA")
    rgba = np.array(art, dtype=np.float32)
    x = np.arange(layer.left, layer.right)
    corner = REFERENCE_PROFILE[side]["bottom"][0][0] if side == "R" else REFERENCE_PROFILE[side]["top"][0][0]
    distance = corner - x if side == "R" else x - corner
    progress = np.clip(distance / (19 if upper else 24), 0, 1)
    taper = progress**2 * (3 - 2 * progress)
    warmth = (.68 if upper else .38) * (1 - taper)
    rgb = np.array([150, 88, 92], dtype=np.float32)
    rgba[:, :, :3] = rgba[:, :, :3] * (1 - warmth[None, :, None]) + rgb * warmth[None, :, None]
    rgba[:, :, 3] *= .07 + .93 * taper
    return Image.fromarray(np.rint(rgba).astype(np.uint8))


def review_eye_white(layer, side):
    pixels = np.array(layer.topil().convert("RGBA"))
    y, x = np.indices(pixels.shape[:2], dtype=np.float32)
    x += layer.left
    y += layer.top
    top = np.array(curve(REFERENCE_PROFILE[side]["top"]))
    relative_x = (x - top[0, 0]) / (top[-1, 0] - top[0, 0])
    temple = 1 - relative_x if side == "R" else relative_x
    depth = y - np.interp(x, top[:, 0], top[:, 1])
    strength = .70 * np.clip((9 + 5 * temple - depth) / 6, 0, 1)
    light = np.array([248, 242, 246])
    shadow = np.array([156, 142, 174])
    rgb = light * (1 - strength[..., None]) + shadow * strength[..., None]
    corner = np.clip((temple - .89) * 6.3, 0, .62) * np.clip((22 - depth) / 18, 0, 1)
    pixels[:, :, :3] = np.rint(rgb * (1 - corner[..., None]) + np.array([142, 71, 77]) * corner[..., None])
    return Image.fromarray(pixels)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    modes = parser.add_mutually_exclusive_group()
    modes.add_argument("--smooth-inner", action="store_true", help="Refine nasal contours on the eye redraw PSD")
    modes.add_argument("--reference-profile", action="store_true", help="Fit the lid curves to the paintover reference")
    modes.add_argument("--soft-inner-edge", action="store_true", help="Soften the nose-side lash and lid ink")
    modes.add_argument("--review-detail", action="store_true", help="Refine upper eyelid shapes and cast shadows")
    args = parser.parse_args()
    if args.review_detail:
        source_path, target, review, profile = SOFT_EDGE_TARGET, REVIEW_TARGET, REVIEW_COMPARISON, None
    elif args.soft_inner_edge:
        source_path, target, review, profile = PROFILE_TARGET, SOFT_EDGE_TARGET, SOFT_EDGE_REVIEW, None
    elif args.reference_profile:
        source_path, target, review, profile = SMOOTH_TARGET, PROFILE_TARGET, PROFILE_REVIEW, REFERENCE_PROFILE
    elif args.smooth_inner:
        source_path, target, review, profile = TARGET, SMOOTH_TARGET, SMOOTH_REVIEW, SMOOTH_CORNERS
    else:
        source_path, target, review, profile = OUTPUT, TARGET, REVIEW, None
    source = PSDImage.open(source_path)
    layers = {layer.name: layer for layer in source.descendants()}
    changed = {}
    for side, eye in EYES.items():
        prefix = f"eye_{side}_"
        if args.review_detail:
            lid = layers[prefix + "upper_lid"]
            final_eye = {**eye, **REFERENCE_PROFILE[side], **REVIEW_LIDS[side]}
            changed[lid.name] = soften_inner_edge(lid, side, upper=True, art=upper_lid(lid, final_eye, side))
            changed[prefix + "sclera"] = review_eye_white(layers[prefix + "sclera"], side)
            continue
        if args.soft_inner_edge:
            for part in ("upper_lid", "lower_lid"):
                name = prefix + part
                changed[name] = soften_inner_edge(layers[name], side, upper=part == "upper_lid")
            continue
        if profile:
            eye = {**eye, **profile[side], "inner": ()}
        if args.reference_profile:
            eye["anchor_lower_lashes"] = True
        changed[prefix + "sclera"] = sclera(layers[prefix + "sclera"], eye)
        changed[prefix + "upper_lid"] = upper_lid(layers[prefix + "upper_lid"], eye, side)
        changed[prefix + "lower_lid"] = lower_lid(layers[prefix + "lower_lid"], eye)
        if not profile:
            highlight = layers[prefix + "highlight"]
            changed[prefix + "highlight"] = primary_highlight(highlight)
            changed[prefix + "iris"] = iris_highlight(layers[prefix + "iris"], highlight)

    candidate = PSDImage.new("RGBA", source.size, color=(0, 0, 0, 0))
    copy_layers(source, candidate, changed)
    candidate.save(target)
    result = PSDImage.open(target)
    for old, new in zip(source.descendants(), result.descendants(), strict=True):
        assert (old.name, old.bbox, old.visible, old.opacity, old.clipping) == (
            new.name, new.bbox, new.visible, new.opacity, new.clipping), old.name
        if not old.is_group():
            assert (old.topil().tobytes() == new.topil().tobytes()) == (old.name not in changed), old.name
    comparison(source, result).save(review)
    print(target, "changed:", ", ".join(changed))


if __name__ == "__main__":
    main()
