"""Give Suiyue's two outer eye corners their own clean, sharper texture patches.

The original bake has pale splinters and a stair-stepped lash edge there. Some
splinters come from slivers narrower than a texel, so repainting in place cannot
reach them. Instead the front view of each corner is sampled, cleaned and written
into unused atlas space, and the triangles there are re-mapped to it. The normal
map is rewritten into the same patches for the new tangent direction.

Run Blender 5.2 in background:
  --python <this file> -- <input.fbx> <albedo.png> <normal.png>
                           <output.fbx> <output-albedo.png> <output-normal.png>
The system Python (Pillow, SciPy) cleans and writes the images.
"""

import subprocess
import sys
from pathlib import Path

import numpy as np

# Corner box by distance from the middle of the face, and height.
BOX = (.056, .081, 1.531, 1.567)
# The whole upper lid edge between the nose and the corner box.
LID = (.0215, .0585, 1.5435, 1.5675)
AREAS = {"Rtail": (-1, BOX), "Ltail": (1, BOX), "Rlid": (-1, LID), "Llid": (1, LID)}
# Lower lid line of each eye, face (x, z), from the lash tip downwards.
LOWER = {
    "R": ((-.0638, 1.5462), (-.0627, 1.5426), (-.0605, 1.5394), (-.0578, 1.5368), (-.0558, 1.5355)),
    "L": ((.0649, 1.5464), (.0638, 1.5432), (.0618, 1.5404), (.0591, 1.5381), (.0573, 1.5368)),
}
MARGIN = 8          # atlas pixels of bleed around each patch, for mip maps
FINE = 24000        # working samples per metre while cleaning
MARKER = "suiyue_eye_tail_patches"


def smooth_top(mask, mm):
    """Replace the wavy upper boundary of the dark lash band by a low-pass curve."""
    from scipy import ndimage

    height, width = mask.shape
    top = np.full(width, np.nan)
    need = max(int(.3 * mm), 2)
    for x in range(width):
        column = mask[:, x]
        rows = np.flatnonzero(column)
        if rows.size == 0:
            continue
        # First dark run that is long enough to be the band and not a hair.
        starts = rows[np.r_[True, np.diff(rows) > 1]]
        for start in starts:
            if column[start:start + need].all():
                top[x] = start
                break
    valid = ~np.isnan(top)
    if valid.sum() < 20:
        return mask
    filled = np.interp(np.arange(width), np.flatnonzero(valid), top[valid])
    smooth_curve = ndimage.gaussian_filter1d(filled, 1.4 * mm, mode="nearest")
    out = mask.copy()
    for x in np.flatnonzero(valid):
        old = int(top[x])
        new = int(round(np.clip(smooth_curve[x], old - .5 * mm, old + .5 * mm)))
        if new < old:
            out[new:old, x] = True
        elif new > old:
            end = old
            while end < height and out[end, x]:
                end += 1
            out[old:min(new, end), x] = False
    return out


