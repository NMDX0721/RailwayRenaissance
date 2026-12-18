"""Give Suiyue's eyes their own texture and redraw both irises on it, crisp.

The body atlas has no room left for a sharp iris (free squares are ~4 px/mm), so the
eyeball part that shows through the lid openings moves to a second material slot with
its own 1024 x 512 texture (about 13 px/mm). The iris is then drawn over the sampled
front view: dark ring, graded grey-blue iris, pupil, two highlights, pale crescent.

Run Blender 5.2 in background:
  --python <this file> -- <in.fbx> <albedo.png> <out.fbx> <out-eye-albedo.png>
The system Python (numpy, scipy, Pillow) paints the texture.
"""

import subprocess
import sys
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))

MARKER = "suiyue_eye_texture"
FINE = 24000            # samples per metre while painting
TEX_W, TEX_H = 1024, 512
MARGIN = .0015          # metres of bleed around each opening
SLOT_NAME = "Suiyue_Eye"

SCLERA_TOP = np.array((.72, .75, .81))
SCLERA_LOW = np.array((.89, .90, .92))
LASH = np.array((.045, .042, .048))
RING = np.array((.070, .078, .092))
PUPIL = np.array((.030, .036, .050))
CREAM = np.array((.995, .985, .955))
TOP = np.array((.115, .150, .190))
MID = np.array((.250, .330, .400))
LOW = np.array((.430, .530, .590))
CRESCENT_LOW = np.array((.760, .835, .860))
CRESCENT_HIGH = np.array((.560, .670, .730))


def smooth(t):
    t = np.clip(t, 0, 1)
    return t * t * (3 - 2 * t)


def fit_circle(points):
    a = np.c_[2 * points[:, 0], 2 * points[:, 1], np.ones(len(points))]
    b = (points ** 2).sum(axis=1)
    cx, cz, c = np.linalg.lstsq(a, b, rcond=None)[0]
    return cx, cz, float(np.sqrt(c + cx * cx + cz * cz))


def measure(colour, opening, left, z1, guess_x):
    """Centre and radius (metres) of the old dark ring, from where it meets the white."""
    luminance = colour @ (.299, .587, .114)
    sat = colour.max(axis=2) - colour.min(axis=2)
    white = (luminance > .62) & (sat < .08) & opening
    width = luminance.shape[1]
    gx = (guess_x - left) * FINE
    points = []
    for row in range(int((z1 - 1.5455) * FINE), int((z1 - 1.5395) * FINE)):
        for direction in (-1, 1):
            column = int(gx + direction * 17 * FINE / 1000)
            while 0 <= column < width and not white[row, column]:
                column -= direction                      # step inwards to the white
                if abs(column - gx) > 17 * FINE / 1000:
                    break
            seen = False
            while 0 <= column < width and abs(column - gx) > 2 * FINE / 1000:
                if white[row, column]:
                    seen = True
                elif seen and luminance[row, column] < .3:
                    points.append((left + (column + .5) / FINE, z1 - (row + .5) / FINE))
                    break
                column -= direction
    points = np.array(points)
    if len(points) < 20:
        raise ValueError("Iris ring not found")
    for _ in range(4):
        cx, cz, radius = fit_circle(points)
        error = np.abs(np.hypot(points[:, 0] - cx, points[:, 1] - cz) - radius)
        points = points[error < max(np.percentile(error, 85), 2e-4)]
    return fit_circle(points)


