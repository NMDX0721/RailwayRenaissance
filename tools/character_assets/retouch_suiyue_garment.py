"""Retouch seams, facial features, and fingers on the native Suiyue albedo."""

import sys

import cv2
import numpy as np


def bake_front_details(shape, uv_pixels, xyz):
    height, width = shape
    erase = np.zeros(shape, dtype=np.float32)
    ink = np.zeros(shape, dtype=np.float32)
    inner_lid = np.zeros(shape, dtype=np.float32)
    lip = np.zeros(shape, dtype=np.float32)
    nose_shadow = np.zeros(shape, dtype=np.float32)
    nose_light = np.zeros(shape, dtype=np.float32)

    def smooth(low, high, value):
        t = np.clip((value - low) / (high - low), 0, 1)
        return t * t * (3 - 2 * t)

    for tri, world in zip(uv_pixels, xyz):
        if world[:, 2].max() < 1.469 or world[:, 2].min() > 1.599 or world[:, 1].min() > -.021:
            continue
        x0, y0 = np.maximum(np.floor(tri.min(axis=0)).astype(int), 0)
        x1, y1 = np.minimum(np.ceil(tri.max(axis=0)).astype(int), (width - 1, height - 1))
        if x1 < x0 or y1 < y0:
            continue
        a, b, c = tri
        ab, ac = b - a, c - a
        determinant = ab[0] * ac[1] - ab[1] * ac[0]
        if abs(determinant) < .0001:
            continue
        yy, xx = np.mgrid[y0:y1 + 1, x0:x1 + 1].astype(np.float32)
        u = ((xx - a[0]) * ac[1] - (yy - a[1]) * ac[0]) / determinant
        v = (ab[0] * (yy - a[1]) - ab[1] * (xx - a[0])) / determinant
        covered = (u >= -.002) & (v >= -.002) & (u + v <= 1.002)
        if not covered.any():
            continue
        x, y, z = world[0, :, None] + (world[1] - world[0])[:, None] * u[covered] + (world[2] - world[0])[:, None] * v[covered]
        x = abs(x)
        front = 1 - smooth(-.035, -.022, y)
        t = np.clip((x - .019) / .055, 0, 1)
        center = 1.575 + .0083 * np.sin(np.pi * t) + .002 * t
        radius = .00165 * (1.1 - .50 * t)
        span = smooth(.018, .025, x) * (1 - smooth(.065, .074, x))
        stroke = front * span * (1 - smooth(.53 * radius, 1.38 * radius, abs(z - center)))
        old = (front * smooth(.013, .019, x) * (1 - smooth(.074, .085, x))
               * smooth(1.566, 1.571, z) * (1 - smooth(1.587, 1.595, z)))
        lid_dots = (front * smooth(.015, .021, x) * (1 - smooth(.034, .042, x))
                    * smooth(1.555, 1.560, z) * (1 - smooth(1.573, 1.580, z)))
        lip_z = 1.486 + .0028 * smooth(.005, .022, x)
        mouth = front * (1 - smooth(.017, .025, x))
        mouth *= .72 * np.exp(-((z - lip_z) / .0014) ** 2) + .29 * np.exp(-((z - lip_z - .0013) / .0039) ** 2)
        under_tip = np.exp(-((x - .0077) / .0048) ** 2 - ((z - 1.5075) / .0028) ** 2)
        nose_side = np.exp(-((x - .0108) / .0046) ** 2 - ((z - 1.515) / .008) ** 2)
        nose_tip = np.exp(-(x / .0069) ** 2 - ((z - 1.518) / .0062) ** 2)
        rows, cols = yy[covered].astype(int), xx[covered].astype(int)
        for mask, value in ((ink, stroke), (erase, old), (inner_lid, lid_dots), (lip, mouth),
                            (nose_shadow, front * (.54 * under_tip + .29 * nose_side)), (nose_light, front * nose_tip)):
            mask[rows, cols] = np.maximum(mask[rows, cols], value)
    return tuple(cv2.GaussianBlur(mask, (5, 5), .85) for mask in
                 (erase, ink, inner_lid, lip, nose_shadow, nose_light))


