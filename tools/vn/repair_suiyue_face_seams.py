"""Repair thin face, hair and collar seams in Suiyue's existing PSD layers."""
import cv2
import numpy as np
from PIL import Image, ImageDraw, ImageFont

from polish_suiyue_face_layers import Group, OUT, OUTPUT, PORTRAIT, PSDImage, PixelLayer, ROOT


TARGET = OUT / "suiyue_fullbody_hd_face_seams_candidate.psd"
REVIEW = ROOT / "tools/vn/cubism_eye_rig_review/face_seams_psd_comparison.png"
VIEW = (570, 210, 1440, 950)
EDGE_KERNEL = np.ones((5, 5), np.uint8)
# The approved portrait predates the new eye shapes. Exclude its nearby lashes
# and old eye contours as well as the pixels of the current animated eye layers.
EYE_ZONES = ((847, 390, 1025, 492), (1064, 419, 1213, 536))
FEATURES = {f"eye_{side}_{part}" for side in ("L", "R")
            for part in ("sclera", "iris", "pupil", "highlight", "upper_lid", "lower_lid")}
FEATURES |= {"nose", "mouth_closed"}


def composite(psd):
    art = psd.composite(viewport=VIEW, force=True, ignore_preview=True, color=0, alpha=0, apply_icc=False)
    return np.array(art.convert("RGBA"))


def overlap(layer):
    x0, y0 = max(layer.left, VIEW[0]), max(layer.top, VIEW[1])
    x1, y1 = min(layer.right, VIEW[2]), min(layer.bottom, VIEW[3])
    if x0 >= x1 or y0 >= y1:
        return None
    scene = np.s_[y0 - VIEW[1]:y1 - VIEW[1], x0 - VIEW[0]:x1 - VIEW[0]]
    part = np.s_[y0 - layer.top:y1 - layer.top, x0 - layer.left:x1 - layer.left]
    return scene, part


def edge_map(layers, shape):
    edges = np.zeros(shape, dtype=bool)
    protected = np.zeros(shape, dtype=np.uint8)
    for layer, art, (scene, part) in layers:
        alpha = art[part][:, :, 3]
        if layer.name in FEATURES:
            protected[scene] |= (alpha > 0).astype(np.uint8)
            continue
        opaque = (alpha >= 245).astype(np.uint8)
        eroded = cv2.erode(opaque, EDGE_KERNEL, borderType=cv2.BORDER_CONSTANT, borderValue=0)
        expanded = cv2.dilate(opaque, EDGE_KERNEL)
        edges[scene] |= (expanded != eroded) | ((alpha > 8) & (alpha < 245))
    protected = cv2.dilate(protected, EDGE_KERNEL)
    for left, top, right, bottom in EYE_ZONES:
        protected[top - VIEW[1]:bottom - VIEW[1], left - VIEW[0]:right - VIEW[0]] = 1
    return edges & (protected == 0)


def desired_colors(before, reference):
    rgb = before[:, :, :3].astype(np.int16)
    original = reference[:, :, :3].astype(np.int16)
    delta = rgb - original
    # Retain the colour changes already painted in broad skin and shadow areas.
    encoded_delta = np.clip(delta + 128, 0, 255).astype(np.uint8)
    local = cv2.medianBlur(encoded_delta, 11).astype(np.int16) - 128
    target = np.clip(original + local, 0, 255).astype(np.uint8)
    return target, rgb - target


def repair(source, before, reference):
    layers = []
    for layer in source.descendants():
        if not layer.is_group() and layer.is_visible() and layer.opacity == 255 and (region := overlap(layer)):
            layers.append((layer, np.array(layer.topil().convert("RGBA")), region))

    edges = edge_map(layers, before.shape[:2])
    distance = cv2.distanceTransform((reference[:, :, 3] >= 251).astype(np.uint8), cv2.DIST_L2, 3)
    interior = distance >= 3
    target, difference = desired_colors(before, reference)
    alpha_gap = before[:, :, 3] < 242
    # Skin highlights often already reach the red-channel ceiling. Require
    # matching green and blue spikes, with a smaller red threshold on skin.
    red_min = np.where(reference[:, :, 0] >= 225, 1, 7)
    bright_fringe = ((difference[:, :, 1] >= 12) & (difference[:, :, 2] >= 8) &
                     (difference[:, :, 0] >= red_min))
    pending = edges & interior & (alpha_gap | bright_fringe)
    candidates = int(pending.sum())
    repaired = {}

    # Assign each affected pixel to its frontmost existing slice with coverage.
    # This keeps the repair on the ArtMesh that owns the material at neutral.
    for layer, art, (scene, part) in reversed(layers):
        if layer.name in FEATURES or layer.clipping:
            continue
        tile = art[part]
        mask = pending[scene] & (tile[:, :, 3] >= 8)
        if not mask.any():
            continue
        tile[mask, :3] = target[scene][mask]
        tile[mask, 3] = 255
        pending[scene][mask] = False
        repaired[layer.name] = Image.fromarray(art)
    return repaired, candidates, candidates - int(pending.sum())


def copy_layers(src, dst, repaired):
    for item in src:
        if item.is_group():
            new = Group.new(dst, item.name)
            copy_layers(item, new, repaired)
        else:
            art = repaired[item.name] if item.name in repaired else item.topil()
            new = PixelLayer.frompil(art, dst, item.name, item.top, item.left)
            new.clipping = item.clipping
        new.visible = item.visible
        new.opacity = item.opacity


def comparison(before, after):
    crop = (755 - VIEW[0], 262 - VIEW[1], 1265 - VIEW[0], 818 - VIEW[1])
    width, height = crop[2] - crop[0], crop[3] - crop[1]
    board = Image.new("RGBA", (width * 2 + 12, height + 42), "#2a272e")
    draw = ImageDraw.Draw(board)
    font = ImageFont.truetype("C:/Windows/Fonts/msyh.ttc", 19)
    for i, (title, pixels) in enumerate((("原分层", before), ("补缝后 · 分层稿", after))):
        x = i * (width + 12)
        draw.text((x + 10, 7), title, fill="white", font=font)
        board.alpha_composite(Image.fromarray(pixels).crop(crop), dest=(x, 37))
    board.save(REVIEW)


def main():
    source = PSDImage.open(OUTPUT)
    before = composite(source)
    reference = np.array(Image.open(PORTRAIT).convert("RGBA").resize(source.size, Image.Resampling.LANCZOS).crop(VIEW))
    repaired, candidates, applied = repair(source, before, reference)
    if not repaired:
        raise ValueError("No seam pixels found")
    result = PSDImage.new("RGBA", source.size, color=(0, 0, 0, 0))
    copy_layers(source, result, repaired)
    result.save(TARGET)
    reopened = PSDImage.open(TARGET)
    for old, new in zip(source.descendants(), reopened.descendants(), strict=True):
        assert (old.name, old.bbox, old.visible, old.opacity, old.clipping) == (
            new.name, new.bbox, new.visible, new.opacity, new.clipping), old.name
        if not old.is_group() and old.name not in repaired:
            assert old.topil().tobytes() == new.topil().tobytes(), old.name
    after = composite(reopened)
    assert np.all(after[:, :, 3] >= before[:, :, 3]), "Existing coverage regressed"
    comparison(before, after)
    covered = reference[:, :, 3] >= 251
    print(f"{applied}/{candidates} candidate pixels assigned across {len(repaired)} layers")
    print("Interior weak coverage:", int((covered & (before[:, :, 3] < 242)).sum()),
          "->", int((covered & (after[:, :, 3] < 242)).sum()))
    print(TARGET)


if __name__ == "__main__":
    main()