def draw(colour, opening, left, z1, cx, cz, radius, stage=None, bg=None):
    """Draw the iris over the visible eye. colour: H x W x 3 floats at FINE.

    stage="base": return the eye without iris (disc filled with sclera) so the iris can be moved at runtime.
    bg=0|1: draw only the iris/ring/highlights over a flat black or white background (alpha recovered from both).
    """
    mm = FINE / 1000
    height, width = opening.shape
    xs = left + (np.arange(width)[None, :] + .5) / FINE
    zs = z1 - (np.arange(height)[:, None] + .5) / FINE
    dx = np.broadcast_to((xs - cx) * 1000, (height, width))     # mm, to the right of the picture
    dz = np.broadcast_to((zs - cz) * 1000, (height, width))
    aa = 1.0 / mm
    R = radius * 1000
    inside = opening.astype(float)

    def edge(distance, soften=1.0):
        return np.clip(.5 - distance / (aa * soften), 0, 1)

    def over(result, alpha, tone):
        a = (alpha * inside)[..., None]
        return result * (1 - a) + tone * a

    # Clean sclera: replace the old grey/blurred white with a flat, softly shaded white.
    lum = colour @ (.299, .587, .114)
    sat = colour.max(axis=2) - colour.min(axis=2)
    pale = smooth((lum - .5) / .12) * (1 - smooth((sat - .05) / .03))
    top = np.clip((z1 - zs) * 1000 / 7.0, 0, 1)                       # 0 at the lid, 1 lower down
    sclera = (SCLERA_TOP + (SCLERA_LOW - SCLERA_TOP) * smooth(top)[..., None])
    from scipy.ndimage import distance_transform_edt
    skin_px = (~opening) & (lum > .5) & (sat > .08)
    skin = np.median(colour[skin_px], axis=0) if skin_px.sum() > 100 else np.array((.80, .70, .66))
    edge_d = distance_transform_edt(opening) / mm                        # mm from the lid edge
    near_lid = 1 - smooth(edge_d / 3.0)                                  # skin-toned rim so a peek-through reads as lid
    sclera = sclera * (1 - near_lid[..., None]) + skin * near_lid[..., None]
    keep = (1 - pale * inside)[..., None]
    colour = colour * keep + sclera * (1 - keep)

    # Clean lash band: re-threshold the ragged dark mass into a smooth, crisp edge.
    from scipy.ndimage import gaussian_filter
    away = (np.hypot(dx, dz) > R + .9) | (dz > R * .80)        # the upper lash tucks over the top of the iris
    dark = ((lum < .30) & away).astype(float)
    smooth_dark = gaussian_filter(dark, 7)                              # ~0.3 mm
    alpha = smooth((smooth_dark - .5) / .12 + .5) * away
    weight = 1 - dark
    base = np.stack([gaussian_filter(colour[..., c] * weight, 10) for c in range(3)], axis=-1)         / np.maximum(gaussian_filter(weight, 10), 1e-3)[..., None]
    base = np.where(dark[..., None] > .5, base, colour)
    colour = base * (1 - alpha[..., None]) + LASH * alpha[..., None]

    if stage == "base":
        # Fill the old iris area with sclera so a moved iris never reveals the old drawing.
        disc = smooth(1 - (np.hypot(dx, dz) - (R + 1.9)) / (aa * 1.2)) * inside
        sc = SCLERA_TOP + (SCLERA_LOW - SCLERA_TOP) * smooth(np.clip((z1 - zs) * 1000 / 7.0, 0, 1))[..., None]
        sc = sc * (1 - near_lid[..., None]) + skin * near_lid[..., None]
        disc = disc * (1 - alpha)                                   # keep the lash that overlaps the iris top
        return colour * (1 - disc[..., None]) + sc * disc[..., None]
    if bg is not None:
        colour = np.full_like(colour, float(bg))

    # Dark ring: a hair larger than the old one so none of it peeks out.
    result = over(colour, edge(np.hypot(dx, dz) - (R + .25)), RING)

    # Iris body: a tall ellipse nested in the ring.
    oz, rx, ry = -.6, R * .88, R * .95
    e = np.hypot(dx / rx, (dz - oz) / ry)
    body = edge((e - 1) * min(rx, ry))
    t = np.clip((oz + ry - dz) / (2 * ry), 0, 1)          # 0 at the top, 1 at the bottom
    tone = np.where((t < .38)[..., None], TOP + (MID - TOP) * smooth(t / .38)[..., None],
                    MID + (LOW - MID) * smooth((t - .38) / .62)[..., None])
    tone = tone * (1 - .42 * smooth((e - .70) / .30))[..., None]      # darker at the rim
    tone = tone * (1 - .40 * smooth((dz - 1.0) / 8.0))[..., None]     # shade under the upper lid
    result = over(result, body, tone)

    # Pale crescent along the bottom, with a crisp upper edge.
    p2 = np.hypot(dx / (rx * .80), (dz - (oz + 1.7)) / (ry * .74))
    crescent = body * smooth((p2 - 1) * min(rx, ry) / (aa * 14) + .5) * (e < .93) * smooth((oz - 1.0 - dz) / 4.5 + .15)
    low = np.clip((oz - dz) / ry, 0, 1)
    light = CRESCENT_HIGH + (CRESCENT_LOW - CRESCENT_HIGH) * smooth((low - .15) / .7)[..., None]
    light = light
    result = over(result, crescent, light)

    # Irregular radial fibres: uneven length, width, strength; stronger low down.
    rng = np.random.default_rng(7 + int(cx * 1e5) % 3)
    theta = np.arctan2(dz - oz, dx)
    streaks = np.zeros_like(e)
    for _ in range(64):
        t0 = rng.uniform(-np.pi, np.pi)
        down = np.clip(-np.sin(t0), 0, 1)                       # 1 when pointing down
        w = rng.uniform(.012, .04)
        r0 = rng.uniform(.38, .62)
        r1 = min(r0 + rng.uniform(.18, .5), .97)
        strength = rng.uniform(.10, .38) * (.35 + .65 * down)
        dth = np.angle(np.exp(1j * (theta - t0)))
        along = smooth((e - r0) / .08) * (1 - smooth((e - r1) / .08))
        streaks = np.maximum(streaks, strength * np.exp(-(dth / w) ** 2) * along)
    pale = np.array((.80, .90, .95))
    result = over(result, body * streaks * (e < .94), pale)
    # Soft halo around the pupil.
    halo = np.exp(-(np.hypot((dx - .2) / (R * .31), (dz - (oz + 1.4)) / (R * .42)) - 1) ** 2 / .05) * .22
    result = over(result, body * halo, MID * 1.35)

    # Pupil, a taller ellipse sitting a little high.
    pe = np.hypot((dx - .2) / (R * .31), (dz - (oz + 1.4)) / (R * .42))
    result = over(result, edge((pe - 1) * R * .31), PUPIL)

    # Big highlight upper right of the pupil, small round one lower left.
    h1 = np.hypot((dx - 2.6) / 1.9, (dz - 3.9) / 1.15)
    result = over(result, edge((h1 - 1) * 1.15), CREAM)
    result = over(result, edge(np.hypot(dx + 3.6, dz + 3.4) - .8) * .9, CREAM)
    return result