def retouch(source, uv_file, destination):
    image = cv2.imread(source, cv2.IMREAD_UNCHANGED)
    if image is None or image.shape[:2] != (4096, 4096):
        raise ValueError("Expected the source 4096×4096 Suiyue albedo")
    height, width = image.shape[:2]
    def atlas_pixels(uv):
        return np.rint((uv * [1, -1] + [0, 1]) * [width - 1, height - 1]).astype(np.int32)

    with np.load(uv_file) as uv:
        xy = atlas_pixels(uv["garment"])
        face_triangles = atlas_pixels(uv["face"])
        face_strength = uv["face_strength"]
        face_uv = (uv["face"] * [1, -1] + [0, 1]) * [width - 1, height - 1]
        face_xyz = uv["face_xyz"]
        hand_triangles = atlas_pixels(uv["hands"]) if "hands" in uv else ()
    region = np.zeros((height, width), dtype=np.uint8)
    for triangle in xy:
        cv2.fillConvexPoly(region, triangle, 1)

    b, g, r = cv2.split(image[:, :, :3])
    lightness = cv2.cvtColor(image[:, :, :3], cv2.COLOR_BGR2GRAY)
    warmth = cv2.subtract(r, b)
    neutral_cloth = ((region != 0) & (lightness > 151) & (warmth < 25) &
                     (cv2.subtract(r, g) < 17)).astype(np.float32)
    nearby = cv2.GaussianBlur(neutral_cloth, (35, 35), 7)
    strength = np.clip((nearby - .07) * 4.1, 0, 1)
    strength *= np.clip((191. - lightness) / 47., 0, 1)
    strength *= region
    distance = cv2.distanceTransform((neutral_cloth == 0).astype(np.uint8), cv2.DIST_L2, 3)
    cloth_luma = cv2.GaussianBlur(neutral_cloth * lightness, (35, 35), 7) / np.maximum(nearby, .001)
    # Remove the narrow baked outline beside an intact pale seam. Reject
    # warm full-brightness skin pixels and preserve the light stitch pattern.
    border = np.clip((15. - distance) / 12., 0, 1)
    border *= np.clip((cloth_luma - lightness - 10.) / 21., 0, 1)
    border *= region * (nearby > .035)
    strength = np.maximum(strength, border)
    # Colors come from nearby cloth on the same atlas so the seams retain
    # the fabric hue instead of becoming a painted white outline.
    for channel, color in enumerate((b, g, r)):
        weighted = cv2.GaussianBlur(neutral_cloth * color, (35, 35), 7)
        fabric = weighted / np.maximum(nearby, .001)
        correction = np.maximum(fabric - color - 4., 0) * strength
        image[:, :, channel] = np.rint(color + correction).clip(0, 255).astype(np.uint8)

    def bake_face_mask(channel):
        mask = np.zeros((height, width), dtype=np.float32)
        values = face_strength[:, channel]
        for ix in np.argsort(values):
            cv2.fillConvexPoly(mask, face_triangles[ix], float(values[ix]))
        return cv2.GaussianBlur(mask, (7, 7), 1.5)

    cavity, rim = bake_face_mask(0), bake_face_mask(1)
    for channel, tint in enumerate((.28, .30, .23)):
        value = image[:, :, channel] * (1 - tint * cavity + .085 * rim)
        image[:, :, channel] = np.rint(value).clip(0, 255).astype(np.uint8)

    if len(hand_triangles):
        hand_region = np.zeros((height, width), dtype=np.uint8)
        for triangle in hand_triangles:
            cv2.fillConvexPoly(hand_region, triangle, 1)
        skin_seed = ((hand_region != 0) & (lightness > 153)).astype(np.float32)
        hand_support = cv2.GaussianBlur(skin_seed, (37, 37), 7)
        islands = cv2.GaussianBlur(hand_region.astype(np.float32), (37, 37), 7)
        close_skin = (hand_support > .075) & (hand_support > .37 * islands)
        nearby_luma = cv2.GaussianBlur(skin_seed * lightness, (37, 37), 7) / np.maximum(hand_support, .001)
        dark_dots = ((hand_region != 0) & (lightness < 145) & (nearby_luma - lightness > 28) & close_skin).astype(np.uint8)
        _, labels, stats, _ = cv2.connectedComponentsWithStats(dark_dots)
        small = (stats[:, cv2.CC_STAT_AREA] < 900)
        small[0] = False
        blemish = cv2.dilate(small[labels].astype(np.uint8), np.ones((9, 9), np.uint8)) & hand_region
        if blemish.any():
            repaired = cv2.inpaint(image[:, :, :3], blemish, 5, cv2.INPAINT_TELEA)
            seed = blemish & close_skin
            for channel in range(3):
                skin_mean = cv2.GaussianBlur(skin_seed * image[:, :, channel], (37, 37), 7) / np.maximum(hand_support, .001)
                repaired[:, :, channel][seed != 0] = (.34 * repaired[:, :, channel] + .66 * skin_mean).round().clip(0, 255)[seed != 0]
            image[:, :, :3] = repaired
        print(f"Cleaned {np.count_nonzero(blemish):,} pixels around small baked marks on the hands")

    eyelid = bake_face_mask(2)
    brow_erase, brow_ink, inner_lid, lip, nose_shadow, nose_light = bake_front_details(
        (height, width), face_uv, face_xyz)
    brow_ink = np.clip(brow_ink * 1.09, 0, .94)
    skin = ((lightness > 153) & (warmth > 17) & (r > 167)).astype(np.float32)
    skin_support = cv2.GaussianBlur(skin, (41, 41), 8)
    # Low-contrast brown dots on the generated eyelid stretch into streaks
    # at closure. Keep the near-black lashes and match the neighboring skin.
    preserve_lash = np.clip((lightness.astype(np.float32) - 51.) / 27., 0, 1)
    mix = np.maximum(np.clip(1.47 * eyelid, 0, 1) * preserve_lash,
                     np.clip(1.49 * brow_erase, 0, 1))
    mix = np.maximum(mix, np.clip(1.61 * inner_lid, 0, 1))
    mix *= np.clip(3.1 * skin_support, 0, 1)
    brow_color_bgr = (46., 50., 68.)
    lip_color_bgr = (107., 127., 179.)
    shadow_color_bgr = (136., 151., 187.)
    for channel, color in enumerate((b, g, r)):
        target = cv2.GaussianBlur(skin * color, (41, 41), 8) / np.maximum(skin_support, .001)
        texels = image[:, :, channel]
        restored = texels + mix * (target - texels)
        value = restored + brow_ink * (brow_color_bgr[channel] - restored)
        value += np.clip(lip, 0, 1) * .69 * (lip_color_bgr[channel] - value)
        value += nose_shadow * .58 * (shadow_color_bgr[channel] - value)
        value += nose_light * (11. if channel != 2 else 8.)
        image[:, :, channel] = np.rint(value).clip(0, 255).astype(np.uint8)

    if not cv2.imwrite(destination, image):
        raise OSError(f"Could not save {destination}")
    print(f"Retouched {np.count_nonzero(strength > .05):,} candidate fabric-edge pixels")
    print(f"Shaded {np.count_nonzero(cavity > .05):,} ear UV pixels")


if __name__ == "__main__":
    retouch(*sys.argv[1:])