def clean(colour, line):
    """Remove splinters and redraw the lash edge smoothly. RGB floats, FINE scale."""
    from scipy import ndimage

    mm = FINE / 1000
    luminance = colour @ (.299, .587, .114)

    def disc(radius):
        r = int(round(radius * mm))
        y, x = np.mgrid[-r:r + 1, -r:r + 1]
        return x * x + y * y <= r * r

    dark = luminance < .34
    pad = int(2 * mm)
    wide = np.pad(dark, pad, mode="edge")
    wide = ndimage.binary_closing(wide, disc(.55))     # swallow pale splinters
    wide = ndimage.binary_opening(wide, disc(.10))     # drop dark hairs
    # The painted upper edge of the lash wanders in lumps: redraw it as one smooth curve.
    wide = smooth_top(wide, mm)
    shape = ndimage.gaussian_filter(wide.astype(float), .36 * mm)[pad:-pad, pad:-pad]
    alpha = np.clip((shape - .5) * 3.4 + .5, 0, 1)

    # The colour behind the lash, carried in from clean skin or sclera nearby.
    away = ndimage.distance_transform_edt(~wide[pad:-pad, pad:-pad]) / mm
    sat = colour.max(axis=2) - colour.min(axis=2)
    # The thin pale rim painted around the lash is not sclera: only broad areas are.
    sclera = ndimage.binary_opening((sat < .06) & (luminance > .66), disc(.75)) & (away > .30)
    skin = (sat >= .06) & (luminance > .55) & (away > .65)
    fields, weights = [], []
    for mask in (sclera, skin):
        near = ndimage.gaussian_filter(mask.astype(float), .55 * mm)
        far = ndimage.gaussian_filter(mask.astype(float), 2.2 * mm)
        layers = [(ndimage.gaussian_filter(colour[..., c] * mask, .55 * mm)
                   + .02 * ndimage.gaussian_filter(colour[..., c] * mask, 2.2 * mm))
                  / np.maximum(near + .02 * far, 1e-9) for c in range(3)]
        fields.append(np.stack(layers, axis=-1))
        weights.append(near + .02 * far)
    # A crisp choice between sclera and skin, so the two never turn muddy.
    share = weights[0] / np.maximum(weights[0] + weights[1], 1e-9)
    share = np.clip((share - .5) * 3 + .5, 0, 1)[..., None]
    behind = fields[0] * share + fields[1] * (1 - share)

    # The lash itself: one even, softly varying black without speckles or rims.
    black = (luminance < .12).astype(float)
    spread = ndimage.gaussian_filter(black, .8 * mm)
    lashed = np.stack([ndimage.gaussian_filter(colour[..., c] * black, .8 * mm) / np.maximum(spread, 1e-9)
                       for c in range(3)], axis=-1)
    plain = np.median(colour[black > 0], axis=0) if black.any() else np.zeros(3)
    lashed = np.where((spread > .02)[..., None], lashed, plain)

    height, width = luminance.shape
    ys, xs = np.mgrid[0:height, 0:width]
    old_line = np.zeros((height, width))
    weight = np.zeros((height, width))
    # The lower lid has a thinner brown line: redraw it as one tapered stroke.
    if line is not None:
        gap = np.full((height, width), np.inf)
        along = np.zeros((height, width))
        side = np.zeros((height, width))
        lengths = np.linalg.norm(np.diff(line, axis=0), axis=1)
        done = np.concatenate(([0], np.cumsum(lengths))) / lengths.sum()
        for i, (a, b) in enumerate(zip(line[:-1], line[1:])):
            d = b - a
            t = np.clip(((xs - a[0]) * d[0] + (ys - a[1]) * d[1]) / (d @ d), 0, 1)
            here = np.hypot(xs - a[0] - t * d[0], ys - a[1] - t * d[1]) / mm
            closer = here < gap
            gap = np.where(closer, here, gap)
            along = np.where(closer, done[i] + t * (done[i + 1] - done[i]), along)
            side = np.where(closer, np.sign(d[0] * (ys - a[1]) - d[1] * (xs - a[0])), side)
        # Old broken bits of the line give way to the colour behind, then the stroke.
        old_line = (np.clip((1.0 - gap) / .35, 0, 1) * np.clip((away - .05) / .15, 0, 1)
                    * np.clip((1 - along) / .15, 0, 1))
        half = .25 - .13 * along
        weight = np.clip((half - gap) / .12 + .5, 0, 1) * np.clip((1 - along) / .30, 0, 1)
        # Outside the lower line there is only skin: the pale strip that the old painting
        # left between the line and the edge of the opening is made skin too, so a
        # half-closed lid never shows a white wedge in the outer corner.
        inner = np.sign(np.sum(side[sclera & (gap < 3.0)])) or 1.0
        outside = (side == -inner) & (gap < 2.4) & (along > .04)
        strip = (outside & (luminance > .45)).astype(float)
        strip = ndimage.gaussian_filter(strip, .12 * mm) * np.clip((2.4 - gap) / .6, 0, 1)
        behind = behind * (1 - strip[..., None]) + fields[1] * strip[..., None]
        behind = behind * (1 - weight[..., None]) + np.array((.27, .18, .16)) * weight[..., None]
        old_line = np.maximum(old_line, strip)
    redrawn = behind * (1 - alpha[..., None]) + lashed * alpha[..., None]

    # Redraw only near the lash; leave the rest of the painting alone.
    edge = np.maximum.reduce((np.clip((1.7 - away) / .55, 0, 1), old_line, weight))
    border = np.minimum(np.minimum(xs, width - 1 - xs), np.minimum(ys, height - 1 - ys)) / mm
    edge *= np.clip((border - 1.0) / 2.0, 0, 1)
    # Broad mid-grey areas are the iris: never repaint those.
    iris = ndimage.binary_opening((luminance > .16) & (luminance < .66) & (sat < .09), disc(.55))
    iris = ndimage.binary_dilation(iris, disc(.12))
    edge *= 1 - ndimage.gaussian_filter(iris.astype(float), .08 * mm)
    return colour * (1 - edge[..., None]) + redrawn * edge[..., None]