def paint(work):
    """System-Python half: draw the irises and write the eye texture."""
    from PIL import Image, ImageDraw

    data = np.load(work, allow_pickle=True).item()
    sheet = Image.new("RGB", (TEX_W, TEX_H), (236, 236, 238))
    for patch in data["patches"]:
        colour, left, z1 = patch["colour"], patch["left"], patch["z1"]
        height, width = colour.shape[:2]
        mask = Image.new("L", (width, height), 0)
        ImageDraw.Draw(mask).polygon([((x - left) * FINE, (z1 - z) * FINE) for x, z in patch["opening"]], fill=255)
        opening = np.array(mask) > 127
        cx, cz, radius = measure(colour, opening, left, z1, patch["guess_x"])
        print(f"IRIS {patch['side']} centre {cx * 1000:.2f} {cz * 1000:.2f} radius {radius * 1000:.2f} mm")
        fine = draw(colour, opening, left, z1, cx, cz, radius)
        image = Image.fromarray(np.clip(fine * 255 + .5, 0, 255).astype(np.uint8))
        image.save(str(Path(data["out"]).with_name(f"iris_fine_{patch['side']}.png")))
        tw, th = patch["tile"]
        sheet.paste(image.resize((tw, th), Image.LANCZOS), patch["origin"])
    sheet.save(data["out"])


def inside_polygon(points, polygon):
    """Even-odd test, points: N x 2, polygon: M x 2."""
    x, z = points[:, 0], points[:, 1]
    inside = np.zeros(len(points), bool)
    px, pz = polygon[:, 0], polygon[:, 1]
    j = len(polygon) - 1
    for i in range(len(polygon)):
        crosses = (pz[i] > z) != (pz[j] > z)
        with np.errstate(divide="ignore", invalid="ignore"):
            at = (px[j] - px[i]) * (z - pz[i]) / (pz[j] - pz[i]) + px[i]
        inside ^= crosses & (x < at)
        j = i
    return inside


