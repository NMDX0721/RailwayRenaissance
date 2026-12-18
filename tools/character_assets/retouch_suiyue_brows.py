"""Repaint Suiyue's eyebrows and closed lip line cleanly, and lighten the eyelids.

The painted brows had soft smudged ends, a stray second stroke and pale cracks.
Painting is done by each texel's position on the face, so UV islands do not matter.

Run Blender 5.2 in background:
  --python <this file> -- <input.fbx> <albedo.png> <output-albedo.png>
The system Python (with Pillow) writes the PNG.
"""

import subprocess
import sys
from pathlib import Path

import bpy
import numpy as np

sys.path.insert(0, str(Path(__file__).resolve().parent))

BROW = np.array((.292, .220, .212))


def smooth(t):
    t = np.clip(t, 0, 1)
    return t * t * (3 - 2 * t)


def texels(body, width, height):
    """Texel indices of the front of the face with their world x and z."""
    mesh = body.data
    mesh.calc_loop_triangles()
    matrix = np.array(body.matrix_world)
    co = np.array([v.co for v in mesh.vertices]) @ matrix[:3, :3].T + matrix[:3, 3]
    uv = np.empty(len(mesh.loops) * 2, dtype=np.float32)
    mesh.uv_layers.active.uv.foreach_get("vector", uv)
    uv = uv.reshape(-1, 2) % 1 * (width, height)
    out = {}
    for tri in mesh.loop_triangles:
        points = co[list(tri.vertices)]
        cx, cy, cz = points.mean(axis=0)
        if not (cy < -.019 and abs(cx) < .097 and 1.470 < cz < 1.605):
            continue
        a, b, c = uv[list(tri.loops)]
        low = np.floor(np.minimum(np.minimum(a, b), c) - 1).astype(int)
        high = np.ceil(np.maximum(np.maximum(a, b), c) + 1).astype(int)
        xs, ys = np.meshgrid(np.arange(low[0], high[0] + 1), np.arange(low[1], high[1] + 1))
        d = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
        if abs(d) < 1e-9:
            continue
        px, py = xs + .5, ys + .5
        w0 = ((b[1] - c[1]) * (px - c[0]) + (c[0] - b[0]) * (py - c[1])) / d
        w1 = ((c[1] - a[1]) * (px - c[0]) + (a[0] - c[0]) * (py - c[1])) / d
        w2 = 1 - w0 - w1
        # A small margin bleeds past island edges to avoid seams.
        margin = -.12
        mask = (w0 > margin) & (w1 > margin) & (w2 > margin)
        for ix, iy, u, v, w in zip(xs[mask], ys[mask], w0[mask], w1[mask], w2[mask]):
            if 0 <= ix < width and 0 <= iy < height:
                depth = min(u, v, w)
                key = iy * width + ix
                if key not in out or depth > out[key][0]:
                    p = u * points[0] + v * points[1] + w * points[2]
                    out[key] = (depth, p[0], p[2])
    keys = np.fromiter(out.keys(), dtype=np.int64)
    values = np.array([out[k][1:] for k in keys])
    return keys, values[:, 0], values[:, 1]


def fit_colour(x, z, colour, sample):
    """Smooth skin colour field from the sampled texels, ignoring outliers."""
    basis = np.stack([np.ones_like(x), x, z, x * x, x * z, z * z], axis=1)
    use = sample.copy()
    for _ in range(3):
        coefficients = np.linalg.lstsq(basis[use], colour[use], rcond=None)[0]
        error = np.abs(basis @ coefficients - colour).max(axis=1)
        use = sample & (error < max(np.percentile(error[sample], 80), .01))
    return basis @ coefficients