def paint(work):
    """System-Python half: clean the sampled corners and write both textures."""
    from PIL import Image

    data = np.load(work, allow_pickle=True).item()
    albedo = Image.open(data["albedo"]).convert("RGB")
    normal = Image.open(data["normal"]).convert("RGBA")
    for patch in data["patches"]:
        fine = clean(patch["colour"], patch["line"])
        left, top, width, height = patch["rect"]
        # Sample the cleaned front view at each patch pixel (4x supersampled).
        rows, columns = patch["rows"], patch["columns"]
        from scipy import ndimage
        blurred = np.stack([ndimage.gaussian_filter(fine[..., c], 1.2) for c in range(3)], axis=-1)
        pixels = np.stack([ndimage.map_coordinates(blurred[..., c], [rows, columns], order=1, mode="nearest")
                           for c in range(3)], axis=-1).mean(axis=2)
        albedo.paste(Image.fromarray(np.clip(pixels * 255 + .5, 0, 255).astype(np.uint8)), (left, top))
        tile = np.dstack([patch["normals"], np.full((height, width), 255, np.uint8)])
        normal.paste(Image.fromarray(tile, "RGBA"), (left, top))
    albedo.save(data["out_albedo"])
    normal.save(data["out_normal"])


def free_rect(used, width, height):
    total = np.zeros((used.shape[0] + 1, used.shape[1] + 1), np.int64)
    total[1:, 1:] = used.cumsum(0).cumsum(1)
    sums = total[height:, width:] - total[:-height, width:] - total[height:, :-width] + total[:-height, :-width]
    ys, xs = np.nonzero(sums == 0)
    return (int(xs[0]), int(ys[0])) if len(xs) else None