def main(source, albedo, output, out_eye):
    import bpy
    from mathutils import Vector
    from mathutils.bvhtree import BVHTree

    from cut_suiyue_eyes import outline
    from retouch_suiyue_eye_tails import barycentric

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=source, use_anim=False)
    objects = list(bpy.context.scene.objects)
    body = next(o for o in objects if o.name == "Suiyue_Body")
    if body.get(MARKER):
        raise ValueError("Eye texture already present")
    for obj in objects:
        if obj.type == "MESH" and obj.data.shape_keys:
            for key in obj.data.shape_keys.key_blocks[1:]:
                key.value = 0
    mesh = body.data
    matrix = body.matrix_world

    image = bpy.data.images.load(albedo)
    image.colorspace_settings.name = "Non-Color"
    w, h = image.size
    pixels = np.empty(w * h * 4, dtype=np.float32)
    image.pixels.foreach_get(pixels)
    pixels = pixels.reshape(h, w, 4)

    def bilinear(uv):
        x, y = uv[0] % 1 * w - .5, uv[1] % 1 * h - .5
        ix, iy = int(np.floor(x)), int(np.floor(y))
        fx, fy = x - ix, y - iy
        a, b = pixels[iy % h, ix % w, :3], pixels[iy % h, (ix + 1) % w, :3]
        c, d = pixels[(iy + 1) % h, ix % w, :3], pixels[(iy + 1) % h, (ix + 1) % w, :3]
        return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy

    mesh.calc_loop_triangles()
    positions = np.array([matrix @ v.co for v in mesh.vertices])
    triangles = [(tuple(t.vertices), tuple(t.loops), t.polygon_index) for t in mesh.loop_triangles]
    uv_layer = mesh.uv_layers.active
    old_uv = np.array([d.uv for d in uv_layer.data])
    surface = BVHTree.FromPolygons(positions.tolist(), [list(v) for v, _, _ in triangles])

    flat = {p.index for p in mesh.polygons if np.ptp(old_uv[list(p.loop_indices)], axis=0).max() < 1e-7}
    patches, eye_polygons, tiles = [], {}, {}
    for number, (side, sign) in enumerate((("R", -1), ("L", 1))):
        polygon = np.array(outline(side))
        low, high = polygon.min(axis=0) - MARGIN, polygon.max(axis=0) + MARGIN
        left, right, z0, z1 = low[0], high[0], low[1], high[1]
        width, height = int(round((right - left) * FINE)), int(round((z1 - z0) * FINE))
        # The eye's tile: as wide as half the sheet, same scale both ways.
        tw = TEX_W // 2
        scale = tw / (right - left)                         # texture pixels per metre
        th = int(round((z1 - z0) * scale))
        origin = (number * tw, 0)
        grid_x = left + (np.arange(width) + .5) / FINE
        colour = np.zeros((height, width, 3))
        visible = set()
        for row in range(height):
            z = z1 - (row + .5) / FINE
            xs = grid_x
            flag = inside_polygon(np.c_[xs, np.full(width, z)], polygon)
            for column in range(width):
                location, _, index, _ = surface.ray_cast(Vector((xs[column], -1., z)), Vector((0, 1, 0)))
                if location is None:
                    continue
                vertices, loops, poly = triangles[index]
                weights = barycentric(np.array(location), positions[list(vertices)])
                colour[row, column] = bilinear(weights @ old_uv[list(loops)])
                if flag[column] and poly not in flat:
                    visible.add(poly)
        print(f"IRIS {side}: {len(visible)} eyeball polygons, tile {tw}x{th} px, {scale / 1000:.1f} px/mm")
        keep = set()
        for poly_index in visible:
            q = positions[list(mesh.polygons[poly_index].vertices)]
            if (q[:, 0] >= left).all() and (q[:, 0] <= right).all() and (q[:, 2] >= z0).all() and (q[:, 2] <= z1).all():
                keep.add(poly_index)
        print(f"IRIS {side}: kept {len(keep)} of {len(visible)}")
        visible = keep
        for poly_index in visible:
            polygon_obj = mesh.polygons[poly_index]
            for loop, vertex in zip(polygon_obj.loop_indices, polygon_obj.vertices):
                p = positions[vertex]
                column = origin[0] + (p[0] - left) * scale
                row = (z1 - p[2]) * scale
                uv_layer.data[loop].uv = (column / TEX_W, 1 - (origin[1] + row) / TEX_H)
        eye_polygons[side] = visible
        patches.append({"side": side, "colour": colour, "left": left, "z1": z1,
                        "opening": [(float(a), float(b)) for a, b in polygon],
                        "tile": (tw, th), "origin": origin, "guess_x": sign * .0412})

    # Second material slot for the eyeballs.
    mesh.materials.append(bpy.data.materials.new(SLOT_NAME))
    slot = len(mesh.materials) - 1
    for visible in eye_polygons.values():
        for poly_index in visible:
            mesh.polygons[poly_index].material_index = slot
    mesh.update()

    work = str(Path(out_eye).with_suffix(".iris.npy"))
    np.save(work, {"out": out_eye, "patches": patches}, allow_pickle=True)
    subprocess.run(["python", str(Path(__file__).resolve()), "--paint", work], check=True)

    body[MARKER] = True
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        obj.select_set(True)
    bpy.ops.export_scene.fbx(
        filepath=output, use_selection=True, object_types={"ARMATURE", "MESH"},
        use_mesh_modifiers=False, mesh_smooth_type="FACE", use_tspace=True,
        add_leaf_bones=False, bake_anim=False, path_mode="STRIP",
    )


if __name__ == "__main__":
    if "--paint" in sys.argv:
        paint(sys.argv[sys.argv.index("--paint") + 1])
    else:
        main(*sys.argv[sys.argv.index("--") + 1:])
