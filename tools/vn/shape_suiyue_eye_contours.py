"""Fit the eyelid and clipping silhouettes to the eye-shape paintover."""
import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont

from repair_suiyue_face_seams import Group, OUT, PSDImage, ROOT, TARGET, copy_layers


OUTPUT = OUT / "suiyue_fullbody_hd_eye_shape_candidate.psd"
REVIEW = ROOT / "tools/vn/cubism_eye_rig_review/eye_shape_psd_comparison.png"
VIEW = (830, 378, 1225, 535)
# Each sample gives the source canvas X and vertical displacement in pixels.
# Character R is on the left of the image. R rounds near the nose; the far
# eye L has a more clearly raised outer canthus and a slightly shallower lid.
PROFILE = {
    "R": (
        [(855, -4), (873, -3), (889, 0), (911, 0), (937, 1), (958, 2), (975, 3), (985, 1)],
        [(855, -4), (873, -3), (889, -2), (911, -4), (937, -3), (958, 1), (975, 3), (985, 1)],
    ),
    "L": (
        [(1080, 1), (1093, 1), (1110, 1), (1131, 1), (1150, 0), (1171, -2), (1184, -4), (1195, -5)],
        [(1080, 1), (1093, 1), (1110, -1), (1131, -2), (1150, -3), (1171, -4), (1184, -4), (1195, -5)],
    ),
}
PARTS = ("sclera", "upper_lid", "lower_lid")


def aperture_edges(sclera):
    alpha = np.array(sclera.topil().getchannel("A"))
    active = alpha >= 96
    valid = np.flatnonzero(active.any(axis=0))
    if valid.size < 2:
        raise ValueError(f"Invalid eye opening in {sclera.name}")
    rows = np.arange(alpha.shape[0])[:, None]
    top = np.where(active, rows, alpha.shape[0]).min(axis=0)
    bottom = np.where(active, rows, -1).max(axis=0)
    return sclera.left + valid, sclera.top + top[valid], sclera.top + bottom[valid]


def shape_layer(layer, aperture, profile):
    x = np.arange(layer.left, layer.right)
    y = np.arange(layer.top, layer.bottom)[:, None]
    aperture_x, aperture_top, aperture_bottom = aperture
    y_top = np.interp(x, aperture_x, aperture_top)
    y_bottom = np.maximum(np.interp(x, aperture_x, aperture_bottom), y_top + 1)
    shift_top, shift_bottom = (np.interp(x, *np.asarray(points).T) for points in profile)
    dst_top = y_top + shift_top
    dst_bottom = np.maximum(y_bottom + shift_bottom, dst_top + 1)
    # The same inverse map is used for the eye white and both eyelids, including
    # areas above/below the opening where lashes extend outside the mask.
    inside = y_top + (y - dst_top) * (y_bottom - y_top) / (dst_bottom - dst_top)
    src_y = np.where(y < dst_top, y - shift_top, np.where(y > dst_bottom, y - shift_bottom, inside))
    src_x = np.broadcast_to(x - layer.left, (layer.height, layer.width)).astype(np.float32)
    src_y = (src_y - layer.top).astype(np.float32)
    rgba = np.array(layer.topil().convert("RGBA"), dtype=np.float32)
    rgba[:, :, :3] *= rgba[:, :, 3:] / 255
    remapped = cv2.remap(rgba, src_x, src_y, cv2.INTER_LINEAR)
    alpha = remapped[:, :, 3:]
    remapped[:, :, :3] *= 255 / np.maximum(alpha, 1)
    return Image.fromarray(np.rint(remapped).clip(0, 255).astype(np.uint8))


def comparison(source, result):
    board = Image.new("RGBA", (810, 494), "#29252d")
    draw = ImageDraw.Draw(board)
    font = ImageFont.truetype("C:/Windows/Fonts/msyh.ttc", 18)
    reference = Image.open(OUT / "suiyue_face_polish_art_reference.png").crop((310, 166, 1120, 436))
    draw.text((10, 5), "眼形参考", fill="white", font=font)
    board.alpha_composite(reference.convert("RGBA"), dest=(0, 30))
    for index, (name, psd) in enumerate((("调整前 · 分层稿", source), ("调整后 · 分层稿", result))):
        x = index * 410
        draw.text((x + 10, 306), name, fill="white", font=font)
        region = psd.composite(viewport=VIEW, force=True, ignore_preview=True, color=0, alpha=0,
                               apply_icc=False).convert("RGBA")
        board.alpha_composite(region, dest=(x, 333))
    board.save(REVIEW)


def main():
    source = PSDImage.open(TARGET)
    layers = {layer.name: layer for layer in source.descendants()}
    changed = {}
    for side, profile in PROFILE.items():
        aperture = aperture_edges(layers[f"eye_{side}_sclera"])
        for part in PARTS:
            name = f"eye_{side}_{part}"
            changed[name] = shape_layer(layers[name], aperture, profile)
    result = PSDImage.new("RGBA", source.size, color=(0, 0, 0, 0))
    copy_layers(source, result, changed)
    result.save(OUTPUT)
    reopened = PSDImage.open(OUTPUT)
    for before, after in zip(source.descendants(), reopened.descendants(), strict=True):
        assert (before.name, before.bbox, before.visible, before.opacity, before.clipping) == (
            after.name, after.bbox, after.visible, after.opacity, after.clipping), before.name
        if not before.is_group():
            unchanged = before.topil().tobytes() == after.topil().tobytes()
            assert unchanged == (before.name not in changed), before.name
    comparison(source, reopened)
    print(OUTPUT, "changed:", ", ".join(changed))


if __name__ == "__main__":
    main()