def main(source, albedo, normal, output, out_albedo, out_normal):
    import bpy
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=source, use_anim=False)
    objects = list(bpy.context.scene.objects)
    body = next(o for o in objects if o.name == "Suiyue_Body")
    if body.get(MARKER):
        raise ValueError("Eye tail patches already present")
    for obj in objects:
        if obj.type == "MESH" and obj.data.shape_keys:
            for key in obj.data.shape_keys.key_blocks[1:]:
                key.value = 0
    mesh = body.data
    matrix = body.matrix_world
    turn = np.array(matrix.to_3x3())

    def load(path):
        image = bpy.data.images.load(path)
        image.colorspace_settings.name = "Non-Color"
        w, h = image.size
        pixels = np.empty(w * h * 4, dtype=np.float32)
        image.pixels.foreach_get(pixels)
        return pixels.reshape(h, w, 4)

    colour_map, normal_map = load(albedo), load(normal)
    size = colour_map.shape[0]

    def bilinear(image, uv):
        h, w = image.shape[:2]
        x, y = uv[0] % 1 * w - .5, uv[1] % 1 * h - .5
        ix, iy = int(np.floor(x)), int(np.floor(y))
        fx, fy = x - ix, y - iy
        a, b = image[iy % h, ix % w, :3], image[iy % h, (ix + 1) % w, :3]
        c, d = image[(iy + 1) % h, ix % w, :3], image[(iy + 1) % h, (ix + 1) % w, :3]
        return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy

    mesh.calc_loop_triangles()
    positions = np.array([matrix @ v.co for v in mesh.vertices])
    triangles = [(tuple(t.vertices), tuple(t.loops)) for t in mesh.loop_triangles]
    uv_layer = mesh.uv_layers.active
    old_uv = np.array([d.uv for d in uv_layer.data])

    def tangent_frames():
        mesh.calc_tangents(uvmap=uv_layer.name)
        frames = np.array([(l.tangent, l.bitangent, l.normal) for l in mesh.loops]) @ turn.T
        frames /= np.maximum(np.linalg.norm(frames, axis=2, keepdims=True), 1e-9)
        mesh.free_tangents()
        return frames

    old_frames = tangent_frames()
    surface = BVHTree.FromPolygons(positions.tolist(), [list(v) for v, _ in triangles])

    # Atlas space no triangle touches, keeping clear of small painted swatches.
    used = np.zeros((size, size), bool)
    for _, loops in triangles:
        corners = old_uv[list(loops)] % 1 * size
        low, high = corners.min(axis=0), corners.max(axis=0)
        grow = 28 if (high - low).max() < .5 else 2
        used[max(int(low[1]) - grow, 0):int(high[1]) + grow + 1,
             max(int(low[0]) - grow, 0):int(high[0]) + grow + 1] = True
    coarse = used[:size // 4 * 4, :size // 4 * 4].reshape(size // 4, 4, size // 4, 4).any(axis=(1, 3))

    patches = []
    chosen = {}
    for key, (sign, (x0, x1, z0, z1)) in AREAS.items():
        aspect = (x1 - x0) / (z1 - z0)
        place = None
        # Turned by a quarter so the tall box fits the wide gaps.
        for narrow in range(70, 20, -1):
            tall = int(round(narrow / aspect))
            found = free_rect(coarse, tall, narrow)
            if found:
                place = (found[0] * 4, found[1] * 4, tall * 4, narrow * 4)
                coarse[found[1]:found[1] + narrow, found[0]:found[0] + tall] = True
                break
        if place is None:
            raise ValueError("No room in the atlas")
        chosen[key] = (sign, place)
        print(f"TAIL {key} patch {place[2]}x{place[3]} px, {(place[2] - 2 * MARGIN) / (z1 - z0) / 1000:.1f} px/mm")

    # Which polygons move to a patch: front-facing, wholly inside the box.
    members = {side: [] for side in chosen}
    for polygon in mesh.polygons:
        points = positions[list(polygon.vertices)]
        # Flat-coloured parts (the hidden closing lash) keep their single swatch.
        if np.ptp(old_uv[list(polygon.loop_indices)], axis=0).max() < 1e-7:
            continue
        for side, (sign, _) in chosen.items():
            x0, x1, z0, z1 = AREAS[side][1]
            d = points[:, 0] * sign
            if (d.min() > x0 and d.max() < x1 and points[:, 2].min() > z0 and points[:, 2].max() < z1
                    and points[:, 1].max() < -.019):
                members[side].append(polygon.index)
                break       # the corner patches come first

    for side, (sign, (px, py, pw, ph)) in chosen.items():
        x0, x1, z0, z1 = AREAS[side][1]
        left, right = (x0, x1) if sign > 0 else (-x1, -x0)
        # Front view of the corner, sampled from the nearest surface.
        width, height = int(round((right - left) * FINE)), int(round((z1 - z0) * FINE))
        colour = np.zeros((height, width, 3))
        for row in range(height):
            z = z1 - (row + .5) / FINE
            for column in range(width):
                x = left + (column + .5) / FINE
                location, _, index, _ = surface.ray_cast(Vector((x, -1., z)), Vector((0, 1, 0)))
                if location is None:
                    continue
                vertices, loops = triangles[index]
                weights = barycentric(np.array(location), positions[list(vertices)])
                colour[row, column] = bilinear(colour_map, weights @ old_uv[list(loops)])

        # Patch layout: atlas u runs up the face, atlas v runs towards image left.
        du, dv = (pw - 2 * MARGIN) / (z1 - z0), (ph - 2 * MARGIN) / (right - left)
        for index in members[side]:
            polygon = mesh.polygons[index]
            for loop, vertex in zip(polygon.loop_indices, polygon.vertices):
                p = positions[vertex]
                uv_layer.data[loop].uv = ((px + MARGIN + (p[2] - z0) * du) / size,
                                          (py + MARGIN + (right - p[0]) * dv) / size)

        # Pixel grid of the tile (top row first), 4 sub-samples each, as face x/z.
        offsets = np.array(((.25, .25), (.75, .25), (.25, .75), (.75, .75)))
        columns_px = np.arange(pw)[None, :, None] + offsets[None, None, :, 0]
        rows_up = (ph - 1 - np.arange(ph))[:, None, None] + offsets[None, None, :, 1]
        z = z0 + (columns_px - MARGIN) / du
        x = right - (rows_up - MARGIN) / dv
        z, x = np.broadcast_to(z, (ph, pw, 4)), np.broadcast_to(x, (ph, pw, 4))
        line = (np.array([((x - left) * FINE, (z1 - z) * FINE) for x, z in LOWER[side[0]]])
                if side.endswith("tail") else None)
        patches.append({"side": side, "line": line, "colour": colour, "rect": (px, size - py - ph, pw, ph),
                        "columns": (x - left) * FINE - .5, "rows": (z1 - z) * FINE - .5,
                        "centre_x": x.mean(axis=2), "centre_z": z.mean(axis=2)})

    mesh.update()
    new_frames = tangent_frames()
    for patch in patches:
        height, width = patch["centre_x"].shape
        tile = np.zeros((height, width, 3), np.uint8)
        sign = chosen[patch["side"]][0]
        inside = set(members[patch["side"]])
        poly_of = [t.polygon_index for t in mesh.loop_triangles]
        for row in range(height):
            for column in range(width):
                x, z = patch["centre_x"][row, column], patch["centre_z"][row, column]
                location, _, index, _ = surface.ray_cast(Vector((x, -1., z)), Vector((0, 1, 0)))
                value = np.array((0., 0., 1.))
                if location is not None:
                    vertices, loops = triangles[index]
                    weights = barycentric(np.array(location), positions[list(vertices)])
                    stored = bilinear(normal_map, weights @ old_uv[list(loops)]) * 2 - 1
                    old = np.tensordot(weights, old_frames[list(loops)], 1)
                    world = stored @ old
                    if poly_of[index] in inside:
                        new = np.tensordot(weights, new_frames[list(loops)], 1)
                    else:       # bleed pixels: use the planar patch directions
                        n = old[2] / np.linalg.norm(old[2])
                        t = np.array((0., 0., 1.)) - n * n[2]
                        t /= np.linalg.norm(t)
                        new = np.array((t, np.cross(n, t), n))
                    new = new / np.linalg.norm(new, axis=1, keepdims=True)
                    value = new @ world
                    value /= max(np.linalg.norm(value), 1e-9)
                tile[row, column] = np.clip((value * .5 + .5) * 255 + .5, 0, 255)
        patch["normals"] = tile
        del patch["centre_x"], patch["centre_z"]

    work = str(Path(out_albedo).with_suffix(".tails.npy"))
    np.save(work, {"albedo": albedo, "normal": normal, "out_albedo": out_albedo,
                   "out_normal": out_normal, "patches": patches}, allow_pickle=True)
    subprocess.run(["python", str(Path(__file__).resolve()), "--paint", work], check=True)
    print("TAIL polygons", {side: len(v) for side, v in members.items()})

    body[MARKER] = True
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        obj.select_set(True)
    # Same settings as prepare_suiyue_meshy.export.
    bpy.ops.export_scene.fbx(
        filepath=output, use_selection=True, object_types={"ARMATURE", "MESH"},
        use_mesh_modifiers=False, mesh_smooth_type="FACE", use_tspace=True,
        add_leaf_bones=False, bake_anim=False, path_mode="STRIP",
    )


def barycentric(point, corners):
    a, b, c = corners
    v0, v1, v2 = b - a, c - a, point - a
    d00, d01, d11, d20, d21 = v0 @ v0, v0 @ v1, v1 @ v1, v2 @ v0, v2 @ v1
    denom = d00 * d11 - d01 * d01
    if abs(denom) < 1e-30:
        return np.array((1., 0., 0.))
    v = (d11 * d20 - d01 * d21) / denom
    w = (d00 * d21 - d01 * d20) / denom
    return np.array((1 - v - w, v, w))


if __name__ == "__main__":
    if "--paint" in sys.argv:
        paint(sys.argv[sys.argv.index("--paint") + 1])
    else:
        main(*sys.argv[sys.argv.index("--") + 1:])