def main(fbx, albedo, output):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fbx, use_anim=False)
    body = bpy.context.scene.objects["Suiyue_Body"]
    image = bpy.data.images.load(albedo)
    width, height = image.size
    pixels = np.empty(width * height * 4, dtype=np.float32)
    image.pixels.foreach_get(pixels)
    pixels = pixels.reshape(-1, 4)
    keys, x, z = texels(body, width, height)
    colour = pixels[keys, :3].astype(np.float64)
    result = colour.copy()
    distance = np.abs(x)
    # Centre in metres so the least squares stays well conditioned.
    nx, nz = (distance - .05) * 30, (z - 1.58) * 40

    area = (distance > .012) & (distance < .092) & (z > 1.5685) & (z < 1.600)
    luminance = colour @ (.299, .587, .114)
    dark = area & (luminance < np.median(luminance[area]) - .16)
    if dark.sum() < 500:
        raise ValueError("Painted brows not found")
    curve = np.polyfit(distance[dark], z[dark], 3)
    start, end = np.percentile(distance[dark], (.7, 99.3))
    offset = z - np.polyval(curve, distance)
    print(f"BROW from {start:.4f} to {end:.4f} dark={int(dark.sum())}")

    for sign in (1, -1):
        side = (x * sign > 0) & (distance > start - .012) & (distance < end + .012) \
            & (z > 1.567) & (z < 1.603) & (np.abs(offset) < .011)
        sample = side & (np.abs(offset) > .0045) & (luminance > np.median(luminance[area]) - .05)
        skin = fit_colour(nx[side], nz[side], colour[side], sample[side])
        # Erase the old stroke, feathering back into the original skin.
        along = smooth((distance[side] - (start - .007)) / .003) * (1 - smooth((distance[side] - (end + .004)) / .003))
        erase = (1 - smooth((np.abs(offset[side]) - .0045) / .0025)) * along
        result[side] = colour[side] * (1 - erase[:, None]) + skin * erase[:, None]

    # New stroke: rounded near the nose, fullest early on, tapering to a point.
    u = np.clip((distance - start) / (end - start), 0, 1)
    half = np.interp(u, (0, .06, .30, .62, .85, 1.), (.00045, .00098, .00128, .00108, .00064, .00008))
    inside = smooth((distance - start) / .0016) * (1 - smooth((distance - end + .0004) / .0009))
    edge = 1 - smooth((np.abs(offset) - half + .00022) / .00044)
    alpha = edge * inside * area * (.86 + .14 * smooth(u / .22))
    result = result * (1 - alpha[:, None]) + BROW * alpha[:, None]

    # Upper lids: their blotchy shading stretches into streaks on a blink.
    for sign in (1, -1):
        lid = (x * sign > 0) & (distance > .018) & (distance < .084) & (z > 1.5480) & (z < 1.5700)
        light = lid & (result @ (.299, .587, .114) > np.median(luminance[area]) - .07)
        skin = fit_colour(nx[lid], nz[lid], result[lid], light[lid])
        # Leave the pale rim next to the lash and fade out on every side.
        near = np.abs(result[lid] - skin).max(axis=1)
        feather = (smooth((distance[lid] - .018) / .008) * (1 - smooth((distance[lid] - .074) / .010))
                   * smooth((z[lid] - 1.5495) / .006) * (1 - smooth((z[lid] - 1.5650) / .005))
                   * (1 - smooth((near - .055) / .04)))
        result[lid] = result[lid] * (1 - feather[:, None]) + skin * feather[:, None]

    # Mouth: erase the blotchy painted lip line and the pale cracks below it,
    # then draw one clean soft stroke exactly along the lip seam.
    from cut_suiyue_mouth import HALF, lip_z
    centre = np.array([lip_z(min(max(v, -HALF), HALF)) for v in x])
    drop = z - centre
    zone = (distance < HALF + .012) & (np.abs(drop) < .0085)
    ring = zone & (np.abs(drop) > .0034) & (distance < HALF + .004)
    skin = fit_colour((x[zone] * 30), (drop[zone] * 60), result[zone], ring[zone])
    across = np.abs(drop[zone])
    wipe = (1 - smooth((across - .0030) / .0030)) * (1 - smooth((distance[zone] - HALF - .0060) / .0045))
    old_line = result[zone].copy()
    result[zone] = old_line * (1 - wipe[:, None]) + skin * wipe[:, None]
    # Stroke colour: the darkest part of the old line, as the painter chose it.
    core = zone & (np.abs(drop) < .0007) & (distance < HALF * .8)
    tone = np.percentile(colour[core], 25, axis=0) if core.any() else np.array((.62, .42, .38))
    u = np.clip(distance / HALF, 0, 1)
    half = .00062 * (1 - u ** 2.2) ** .8 + .00006
    soft = .00030
    stroke = (1 - smooth((np.abs(drop) - half + soft) / (2 * soft))) * (distance < HALF + .0008)
    stroke *= .94 * (1 - smooth((u - .84) / .16)) + .06
    result = result * (1 - stroke[:, None]) + tone * stroke[:, None]

    pixels[keys, :3] = result
    raw = Path(output).with_suffix(".npy")
    np.save(raw, np.clip(pixels[:, :3].reshape(height, width, 3)[::-1] * 255 + .5, 0, 255).astype(np.uint8))
    subprocess.run(["python", "-c",
                    f"import numpy as n; from PIL import Image; Image.fromarray(n.load({str(raw)!r})).save({str(output)!r})"],
                   check=True)


if __name__ == "__main__":
    main(*sys.argv[sys.argv.index("--") + 1:])
